using System.Data.Common;
using Dapper;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using Microsoft.Data.Sqlite;
using System.Data;
using System.Transactions;
using System.Reflection;
using KNote.Model.Resources;

namespace KNote.Repository.Dapper;

public class KntNoteRepository : KntRepositoryDapperBase, IKntNoteRepository
{
    #region Constructor

    public KntNoteRepository(DbConnection singletonConnection, RepositoryRef repositoryRef) 
        : base(singletonConnection, repositoryRef)
    {

    }

    public KntNoteRepository(RepositoryRef repositoryRef)
        : base(repositoryRef)
    {
    }

    #endregion

    #region IKntNoteRepository

    public async Task<Result<List<NoteInfoDto>>> HomeNotesAsync(Guid? folderId = null)
    {
        try
        {
            var result = new Result<List<NoteInfoDto>>();

            var db = GetOpenConnection();
            var folders = new KntFolderRepository(db, _repositoryRef);

            var idHomeFolder = folderId ?? (await folders.GetHomeAsync()).Entity?.FolderId;

            if (idHomeFolder == null)
            {
                await CloseIsTempConnection(db);
                return null;
            }

            // Dedicated query - not a delegation to GetByFolderAsync - so the Home page keeps its
            // own Priority/Topic ordering regardless of GetByFolderPrivateAsync's NoteNumber
            // default (see the per-folder OrderNotes feature), matching
            // Repository.EntityFramework's HomeNotesAsync.
            var sql = GetSelectNotes() + @" WHERE FolderId = @FolderId ORDER BY [Priority], Topic ";
            sql += (db.GetType().Name == "SqliteConnection") ? " LIMIT 25 ;" : " OFFSET 0 ROWS FETCH NEXT 25 ROWS ONLY;";

            var entity = await db.QueryAsync<NoteInfoDto>(sql.ToString(), new { FolderId = idHomeFolder });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<NoteInfoDto>>> GetAllAsync()
    {
        return await GetAllPrivateAsync<NoteInfoDto>();
    }

    public async Task<Result<List<NoteMinimalDto>>> GetAllMinimalAsync()
    {
        return await GetAllPrivateAsync<NoteMinimalDto>();
    }

    public async Task<Result<List<NoteInfoDto>>> GetByFolderAsync(Guid folderId)
    {      
        return await GetByFolderPrivateAsync<NoteInfoDto>(folderId);    
    }

    public async Task<Result<List<NoteMinimalDto>>> GetByFolderMinimalAsync(Guid folderId)
    {
        return await GetByFolderPrivateAsync<NoteMinimalDto>(folderId);
    }

    public async Task<Result<List<NoteInfoDto>>> GetFilterAsync(NotesFilterDto notesFilter)
    {
        return await GetFilterPrivateAsync<NoteInfoDto>(notesFilter);      
    }

    public async Task<Result<List<NoteMinimalDto>>> GetFilterMinimalAsync(NotesFilterDto notesFilter)
    {
        return await GetFilterPrivateAsync<NoteMinimalDto>(notesFilter);        
    }

    public async Task<Result<List<NoteInfoDto>>> GetSearchAsync(NotesSearchDto notesSearch)
    {
        return await GetSearchPrivateAsync<NoteInfoDto>(notesSearch);        
    }

    public async Task<Result<List<NoteMinimalDto>>> GetSearchMinimalAsync(NotesSearchDto notesSearch)
    {
        return await GetSearchPrivateAsync<NoteMinimalDto>(notesSearch);        
    }

    public async Task<Result<NoteDto>> GetAsync(Guid noteId)
    {
        return await GetAsync(noteId, null);
    }

    public async Task<Result<NoteDto>> GetAsync(int noteNumber)
    {
        return await GetAsync(null, noteNumber);
    }

    private async Task<Result<NoteDto>> GetAsync(Guid? noteId, int? noteNumber)
    {            
        try
        {
            var result = new Result<NoteDto>();

            var db = GetOpenConnection();

            var sql = @"SELECT        
                Notes.NoteId, Notes.NoteNumber, Notes.Topic, Notes.CreationDateTime, 
	            Notes.ModificationDateTime, Notes.Description, Notes.ContentType, Notes.Script, 
	            Notes.InternalTags, Notes.Tags, Notes.Priority, Notes.FolderId , Notes.NoteTypeId, 
	                
                Folders.FolderId, Folders.FolderNumber, Folders.CreationDateTime, 
	            Folders.ModificationDateTime, Folders.Name, Folders.Tags, Folders.PathFolder, 
	            Folders.[Order], Folders.OrderNotes, Folders.Script, Folders.ParentId, 

                NoteTypes.NoteTypeId, 
	            NoteTypes.Name, NoteTypes.Description, NoteTypes.ParenNoteTypeId
                            
                FROM  Notes 
                        INNER JOIN  Folders ON Notes.FolderId = Folders.FolderId 
                        LEFT OUTER JOIN  NoteTypes ON Notes.NoteTypeId = NoteTypes.NoteTypeId ";
                    
                if(noteId != null)
                    sql += "WHERE NoteId = @noteId ;";
                else
                    sql += "WHERE NoteNumber = @noteNumber ;";

            var entity = await db.QueryAsync<NoteDto, FolderDto, NoteTypeDto, NoteDto>(
                sql.ToString(),
                (note, folder, noteType) =>
                {
                    note.FolderDto = folder;
                    note.NoteTypeDto = noteType;
                    return note;
                },
                new { noteId, noteNumber }, 
                splitOn: "FolderId, NoteTypeId"
                );

            result.Entity = entity.ToList().FirstOrDefault();

            if (result.Entity != null)
            {
                var sqlAtr = @"
                        SELECT 
                                NoteKAttributes.NoteKAttributeId, NoteKAttributes.NoteId, NoteKAttributes.Value, 
                                NoteKAttributes.KAttributeId, 

                                KAttributes.KAttributeId, KAttributes.Name, KAttributes.Description, KAttributes.KAttributeDataType, 
                                KAttributes.RequiredValue, KAttributes.[Order], KAttributes.Script, KAttributes.Disabled

                            FROM  NoteKAttributes INNER JOIN
                            KAttributes ON NoteKAttributes.KAttributeId = KAttributes.KAttributeId

                            WHERE NoteId = @noteId";

                var entityList = await db.QueryAsync<NoteKAttributeDto>(sqlAtr.ToString(), new { noteId });

                var atrList = entityList.ToList();

                // Complete Attributes list                                                
                atrList = await CompleteNoteAttributes(db, atrList, result.Entity.NoteId, result.Entity.NoteTypeId);

                result.Entity.KAttributesDto = atrList;
            }
            else
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotFound);

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<NoteDto>> NewAsync(NoteInfoDto entity = null)
    {
        try
        {
            var result = new Result<NoteDto>();
            NoteDto newNote;

            var db = GetOpenConnection();

            newNote = new NoteDto();
            if (entity != null)
                newNote.SetSimpleDto(entity);

            newNote.SetIsNew(true);
            newNote.CreationDateTime = DateTime.Now;
            newNote.ModificationDateTime = DateTime.Now;
            newNote.KAttributesDto = new List<NoteKAttributeDto>();                
            newNote.KAttributesDto = await CompleteNoteAttributes(db, newNote.KAttributesDto, newNote.NoteId, entity?.NoteTypeId);

            result.Entity = newNote;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

    }

    public async Task<Result<NoteDto>> AddAsync(NoteDto entity, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<NoteDto>();

            // NoteNumber is generated from SELECT MAX(NoteNumber)+1, which is not atomic: two
            // concurrent inserts can compute the same number. The unique index on NoteNumber turns
            // that into a constraint-violation exception instead of silent corruption, so on that
            // specific failure we regenerate the number and retry, bounded to a few attempts.
            var autoNumber = entity.NoteNumber == 0;
            const int maxAttempts = 10;
            Exception lastConflict = null;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                // The note, its attributes and its row of the history go in one transaction of the connection: an
                // ambient TransactionScope does nothing in Sqlite (its connections don't enlist).
                var db = GetOpenConnection();
                DbTransaction transaction = null;
                var writingHistory = false;

                try
                {
                    transaction = await BeginTransactionAsync(db);

                    // As in EF: the dates it receives are kept (an import keeps the original ones).
                    if (entity.CreationDateTime == DateTime.MinValue)
                        entity.CreationDateTime = DateTime.Now;
                    if (entity.ModificationDateTime == DateTime.MinValue)
                        entity.ModificationDateTime = DateTime.Now;
                    if (autoNumber)
                        entity.NoteNumber = GetNextNoteNumber(db, transaction);

                    var sql = @"INSERT INTO [Notes]
                                    (NoteId, NoteNumber, Topic, CreationDateTime, ModificationDateTime,
                                    [Description], ContentType, Script, InternalTags, Tags,
                                    [Priority], FolderId, NoteTypeId)
                                VALUES
                                    (@NoteId, @NoteNumber, @Topic, @CreationDateTime, @ModificationDateTime,
                                    @Description, @ContentType, @Script, @InternalTags, @Tags,
                                    @Priority, @FolderId, @NoteTypeId)";
                    var r = await db.ExecuteAsync(sql.ToString(),
                        new
                        {
                            entity.NoteId,
                            entity.NoteNumber,
                            entity.Topic,
                            entity.CreationDateTime,
                            entity.ModificationDateTime,
                            entity.Description,
                            entity.ContentType,
                            entity.Script,
                            entity.InternalTags,
                            entity.Tags,
                            entity.Priority,
                            entity.FolderId,
                            entity.NoteTypeId
                        }, transaction);

                    if (r == 0)
                    {
                        //result.AddErrorMessage("Note entity not inserted");
                        //ExceptionHasHappened = true;
                        //return ResultDomainAction(result);
                        throw new KntRepositoryException($"KNote repository error. Note '{entity.Topic}' not inserted. ({MethodBase.GetCurrentMethod().DeclaringType})");
                    }

                    foreach (var atr in entity.KAttributesDto)
                    {
                        if (!string.IsNullOrEmpty(atr.Value))
                        {
                            atr.NoteKAttributeId = Guid.NewGuid();
                            atr.NoteId = entity.NoteId;

                            sql = @"INSERT INTO [NoteKAttributes]
                                        (NoteKAttributeId, NoteId, KAttributeId, [Value])
                                    VALUES
                                        ( @NoteKAttributeId, @NoteId, @KAttributeId, @Value )";
                            var rA = await db.ExecuteAsync(sql.ToString(),
                                new
                                {
                                    atr.NoteKAttributeId,
                                    atr.NoteId,
                                    atr.KAttributeId,
                                    atr.Value
                                }, transaction);

                            if (rA == 0)
                            {
                                result.AddErrorMessage(KntTexts.NoteRepository_AtributeValueNoteEntityNotInserted);
                            }
                        }
                    }

                    history?.TitleNewNote(entity.NoteNumber, entity.Topic);
                    writingHistory = true;
                    await KntHistoryWriter.WriteAsync(db, transaction, history);

                    await transaction.CommitAsync();

                    result.Entity = entity;

                    return result;
                }
                catch (Exception ex) when (autoNumber && !writingHistory && ex.IsUniqueConstraintViolation())
                {
                    // Lost the race for this NoteNumber (not a row of the history that can't be written); the transaction rolls back on dispose (it was
                    // never committed). Record the conflict and retry with a fresh number, up to
                    // maxAttempts - caught here even on the last attempt so the loop always falls
                    // through to the descriptive exception below instead of letting the raw provider
                    // exception escape uncaught.
                    lastConflict = ex;
                }
                finally
                {
                    if (transaction != null)
                        await transaction.DisposeAsync();
                    await CloseIsTempConnection(db);
                }
            }

            throw new KntRepositoryException($"KNote repository error. Could not generate a unique NoteNumber after {maxAttempts} attempts due to concurrent inserts.", lastConflict);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<NoteDto>> UpdateAsync(NoteDto entity, bool keepModificationDate = false, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<NoteDto>();

            // The note, its attributes and its row of the history, in one transaction (see AddAsync).
            var db = GetOpenConnection();
            DbTransaction transaction = null;
            try
            {
                transaction = await BeginTransactionAsync(db);

                if (!keepModificationDate)
                    entity.ModificationDateTime = DateTime.Now;

                var sql = @"UPDATE [Notes] SET 
                                NoteId = @NoteId, 
                                NoteNumber = @NoteNumber, 
                                Topic = @Topic, 
                                CreationDateTime = @CreationDateTime, 
                                ModificationDateTime = @ModificationDateTime, 
                                [Description] = @Description, 
                                ContentType = @ContentType, 
                                Script = @Script, 
                                InternalTags = @InternalTags, 
                                Tags = @Tags, 
                                [Priority] = @Priority, 
                                FolderId = @FolderId, 
                                NoteTypeId = @NoteTypeId
                            WHERE NoteId = @NoteId";
                var r = await db.ExecuteAsync(sql.ToString(),
                    new
                    {
                        entity.NoteId,
                        entity.NoteNumber,
                        entity.Topic,
                        entity.CreationDateTime,
                        entity.ModificationDateTime,
                        entity.Description,
                        entity.ContentType,
                        entity.Script,
                        entity.InternalTags,
                        entity.Tags,
                        entity.Priority,
                        entity.FolderId,
                        entity.NoteTypeId
                    }, transaction);

                if (r == 0)
                {
                    //result.AddErrorMessage("Note entity not updated.");
                    //ExceptionHasHappened = true;
                    //return ResultDomainAction(result);
                    throw new KntRepositoryException($"KNote repository error. Note '{entity.Topic}' not updated. ({MethodBase.GetCurrentMethod().DeclaringType})");
                }

                // Delete old attributes when note NoteType has changed
                int rDel = 0;
                if (entity.NoteTypeId == null)
                {
                    sql = @"DELETE FROM NoteKAttributes WHERE NoteId = @NoteId AND 
                                KAttributeId NOT IN (SELECT KAttributeId FROM KAttributes WHERE NoteTypeId IS NULL)";
                    rDel = await db.ExecuteAsync(sql.ToString(), new { NoteId = entity.NoteId, NoteTypeId = entity.NoteTypeId }, transaction);
                }
                else
                {
                    sql = @"DELETE FROM NoteKAttributes WHERE NoteId = @NoteId AND 
                                KAttributeId NOT IN (SELECT KAttributeId FROM KAttributes WHERE NoteTypeId IS NULL OR NoteTypeId = @NoteTypeId)";
                    rDel = await db.ExecuteAsync(sql.ToString(), new { NoteId = entity.NoteId, NoteTypeId = entity.NoteTypeId }, transaction);
                }

                // Add new attributes or update 
                var sqlFindNoteKAttribute = "SELECT * FROM NoteKAttributes WHERE NoteKAttributeId = @NoteKAttributeId;";
                foreach (var atr in entity.KAttributesDto)
                {
                    var entityNoteKAttribute = await db.QueryFirstOrDefaultAsync<NoteKAttributeDto>(sqlFindNoteKAttribute.ToString(), new { NoteKAttributeId = atr.NoteKAttributeId }, transaction);
                    if (entityNoteKAttribute == null)
                    {
                        if (!string.IsNullOrEmpty(atr.Value))
                        {
                            atr.NoteKAttributeId = Guid.NewGuid();
                            atr.NoteId = entity.NoteId;
                            sql = @"INSERT INTO [NoteKAttributes] 
                                        (NoteKAttributeId, NoteId, KAttributeId, [Value])
                                    VALUES
                                        ( @NoteKAttributeId, @NoteId, @KAttributeId, @Value )";
                        }
                        else
                            sql = "";
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(atr.Value))
                            sql = @"UPDATE [NoteKAttributes] SET                                    
                                    NoteId = @NoteId, 
                                    KAttributeId = @KAttributeId, 
                                    [Value] = @Value
                                WHERE NoteKAttributeId = @NoteKAttributeId";
                        else
                            sql = @"DELETE FROM [NoteKAttributes] 
                                WHERE NoteKAttributeId = @NoteKAttributeId";
                    }

                    if (!string.IsNullOrEmpty(sql))
                    {
                        var rA = await db.ExecuteAsync(sql.ToString(),
                            new
                            {
                                atr.NoteKAttributeId,
                                atr.NoteId,
                                atr.KAttributeId,
                                atr.Value
                            }, transaction);

                        if (rA == 0)
                        {
                            result.AddErrorMessage(KntTexts.NoteRepository_AtributeValueNoteEntityNotSaved);
                        }
                    }
                }

                // TODO: Delete old attributes

                await KntHistoryWriter.WriteAsync(db, transaction, history);
                await transaction.CommitAsync();

                result.Entity = entity;
            }
            finally
            {
                if (transaction != null)
                    await transaction.DisposeAsync();
                await CloseIsTempConnection(db);
            }

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result> DeleteAsync(Guid id, KLogWriteDto history = null, IReadOnlyCollection<Guid> alsoTraceNoteTypeIds = null)
    {
        try
        {
            var result = new Result();
            var db = GetOpenConnection();
            DbTransaction transaction = null;

            // The note, its relations of KNote (alsoTraceNoteTypeIds) and its row of the history (with its last version: the trash), in one transaction.
            try
            {
                transaction = await BeginTransactionAsync(db);

                if (alsoTraceNoteTypeIds != null && alsoTraceNoteTypeIds.Count > 0)
                    await db.ExecuteAsync(@"DELETE FROM TraceNotes WHERE (FromId = @Id OR ToId = @Id) AND TraceNoteTypeId IN @TypeIds",
                        new { Id = id, TypeIds = alsoTraceNoteTypeIds.ToList() }, transaction);

                var sql = @"DELETE FROM Notes WHERE NoteId = @Id";
                var r = await db.ExecuteAsync(sql.ToString(), new { Id = id }, transaction);

                if (r == 0)
                    result.AddErrorMessage(KntTexts.FolderRepository_EntityNotDeleted);
                else
                {
                    await KntHistoryWriter.WriteAsync(db, transaction, history);
                    await transaction.CommitAsync();
                }
            }
            finally
            {
                if (transaction != null)
                    await transaction.DisposeAsync();
                await CloseIsTempConnection(db);
            }

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<Guid?>> GetResourceIdByNameAsync(Guid noteId, string name)
    {
        try
        {
            var db = GetOpenConnection();
            var resource = await db.QueryFirstOrDefaultAsync<ResourceDto>(
                "SELECT ResourceId FROM Resources WHERE NoteId = @noteId AND [Name] = @name", new { noteId, name });
            await CloseIsTempConnection(db);
            return new Result<Guid?> { Entity = resource?.ResourceId };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<ResourceDto>>> GetResourcesWithoutContentAsync(List<Guid> resourceIds)
    {
        try
        {
            var db = GetOpenConnection();
            var resources = new List<ResourceDto>();
            const string sql = @"SELECT ResourceId, [Name], Container, [Description], DescriptionByUser, DescriptionModel, [Order], FileType,
                    ContentInDB, NoteId
                FROM Resources WHERE ResourceId IN @ids";
            foreach (var ids in (resourceIds ?? new()).Distinct().Chunk(500))
                resources.AddRange(await db.QueryAsync<ResourceDto>(sql, new { ids }));
            await CloseIsTempConnection(db);
            return new Result<List<ResourceDto>> { Entity = resources };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<ResourceDto>>> GetResourcesAsync(Guid idNote)
    {
        try
        {
            var result = new Result<List<ResourceDto>>();

            var db = GetOpenConnection();

            var sql = @"SELECT 
                    ResourceId, [Name], Container, [Description], DescriptionByUser, DescriptionModel, [Order], FileType, ContentInDB, ContentArrayBytes, NoteId
                FROM Resources
                WHERE NoteId = @idNote
                ORDER BY [Order], [Name];";

            var entity = await db.QueryAsync<ResourceDto>(sql.ToString(), new { idNote });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<ResourceDto>> GetResourceAsync(Guid idNoteResource)
    {            
        try
        {
            var result = new Result<ResourceDto>();
            
            var db = GetOpenConnection();

            var sql = @"SELECT  ResourceId, [Name], Container, [Description], DescriptionByUser, DescriptionModel, [Order], FileType,
                            ContentInDB, ContentArrayBytes, NoteId
                    FROM Resources 
                    WHERE ResourceId = @Id";

            var entity = await db.QueryFirstOrDefaultAsync<ResourceDto>(sql.ToString(), new { Id = idNoteResource });

            if (entity == null)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotFound);

            result.Entity = entity;

            await CloseIsTempConnection(db);
        
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<ResourceDto>> AddResourceAsync(ResourceDto entity, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<ResourceDto>();

            var db = GetOpenConnection();
                                
            if (!string.IsNullOrEmpty(entity.ContentBase64))
                entity.ContentArrayBytes = Convert.FromBase64String(entity.ContentBase64);
            else
                entity.ContentArrayBytes = null;

            var sql = @"INSERT INTO Resources 
                        (ResourceId, [Name], Container, [Description], DescriptionByUser, DescriptionModel, [Order],
                            FileType, ContentInDB, ContentArrayBytes, NoteId)
                        VALUES (@ResourceId, @Name, @Container, @Description, @DescriptionByUser, @DescriptionModel, @Order,
                            @FileType, @ContentInDB, @ContentArrayBytes, @NoteId)";

            var r = await ExecuteNotedAsync(db, sql.ToString(),
                new { entity.ResourceId, entity.Name, entity.Container,
                    entity.Description, entity.DescriptionByUser, entity.DescriptionModel, entity.Order, entity.FileType,
                    entity.ContentInDB, entity.ContentArrayBytes, entity.NoteId }, history);
                
            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotInserted);

            result.Entity = entity;

            await CloseIsTempConnection(db);
        
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<ResourceDto>> UpdateResourceAsync(ResourceDto entity, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<ResourceDto>();

            var db = GetOpenConnection();

            if (!string.IsNullOrEmpty(entity.ContentBase64))
                entity.ContentArrayBytes = Convert.FromBase64String(entity.ContentBase64);
            else
                entity.ContentArrayBytes = null;

            var sql = @"UPDATE Resources SET                                                
                        [Name] = @Name, 
                        Container = @Container, 
                        [Description] = @Description,
                        DescriptionByUser = @DescriptionByUser,
                        DescriptionModel = @DescriptionModel,
                        [Order] = @Order,
                        FileType = @FileType, 
                        ContentInDB = @ContentInDB, 
                        ContentArrayBytes = @ContentArrayBytes, 
                        NoteId = @NoteId
                WHERE ResourceId = @ResourceId";
            var r = await ExecuteNotedAsync(db, sql.ToString(),
                new {
                    entity.ResourceId,
                    entity.Name,
                    entity.Container,
                    entity.Description,
                    entity.DescriptionByUser,
                    entity.DescriptionModel,
                    entity.Order,
                    entity.FileType,
                    entity.ContentInDB,
                    entity.ContentArrayBytes,
                    entity.NoteId
                }, history);
            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotUpdated);

            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<bool>> SaveResourceAiDescriptionAsync(Guid resourceId, string description, string model, string expectedDescription, string expectedName)
    {
        try
        {
            var result = new Result<bool>();

            var db = GetOpenConnection();

            var sql = @"UPDATE Resources SET [Description] = @description, DescriptionModel = @model
                WHERE ResourceId = @resourceId AND DescriptionByUser = 0 AND [Name] = @expectedName
                    AND (([Description] IS NULL AND @expectedDescription IS NULL) OR [Description] = @expectedDescription)";
            var r = await db.ExecuteAsync(sql, new { resourceId, description, model, expectedDescription, expectedName });
            result.Entity = r == 1;

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<bool>> LockResourceDescriptionAsync(Guid resourceId, string expectedDescription)
    {
        try
        {
            var result = new Result<bool>();

            var db = GetOpenConnection();

            var sql = @"UPDATE Resources SET DescriptionByUser = 1
                WHERE ResourceId = @resourceId AND DescriptionByUser = 0 AND DescriptionModel IS NULL
                    AND (([Description] IS NULL AND @expectedDescription IS NULL) OR [Description] = @expectedDescription)";
            var r = await db.ExecuteAsync(sql, new { resourceId, expectedDescription });
            result.Entity = r == 1;

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<ResourceInfoDto>>> GetResourcesToDescribeAsync(List<Guid> excludedNoteTypeIds = null)
    {
        try
        {
            var result = new Result<List<ResourceInfoDto>>();

            var db = GetOpenConnection();

            var notExcluded = excludedNoteTypeIds?.Count > 0 ? "(n.NoteTypeId IS NULL OR n.NoteTypeId NOT IN @excluded)" : "1 = 1";
            var sql = $@"SELECT r.ResourceId, r.[Name], r.Container, r.[Description], r.DescriptionByUser, r.DescriptionModel, r.[Order], r.FileType, r.NoteId
                FROM Resources r INNER JOIN Notes n ON n.NoteId = r.NoteId
                WHERE r.DescriptionByUser = 0 AND r.DescriptionModel IS NULL AND {notExcluded}
                ORDER BY n.NoteNumber, r.[Order], r.[Name];";
            var entity = await db.QueryAsync<ResourceInfoDto>(sql, new { excluded = excludedNoteTypeIds });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    private const string ResourceTextColumns = "ResourceId, NoteId, [Name], FileType, ExtractedState AS State, ExtractedText AS Text";

    public async Task<Result<ResourceTextDto>> GetResourceTextAsync(Guid resourceId)
    {
        try
        {
            var db = GetOpenConnection();
            var text = await db.QueryFirstOrDefaultAsync<ResourceTextDto>(
                $"SELECT {ResourceTextColumns} FROM Resources WHERE ResourceId = @resourceId", new { resourceId });
            await CloseIsTempConnection(db);
            return new Result<ResourceTextDto> { Entity = text };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<ResourceTextDto>>> GetResourceTextsAsync(Guid noteId)
    {
        try
        {
            var db = GetOpenConnection();
            var texts = await db.QueryAsync<ResourceTextDto>(
                $"SELECT {ResourceTextColumns} FROM Resources WHERE NoteId = @noteId ORDER BY [Order], [Name]", new { noteId });
            await CloseIsTempConnection(db);
            return new Result<List<ResourceTextDto>> { Entity = texts.ToList() };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<ResourceTextDto>>> GetResourceTextStatesAsync(List<Guid> excludedNoteTypeIds = null)
    {
        try
        {
            var db = GetOpenConnection();
            var notExcluded = excludedNoteTypeIds?.Count > 0 ? "(n.NoteTypeId IS NULL OR n.NoteTypeId NOT IN @excluded)" : "1 = 1";
            var states = await db.QueryAsync<ResourceTextDto>(
                $@"SELECT r.ResourceId, r.NoteId, r.[Name], r.FileType, r.ExtractedState AS State
                FROM Resources r INNER JOIN Notes n ON n.NoteId = r.NoteId
                WHERE {notExcluded}
                ORDER BY n.NoteNumber, r.[Order], r.[Name]", new { excluded = excludedNoteTypeIds });
            await CloseIsTempConnection(db);
            return new Result<List<ResourceTextDto>> { Entity = states.ToList() };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<bool>> SaveResourceTextAsync(Guid resourceId, string text, EnumExtractedState state, string expectedName)
    {
        try
        {
            var db = GetOpenConnection();
            var r = await db.ExecuteAsync(
                "UPDATE Resources SET ExtractedText = @text, ExtractedState = @state WHERE ResourceId = @resourceId AND [Name] = @expectedName",
                new { resourceId, text, state = (int)state, expectedName });
            await CloseIsTempConnection(db);
            return new Result<bool> { Entity = r == 1 };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result> ClearResourceTextAsync(Guid resourceId)
    {
        try
        {
            var db = GetOpenConnection();
            await db.ExecuteAsync("UPDATE Resources SET ExtractedText = NULL, ExtractedState = 0 WHERE ResourceId = @resourceId", new { resourceId });
            await CloseIsTempConnection(db);
            return new Result();
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result> DeleteResourceAsync(Guid id, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result();

            var db = GetOpenConnection();

            var sql = @"DELETE FROM Resources WHERE ResourceId = @Id";

            var r = await ExecuteNotedAsync(db, sql.ToString(), new { Id = id }, history);

            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotDeleted);

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<NoteTaskDto>>> GetNoteTasksAsync(Guid idNote)
    {
        try
        {
            var result = new Result<List<NoteTaskDto>>();

            var db = GetOpenConnection();

            var sql = @"SELECT
                        NoteTasks.NoteTaskId, NoteTasks.NoteId, NoteTasks.UserId, NoteTasks.CreationDateTime, 
                        NoteTasks.ModificationDateTime, NoteTasks.Description, NoteTasks.Tags, NoteTasks.Priority, NoteTasks.Resolved, 
                        NoteTasks.EstimatedTime, NoteTasks.SpentTime, NoteTasks.DifficultyLevel, NoteTasks.ExpectedStartDate, 
                        NoteTasks.ExpectedEndDate, NoteTasks.StartDate, NoteTasks.EndDate, Users.FullName as UserFullName
                FROM  NoteTasks LEFT OUTER JOIN
                        Users ON NoteTasks.UserId = Users.UserId
                WHERE (NoteTasks.NoteId = @idNote)
                ORDER BY [Priority], [CreationDateTime];";

            var entity = await db.QueryAsync<NoteTaskDto>(sql.ToString(), new { idNote });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    #region Tasks panel

    // The start of a task in the tasks panel (TaskPanelRules.EffectiveStart): its StartDate or its creation.
    private const string TaskPanelStart = "COALESCE(NoteTasks.StartDate, NoteTasks.CreationDateTime)";

    public async Task<Result<TasksPanelCountsDto>> GetTasksPanelCountsAsync(TasksPanelQueryDto query)
    {
        try
        {
            var result = new Result<TasksPanelCountsDto>();

            var db = GetOpenConnection();

            var parameters = new DynamicParameters();
            var sql = $@"SELECT
                    COALESCE(SUM(CASE WHEN {TaskPanelColumnCondition(EnumTaskPanelColumn.Resolved)} THEN 1 ELSE 0 END), 0) AS Resolved,
                    COALESCE(SUM(CASE WHEN {TaskPanelColumnCondition(EnumTaskPanelColumn.InProgress)} THEN 1 ELSE 0 END), 0) AS InProgress,
                    COALESCE(SUM(CASE WHEN {TaskPanelColumnCondition(EnumTaskPanelColumn.Pending)} THEN 1 ELSE 0 END), 0) AS Pending
                {GetTasksPanelFromWhere(query, db, parameters, true)};";
            result.Entity = await db.QuerySingleAsync<TasksPanelCountsDto>(sql, parameters);

            var totalParameters = new DynamicParameters();
            var sqlTotal = $"SELECT COUNT(*) {GetTasksPanelFromWhere(query, db, totalParameters, false)};";
            result.Entity.TotalWithoutWindow = await db.ExecuteScalarAsync<int>(sqlTotal, totalParameters);

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<TaskPanelItemDto>>> GetTasksPanelPageAsync(TasksPanelQueryDto query, EnumTaskPanelColumn column, int skip, int take)
    {
        try
        {
            var result = new Result<List<TaskPanelItemDto>>();

            var db = GetOpenConnection();

            var parameters = new DynamicParameters();
            var sql = $@"SELECT
                    NoteTasks.NoteTaskId, NoteTasks.NoteId, NoteTasks.UserId, NoteTasks.CreationDateTime,
                    NoteTasks.ModificationDateTime, NoteTasks.Description, NoteTasks.Tags, NoteTasks.Priority, NoteTasks.Resolved,
                    NoteTasks.EstimatedTime, NoteTasks.SpentTime, NoteTasks.DifficultyLevel, NoteTasks.ExpectedStartDate,
                    NoteTasks.ExpectedEndDate, NoteTasks.StartDate, NoteTasks.EndDate, Users.FullName AS UserFullName,
                    Notes.NoteNumber, Notes.Topic AS NoteTopic, Notes.Tags AS NoteTags, Notes.FolderId, Notes.NoteTypeId,
                    NoteTypes.Name AS NoteTypeName
                {GetTasksPanelFromWhere(query, db, parameters, true)}
                    AND {TaskPanelColumnCondition(column)}
                ORDER BY {(column == EnumTaskPanelColumn.Resolved
                    ? "NoteTasks.EndDate DESC, NoteTasks.NoteTaskId"
                    : $"{TaskPanelStart}, NoteTasks.CreationDateTime, NoteTasks.NoteTaskId")}";

            if (db.GetType().Name == "SqliteConnection")
                sql += " LIMIT @take OFFSET @skip;";
            else
                sql += " OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;";
            parameters.Add("skip", Math.Max(skip, 0));
            parameters.Add("take", Math.Max(take, 1));

            var entity = await db.QueryAsync<TaskPanelItemDto>(sql, parameters);
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<TasksPanelNearestDto>> GetTasksPanelNearestAsync(TasksPanelQueryDto query)
    {
        try
        {
            var result = new Result<TasksPanelNearestDto>(new TasksPanelNearestDto());

            var db = GetOpenConnection();

            var parameters = new DynamicParameters();
            var fromWhere = GetTasksPanelFromWhere(query, db, parameters, false);
            var lastStart = await db.ExecuteScalarAsync<DateTime?>($"SELECT MAX({TaskPanelStart}) {fromWhere} AND {TaskPanelStart} < @windowStart;", parameters);
            var lastEnd = await db.ExecuteScalarAsync<DateTime?>($"SELECT MAX(NoteTasks.EndDate) {fromWhere} AND NoteTasks.EndDate < @windowStart;", parameters);
            result.Entity.LastBefore = lastEnd == null || lastStart > lastEnd ? lastStart : lastEnd;
            result.Entity.FirstAfter = await db.ExecuteScalarAsync<DateTime?>($"SELECT MIN({TaskPanelStart}) {fromWhere} AND {TaskPanelStart} >= @windowEndNext;", parameters);

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // The tasks of the panel's filters (and with window, only those that overlap it: TaskPanelRules.Overlaps): FROM and
    // WHERE, with the window's and cut-off's parameters (days, compared with the first moment of the next day).
    private string GetTasksPanelFromWhere(TasksPanelQueryDto query, DbConnection db, DynamicParameters parameters, bool window)
    {
        var collate = GetAccentInsensitiveCollateSuffix(db);
        var sql = @" FROM NoteTasks INNER JOIN
                    Notes ON NoteTasks.NoteId = Notes.NoteId LEFT JOIN
                    Users ON NoteTasks.UserId = Users.UserId LEFT JOIN
                    NoteTypes ON Notes.NoteTypeId = NoteTypes.NoteTypeId
                WHERE 1 = 1";

        parameters.Add("windowStart", query.WindowStart.Date);
        parameters.Add("windowEndNext", query.WindowEnd.Date.AddDays(1));
        parameters.Add("cutOffNext", query.CutOff.Date.AddDays(1));

        if (query.ExcludeNoteTypeIds?.Count > 0)
        {
            sql += " AND (Notes.NoteTypeId IS NULL OR Notes.NoteTypeId NOT IN @excludeNoteTypeIds)";
            parameters.Add("excludeNoteTypeIds", query.ExcludeNoteTypeIds);
        }
        if (query.NoteTypeId != null)
        {
            sql += " AND Notes.NoteTypeId = @noteTypeId";
            parameters.Add("noteTypeId", query.NoteTypeId.Value);
        }
        if (query.UserId != null)
        {
            sql += " AND NoteTasks.UserId = @userId";
            parameters.Add("userId", query.UserId.Value);
        }
        if (query.FolderId != null)
        {
            if (query.IncludeChildFolders)
            {
                sql += " AND Notes.FolderId IN @folderIds";
                parameters.Add("folderIds", GetDescendantFolderIds(db, query.FolderId.Value));
            }
            else
            {
                sql += " AND Notes.FolderId = @folderId";
                parameters.Add("folderId", query.FolderId.Value);
            }
        }

        var tags = TaskPanelTags(query);
        if (tags.Count > 0)
        {
            var conditions = new List<string>();
            for (var i = 0; i < tags.Count; i++)
            {
                conditions.Add($"Notes.Tags{collate} LIKE @tag{i}");
                parameters.Add($"tag{i}", $"%{tags[i]}%");
            }
            sql += $" AND ({string.Join(" OR ", conditions)})";
        }

        if (!string.IsNullOrWhiteSpace(query.Text))
        {
            var noteNumber = TaskPanelNoteNumber(query.Text);
            if (noteNumber > 0)
            {
                sql += " AND Notes.NoteNumber = @noteNumber";
                parameters.Add("noteNumber", noteNumber);
            }
            else
            {
                sql += $" AND (NoteTasks.Tags{collate} LIKE @text OR NoteTasks.Description{collate} LIKE @text OR Notes.Topic{collate} LIKE @text)";
                parameters.Add("text", $"%{query.Text.Trim()}%");
            }
        }

        // An open task goes on until today: it reaches the window if today does.
        if (window)
            sql += $@" AND {TaskPanelStart} < @windowEndNext
                    AND ({TaskPanelStart} >= @windowStart OR NoteTasks.EndDate >= @windowStart"
                + (query.Today.Date >= query.WindowStart.Date ? " OR NoteTasks.EndDate IS NULL)" : ")");

        return sql;
    }

    // TaskPanelRules.Classify on the cut-off date.
    private static string TaskPanelColumnCondition(EnumTaskPanelColumn column) => column switch
    {
        EnumTaskPanelColumn.Pending => $"{TaskPanelStart} >= @cutOffNext",
        EnumTaskPanelColumn.Resolved => $"{TaskPanelStart} < @cutOffNext AND NoteTasks.EndDate < @cutOffNext",
        _ => $"{TaskPanelStart} < @cutOffNext AND (NoteTasks.EndDate IS NULL OR NoteTasks.EndDate >= @cutOffNext)"
    };

    // The words of the tags filter.
    private static List<string> TaskPanelTags(TasksPanelQueryDto query) =>
        query.Tags?.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToList() ?? new List<string>();

    // The text filter as a note number ("123" or "#123"), or 0.
    private static int TaskPanelNoteNumber(string text) =>
        int.TryParse(text.Trim().TrimStart('#'), out var number) && number > 0 ? number : 0;

    #endregion

    public async Task<Result<NoteTaskDto>> GetNoteTaskAsync(Guid idNoteTask)
    {            
        try
        {
            var result = new Result<NoteTaskDto>();

            var db = GetOpenConnection();

            var sql = @"SELECT 
                    NoteTasks.NoteTaskId, NoteTasks.NoteId, NoteTasks.UserId, NoteTasks.CreationDateTime, 
                    NoteTasks.ModificationDateTime, NoteTasks.Description, NoteTasks.Tags, NoteTasks.Priority, NoteTasks.Resolved, 
                    NoteTasks.EstimatedTime, NoteTasks.SpentTime, NoteTasks.DifficultyLevel, NoteTasks.ExpectedStartDate, 
                    NoteTasks.ExpectedEndDate, NoteTasks.StartDate, NoteTasks.EndDate, Users.FullName as UserFullName
                FROM  NoteTasks LEFT OUTER JOIN
                    Users ON NoteTasks.UserId = Users.UserId 
                WHERE NoteTaskId = @Id";

            var entity = await db.QueryFirstOrDefaultAsync<NoteTaskDto>(sql.ToString(), new { Id = idNoteTask });

            if (entity == null)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotFound);

            result.Entity = entity;

            await CloseIsTempConnection(db);
        
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

    }

    public async Task<Result<NoteTaskDto>> AddNoteTaskAsync(NoteTaskDto entity, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<NoteTaskDto>();

            var db = GetOpenConnection();

            entity.CreationDateTime = DateTime.Now;
            entity.ModificationDateTime = DateTime.Now;
            var sql = @"INSERT INTO [NoteTasks] 
                            (NoteTaskId, NoteId, UserId, CreationDateTime, ModificationDateTime, 
                            [Description], Tags, [Priority], Resolved, EstimatedTime, SpentTime, 
                            DifficultyLevel, ExpectedStartDate, ExpectedEndDate, StartDate, EndDate)
                        VALUES 
                            (@NoteTaskId, @NoteId, @UserId, @CreationDateTime, @ModificationDateTime, 
                            @Description, @Tags, @Priority, @Resolved, @EstimatedTime, @SpentTime, 
                            @DifficultyLevel, @ExpectedStartDate, @ExpectedEndDate, @StartDate, @EndDate
                            )";

            var r = await ExecuteNotedAsync(db, sql.ToString(),
                new {
                    entity.NoteTaskId,
                    entity.NoteId,
                    entity.UserId,
                    entity.CreationDateTime,
                    entity.ModificationDateTime,
                    entity.Description,
                    entity.Tags,
                    entity.Priority,
                    entity.Resolved,
                    entity.EstimatedTime,
                    entity.SpentTime,
                    entity.DifficultyLevel,
                    entity.ExpectedStartDate,
                    entity.ExpectedEndDate,
                    entity.StartDate,
                    entity.EndDate
                }, history);

            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotInserted);

            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<NoteTaskDto>> UpdateNoteTaskAsync(NoteTaskDto entity, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<NoteTaskDto>();

            var db = GetOpenConnection();

            entity.ModificationDateTime = DateTime.Now;

            var sql = @"UPDATE [NoteTasks] SET                     
                    NoteId = @NoteId, 
                    UserId = @UserId, 
                    CreationDateTime = @CreationDateTime, 
                    ModificationDateTime = @ModificationDateTime, 
                    [Description] = @Description, 
                    Tags = @Tags, 
                    [Priority] = @Priority, 
                    Resolved = @Resolved, 
                    EstimatedTime = @EstimatedTime, 
                    SpentTime = @SpentTime, 
                    DifficultyLevel = @DifficultyLevel, 
                    ExpectedStartDate = @ExpectedStartDate, 
                    ExpectedEndDate = @ExpectedEndDate, 
                    StartDate = @StartDate, 
                    EndDate = @EndDate
                WHERE NoteTaskId = @NoteTaskId";

            var r = await ExecuteNotedAsync(db, sql.ToString(),
                new {
                    entity.NoteTaskId,
                    entity.NoteId,
                    entity.UserId,
                    entity.CreationDateTime,
                    entity.ModificationDateTime,
                    entity.Description,
                    entity.Tags,
                    entity.Priority,
                    entity.Resolved,
                    entity.EstimatedTime,
                    entity.SpentTime,
                    entity.DifficultyLevel,
                    entity.ExpectedStartDate,
                    entity.ExpectedEndDate,
                    entity.StartDate,
                    entity.EndDate
                }, history);

            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotUpdated);

            result.Entity = entity;

            await CloseIsTempConnection(db);
        
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result> DeleteNoteTaskAsync(Guid id, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result();

            var db = GetOpenConnection();

            var sql = @"DELETE FROM NoteTasks WHERE NoteTaskId = @Id";

            var r = await ExecuteNotedAsync(db, sql.ToString(), new { Id = id }, history);

            if (r == 0)             
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotDeleted);

            await CloseIsTempConnection(db);
        
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<KMessageDto>>> GetMessagesAsync(Guid noteId)
    {
        try
        {
            var result = new Result<List<KMessageDto>>();

            var db = GetOpenConnection();

            var sql = @"
                SELECT
                    KMessages.KMessageId, KMessages.NoteId, KMessages.ActionType, KMessages.NotificationType, 
                    KMessages.AlarmType, KMessages.[Comment], KMessages.AlarmActivated, KMessages.AlarmDateTime, 
                    KMessages.AlarmMinutes, KMessages.UserId, Users.FullName AS UserFullName
                FROM  KMessages LEFT JOIN
                    Users ON KMessages.UserId = Users.UserId
                WHERE (KMessages.NoteId = @noteId)
                ORDER BY KMessages.AlarmDateTime;";

            var entity = await db.QueryAsync<KMessageDto>(sql.ToString(), new { noteId });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<KMessageDto>> GetMessageAsync(Guid messageId)
    {
        try
        {
            var result = new Result<KMessageDto>();

            var db = GetOpenConnection();

            var sql = @"
                SELECT                        
                    KMessages.KMessageId, KMessages.NoteId, KMessages.ActionType, KMessages.NotificationType, 
                    KMessages.AlarmType, KMessages.[Comment], KMessages.AlarmActivated, KMessages.AlarmDateTime, 
                    KMessages.AlarmMinutes, KMessages.UserId, Users.FullName AS UserFullName
                FROM  KMessages LEFT JOIN
                        Users ON KMessages.UserId = Users.UserId  
                WHERE KMessageId = @Id";

            var entity = await db.QueryFirstOrDefaultAsync<KMessageDto>(sql.ToString(), new { Id = messageId });

            if (entity == null)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotFound);

            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<KMessageDto>> AddMessageAsync(KMessageDto entity, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<KMessageDto>();

            var db = GetOpenConnection();

            var sql = @"INSERT INTO KMessages (KMessageId, UserId, NoteId, ActionType, 
                            NotificationType, AlarmType, Comment,
                            AlarmActivated, AlarmDateTime, AlarmMinutes )
                        VALUES (@KMessageId, @UserId, @NoteId, @ActionType, 
                            @NotificationType, @AlarmType, @Comment, 
                            @AlarmActivated, @AlarmDateTime, @AlarmMinutes)";

            var r = await ExecuteNotedAsync(db, sql.ToString(),
                new
                {
                    entity.KMessageId,
                    entity.UserId,
                    entity.NoteId,
                    entity.ActionType,
                    entity.NotificationType,
                    entity.AlarmType,
                    entity.Comment,
                    entity.AlarmActivated,
                    entity.AlarmDateTime,
                    entity.AlarmMinutes
                }, history);

            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotInserted);

            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async  Task<Result<KMessageDto>> UpdateMessageAsync(KMessageDto entity, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<KMessageDto>();

            var db = GetOpenConnection();

            var sql = @"UPDATE KMessages SET                         
                    UserId = @UserId, 
                    NoteId = @NoteId, 
                    ActionType = @ActionType, 
                    NotificationType = @NotificationType, 
                    AlarmType = @AlarmType,                         
                    Comment = @Comment,                                                 
                    AlarmActivated = @AlarmActivated, 
                    AlarmDateTime = @AlarmDateTime, 
                    AlarmMinutes = @AlarmMinutes
                WHERE KMessageId = @KMessageId";

            var r = await ExecuteNotedAsync(db, sql.ToString(),
                new { entity.KMessageId, entity.UserId, entity.NoteId, entity.ActionType, entity.NotificationType,
                    entity.AlarmType, entity.Comment,  entity.AlarmActivated, entity.AlarmDateTime, entity.AlarmMinutes
                }, history);

            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotUpdated);

            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result> DeleteMessageAsync(Guid messageId, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result();

            var db = GetOpenConnection();

            var sql = @"DELETE FROM KMessages WHERE KMessageId = @Id";

            var r = await ExecuteNotedAsync(db, sql.ToString(), new { Id = messageId }, history);

            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotDeleted);

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<WindowDto>> GetWindowAsync(Guid noteId, Guid userId)
    {
        try
        {
            var result = new Result<WindowDto>();

            var db = GetOpenConnection();

            var sql = @"
                SELECT                        
                    WindowId, NoteId, UserId, Host, Visible, AlwaysOnTop, PosX, PosY, Width, Height, FontName, 
                    FontSize, FontBold, FontItalic, FontUnderline, FontStrikethru, ForeColor, 
                    TitleColor, TextTitleColor, NoteColor, TextNoteColor
                FROM Windows  
                WHERE NoteId = @NoteId and UserId = @UserId";

            var entity = await db.QueryFirstOrDefaultAsync<WindowDto>(sql.ToString(), new { NoteId = noteId, UserId = userId });

            if (entity == null)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotFound);

            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<WindowDto>> AddWindowAsync(WindowDto entity)
    {
        try
        {
            var result = new Result<WindowDto>();

            var db = GetOpenConnection();

            var sql = @"INSERT INTO Windows 
                            (WindowId, NoteId, UserId, Host, Visible, AlwaysOnTop, PosX, PosY, Width, Height, FontName, 
                            FontSize, FontBold, FontItalic, FontUnderline, FontStrikethru, ForeColor, 
                            TitleColor, TextTitleColor, NoteColor, TextNoteColor )
                        VALUES (@WindowId, @NoteId, @UserId, @Host, @Visible, @AlwaysOnTop, @PosX, @PosY, @Width, @Height, @FontName, 
                            @FontSize, @FontBold, @FontItalic, @FontUnderline, @FontStrikethru, @ForeColor, 
                            @TitleColor, @TextTitleColor, @NoteColor, @TextNoteColor)";

            var r = await db.ExecuteAsync(sql.ToString(),
                new
                {
                    entity.WindowId,
                    entity.NoteId,
                    entity.UserId,
                    entity.Host,
                    entity.Visible,
                    entity.AlwaysOnTop,
                    entity.PosX,
                    entity.PosY,
                    entity.Width,
                    entity.Height,
                    entity.FontName,
                    entity.FontSize,
                    entity.FontBold,
                    entity.FontItalic,
                    entity.FontUnderline,
                    entity.FontStrikethru,
                    entity.ForeColor,
                    entity.TitleColor,
                    entity.TextTitleColor,
                    entity.NoteColor,
                    entity.TextNoteColor
                });

            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotInserted);

            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<WindowDto>> UpdateWindowAsync(WindowDto entity)
    {
        try
        {
            var result = new Result<WindowDto>();

            var db = GetOpenConnection();

            var sql = @"UPDATE Windows SET                                                 
                    NoteId = @NoteId,
                    UserId = @UserId,
                    Host = @Host,
                    Visible = @Visible,
                    AlwaysOnTop = @AlwaysOnTop,
                    PosX = @PosX,
                    PosY = @PosY,
                    Width = @Width,
                    Height = @Height,
                    FontName = @FontName,
                    FontSize = @FontSize,
                    FontBold = @FontBold,
                    FontItalic = @FontItalic,
                    FontUnderline = @FontUnderline,
                    FontStrikethru = @FontStrikethru,
                    ForeColor = @ForeColor,
                    TitleColor = @TitleColor,
                    TextTitleColor = @TextTitleColor,
                    NoteColor = @NoteColor,
                    TextNoteColor = @TextNoteColor
                WHERE WindowId = @WindowId";

            var r = await db.ExecuteAsync(sql.ToString(),
                new
                {
                    entity.WindowId,
                    entity.NoteId,
                    entity.UserId,
                    entity.Host,
                    entity.Visible,
                    entity.AlwaysOnTop,
                    entity.PosX,
                    entity.PosY,
                    entity.Width,
                    entity.Height,
                    entity.FontName,
                    entity.FontSize,
                    entity.FontBold,
                    entity.FontItalic,
                    entity.FontUnderline,
                    entity.FontStrikethru,
                    entity.ForeColor,
                    entity.TitleColor,
                    entity.TextTitleColor,
                    entity.NoteColor,
                    entity.TextNoteColor
                });

            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotUpdated);            

            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<NoteClassificationDto>>> GetClassificationsAsync()
    {
        try
        {
            var db = GetOpenConnection();
            var rows = await db.QueryAsync<NoteClassificationDto>("SELECT NoteId, NoteNumber, FolderId, NoteTypeId, Tags FROM Notes;");
            await CloseIsTempConnection(db);
            return new Result<List<NoteClassificationDto>>(rows.ToList());
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<NoteTextDto>>> GetNoteTextsAsync(IReadOnlyCollection<Guid> noteIds)
    {
        try
        {
            var texts = new List<NoteTextDto>();
            var db = GetOpenConnection();
            // 500 ids per query (SQL Server allows 2100 parameters).
            foreach (var ids in (noteIds ?? Array.Empty<Guid>()).Distinct().Chunk(500))
                texts.AddRange(await db.QueryAsync<NoteTextDto>("SELECT NoteId, Topic, Description, ContentType FROM Notes WHERE NoteId IN @ids;", new { ids }));
            await CloseIsTempConnection(db);
            return new Result<List<NoteTextDto>>(texts);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<Guid>>> GetForgottenNoteIdsAsync(DateTime before, int maxStoredCharacters)
    {
        try
        {
            var db = GetOpenConnection();
            var length = db.GetType().Name == "SqliteConnection" ? "LENGTH" : "LEN";
            var rows = await db.QueryAsync<Guid>($@"SELECT n.NoteId FROM Notes n
                WHERE n.ModificationDateTime < @before AND (n.Description IS NULL OR {length}(n.Description) < @maxStoredCharacters)
                    AND NOT EXISTS (SELECT 1 FROM Resources r WHERE r.NoteId = n.NoteId)
                    AND NOT EXISTS (SELECT 1 FROM NoteTasks t WHERE t.NoteId = n.NoteId)
                    AND NOT EXISTS (SELECT 1 FROM KMessages m WHERE m.NoteId = n.NoteId AND m.AlarmActivated = 1);",
                new { before, maxStoredCharacters });
            await CloseIsTempConnection(db);
            return new Result<List<Guid>>(rows.ToList());
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<NoteSelectionSourceDto>>> GetSelectionSourcesAsync(DateTime from, DateTime to, IReadOnlyCollection<Guid> alsoNoteIds = null)
    {
        try
        {
            // The conditions on the tasks without COALESCE, for the indexes of NoteTasks.StartDate/EndDate (revision 6).
            const string activity = @"((t.StartDate >= @from AND t.StartDate < @to)
                OR (t.StartDate IS NULL AND t.CreationDateTime >= @from AND t.CreationDateTime < @to)
                OR (t.EndDate >= @from AND t.EndDate < @to))";
            var select = $@"SELECT n.NoteId, n.NoteNumber, n.Topic, n.Description, n.ContentType, n.Tags, n.FolderId, n.NoteTypeId,
                    n.CreationDateTime, n.ModificationDateTime,
                    (SELECT COUNT(*) FROM NoteTasks t WHERE t.NoteId = n.NoteId) AS Tasks,
                    (SELECT COUNT(*) FROM NoteTasks t WHERE t.NoteId = n.NoteId AND {activity}) AS TasksWithActivity,
                    (SELECT COUNT(*) FROM Resources r WHERE r.NoteId = n.NoteId) AS Resources,
                    (SELECT COUNT(*) FROM TraceNotes tr WHERE tr.FromId = n.NoteId OR tr.ToId = n.NoteId) AS Relations
                FROM Notes n";
            var db = GetOpenConnection();
            var rows = (await db.QueryAsync<NoteSelectionSourceDto>($@"{select}
                WHERE (n.ModificationDateTime >= @from AND n.ModificationDateTime < @to)
                    OR EXISTS (SELECT 1 FROM NoteTasks t WHERE t.NoteId = n.NoteId AND {activity});", new { from, to })).ToList();
            // 3a.3 (A10): the notes the history adds, 500 ids per query (SQL Server allows 2100 parameters).
            var found = rows.Select(r => r.NoteId).ToHashSet();
            foreach (var ids in (alsoNoteIds ?? Array.Empty<Guid>()).Where(id => !found.Contains(id)).Distinct().Chunk(500))
                rows.AddRange(await db.QueryAsync<NoteSelectionSourceDto>($"{select} WHERE n.NoteId IN @ids;", new { from, to, ids }));
            await CloseIsTempConnection(db);
            return new Result<List<NoteSelectionSourceDto>>(rows);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<NoteAttributeValueDto>>> GetAttributeValuesAsync(IReadOnlyCollection<Guid> kattributeIds)
    {
        try
        {
            if (kattributeIds == null || kattributeIds.Count == 0)
                return new Result<List<NoteAttributeValueDto>>(new List<NoteAttributeValueDto>());
            var db = GetOpenConnection();
            var rows = await db.QueryAsync<NoteAttributeValueDto>(@"SELECT NoteId, KAttributeId, Value FROM NoteKAttributes
                WHERE KAttributeId IN @kattributeIds AND Value IS NOT NULL AND Value <> '';", new { kattributeIds });
            await CloseIsTempConnection(db);
            return new Result<List<NoteAttributeValueDto>>(rows.ToList());
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<int>> CountNotesInFolderAsync(Guid folderId)
    {
        try
        {
            var result = new Result<int>();
            var db = GetOpenConnection();

            var sql = @"SELECT COUNT(*) FROM Notes WHERE FolderId = @folderId";
            var countNotes = await db.ExecuteScalarAsync<int>(sql.ToString(), new { folderId });                    
            result.Entity = countNotes;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<int>> CountMessagesByUserAsync(Guid userId)
    {
        try
        {
            var result = new Result<int>();
            var db = GetOpenConnection();

            var sql = @"SELECT COUNT(*) FROM KMessages WHERE UserId = @userId";
            var count = await db.ExecuteScalarAsync<int>(sql, new { userId });
            result.Entity = count;

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<int>> CountWindowsByUserAsync(Guid userId)
    {
        try
        {
            var result = new Result<int>();
            var db = GetOpenConnection();

            var sql = @"SELECT COUNT(*) FROM Windows WHERE UserId = @userId";
            var count = await db.ExecuteScalarAsync<int>(sql, new { userId });
            result.Entity = count;

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<int>> CountTasksByUserAsync(Guid userId)
    {
        try
        {
            var result = new Result<int>();
            var db = GetOpenConnection();

            var sql = @"SELECT COUNT(*) FROM NoteTasks WHERE UserId = @userId";
            var count = await db.ExecuteScalarAsync<int>(sql, new { userId });
            result.Entity = count;

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<Guid>>> GetExistingNoteIdsAsync(IReadOnlyCollection<Guid> noteIds)
    {
        try
        {
            var existing = new List<Guid>();
            if (noteIds == null || noteIds.Count == 0)
                return new Result<List<Guid>> { Entity = existing };

            var db = GetOpenConnection();
            // 500 ids per query (SQL Server allows 2100 parameters).
            foreach (var ids in noteIds.Distinct().Chunk(500))
                existing.AddRange(await db.QueryAsync<Guid>("SELECT NoteId FROM Notes WHERE NoteId IN @ids", new { ids }));
            await CloseIsTempConnection(db);
            return new Result<List<Guid>> { Entity = existing };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<NoteTitleDto>>> GetNoteTitlesAsync(IReadOnlyCollection<Guid> noteIds)
    {
        try
        {
            var titles = new List<NoteTitleDto>();
            if (noteIds == null || noteIds.Count == 0)
                return new Result<List<NoteTitleDto>> { Entity = titles };

            var db = GetOpenConnection();
            // 500 ids per query (SQL Server allows 2100 parameters).
            foreach (var ids in noteIds.Distinct().Chunk(500))
                titles.AddRange(await db.QueryAsync<NoteTitleDto>(
                    "SELECT NoteId, NoteNumber, Topic, NoteTypeId FROM Notes WHERE NoteId IN @ids", new { ids }));
            await CloseIsTempConnection(db);
            return new Result<List<NoteTitleDto>> { Entity = titles };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<Guid>>> GetVisibleNotesIdAsync(Guid userId)
    {
        try
        {
            var result = new Result<List<Guid>>();

            var db = GetOpenConnection();

            var sql = "SELECT [NoteId] from [Windows] where UserId = @userId and Visible = 1;";
                
            var entity = await db.QueryAsync<Guid>(sql.ToString(), new { userId });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<Guid>>> GetAlarmNotesIdAsync(Guid userId, EnumNotificationType? notificationType = null)
    {
        try
        {
            var result = new Result<List<Guid>>();

            var db = GetOpenConnection();
            var alarm = DateTime.Now;
            EnumNotificationType notType = EnumNotificationType.PostIt;

            var sql = "SELECT * from [KMessages] where UserId = @userId and [AlarmDateTime] <= @alarm and [AlarmActivated] = 1 and NoteId is not null";

            if(notificationType != null)
            {
                notType = (EnumNotificationType)notificationType;
                sql += " and NotificationType = @notType";
            }                                   
                
            var messageList = await db.QueryAsync<KMessageDto>(sql.ToString(), new { userId, alarm, notType });

            foreach (var m in messageList)
            {
                m.ApplyAlarmControl();
                await UpdateMessageAsync(m);
            }

            result.Entity = messageList.Select(m => (Guid)m.NoteId).ToList();
                
            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<KMessageDto>>> ConsumeDueMessagesAsync(Guid? userId, EnumNotificationType notificationType)
    {
        try
        {
            var result = new Result<List<KMessageDto>>(new List<KMessageDto>());
            var now = DateTime.Now;

            var db = GetOpenConnection();

            var sql = @"
                SELECT
                    KMessages.KMessageId, KMessages.NoteId, KMessages.ActionType, KMessages.NotificationType,
                    KMessages.AlarmType, KMessages.[Comment], KMessages.AlarmActivated, KMessages.AlarmDateTime,
                    KMessages.AlarmMinutes, KMessages.UserId, Users.FullName AS UserFullName
                FROM  KMessages LEFT JOIN
                    Users ON KMessages.UserId = Users.UserId
                WHERE KMessages.AlarmActivated = 1 AND KMessages.AlarmDateTime <= @now AND KMessages.NoteId IS NOT NULL
                    AND KMessages.NotificationType = @notificationType";
            if (userId != null)
                sql += " AND KMessages.UserId = @userId";

            var dueMessages = await db.QueryAsync<KMessageDto>(sql, new { now, notificationType, userId });

            // Only if nobody consumed it meanwhile (it would no longer be activated and due).
            var sqlConsume = @"UPDATE KMessages SET AlarmDateTime = @AlarmDateTime, AlarmActivated = @AlarmActivated
                WHERE KMessageId = @KMessageId AND AlarmActivated = 1 AND AlarmDateTime <= @now";

            foreach (var due in dueMessages)
            {
                var next = due.GetSimpleDto<KMessageDto>();
                next.ApplyAlarmControl();

                var consumed = await db.ExecuteAsync(sqlConsume, new { next.AlarmDateTime, next.AlarmActivated, due.KMessageId, now });
                if (consumed == 1)
                    result.Entity.Add(due);
            }

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<AlarmCalendarItemDto>>> GetCalendarAlarmsAsync(AlarmsCalendarFilterDto filter)
    {
        try
        {
            var result = new Result<List<AlarmCalendarItemDto>>();

            var db = GetOpenConnection();

            var sql = @"
                SELECT
                    KMessages.KMessageId, KMessages.NoteId, KMessages.ActionType, KMessages.NotificationType,
                    KMessages.AlarmType, KMessages.[Comment], KMessages.AlarmActivated, KMessages.AlarmDateTime,
                    KMessages.AlarmMinutes, KMessages.UserId, Users.FullName AS UserFullName,
                    Notes.NoteNumber, Notes.Topic AS NoteTopic, Notes.CreationDateTime AS NoteCreationDateTime
                FROM  KMessages INNER JOIN
                    Notes ON KMessages.NoteId = Notes.NoteId LEFT JOIN
                    Users ON KMessages.UserId = Users.UserId
                WHERE KMessages.AlarmDateTime IS NOT NULL
                    AND ((KMessages.AlarmDateTime >= @Start AND KMessages.AlarmDateTime < @End)
                        OR (KMessages.AlarmActivated = 1 AND KMessages.AlarmType <> @standard))";
            if (!filter.IncludeDeactivated)
                sql += " AND KMessages.AlarmActivated = 1";
            if (filter.UserId != null)
                sql += " AND KMessages.UserId = @UserId";
            if (filter.AlarmTypes?.Count > 0)
                sql += " AND KMessages.AlarmType IN @alarmTypes";
            if (filter.NotificationTypes?.Count > 0)
                sql += " AND KMessages.NotificationType IN @notificationTypes";
            sql += " ORDER BY KMessages.AlarmDateTime;";

            var entity = await db.QueryAsync<AlarmCalendarItemDto>(sql, new
            {
                filter.Start,
                filter.End,
                filter.UserId,
                standard = EnumAlarmType.Standard,
                alarmTypes = filter.AlarmTypes,
                notificationTypes = filter.NotificationTypes
            });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<bool>> PatchFolderAsync(Guid noteId, Guid folderId, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<bool>();

            var db = GetOpenConnection();
            DbTransaction transaction = null;

            // The note and its row of the history, in one transaction.
            try
            {
                transaction = await BeginTransactionAsync(db);

                // Moving a note modifies it (KNote Atlas, stage 2, D6).
                var sql = @"UPDATE Notes SET
                        FolderId = @FolderId,
                        ModificationDateTime = @ModificationDateTime
                    WHERE NoteId = @NoteId";

                var r = await db.ExecuteAsync(sql.ToString(),
                    new
                    {
                        NoteId = noteId,
                        FolderId = folderId,
                        ModificationDateTime = DateTime.Now
                    }, transaction);

                if (r == 0)
                    result.AddErrorMessage(KntTexts.FolderRepository_EntityNotUpdated);
                else
                {
                    await KntHistoryWriter.WriteAsync(db, transaction, history);
                    await transaction.CommitAsync();
                }

                result.Entity = true;
            }
            finally
            {
                if (transaction != null)
                    await transaction.DisposeAsync();
                await CloseIsTempConnection(db);
            }

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<bool>> PatchChangeTagsAsync(Guid noteId, string oldTag, string newTag, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<bool>();
            var sql = "";

            var db = GetOpenConnection();
            DbTransaction transaction = null;

            // The note and its row of the history, in one transaction.
            try
            {
                transaction = await BeginTransactionAsync(db);

                sql = @"Select Tags FROM Notes WHERE NoteId = @NoteId";
                var actualTag = await db.ExecuteScalarAsync<string>(sql.ToString(), new { NoteId = noteId }, transaction);
                actualTag = NoteChangeRules.ChangeTag(actualTag, oldTag, newTag);

                // Changing its tags modifies the note (KNote Atlas, stage 2, D6).
                sql = @"UPDATE Notes SET Tags = @NewTag, ModificationDateTime = @ModificationDateTime WHERE NoteId = @NoteId";
                var r = await db.ExecuteAsync(sql.ToString(), new { NoteId = noteId, NewTag = actualTag, ModificationDateTime = DateTime.Now }, transaction);
                if (r == 0)
                    result.AddErrorMessage(KntTexts.FolderRepository_EntityNotUpdated);
                else
                {
                    await KntHistoryWriter.WriteAsync(db, transaction, history);
                    await transaction.CommitAsync();
                }

                result.Entity = true;
            }
            finally
            {
                if (transaction != null)
                    await transaction.DisposeAsync();
                await CloseIsTempConnection(db);
            }

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    #endregion

    #region Private methods

    private int GetNextNoteNumber(DbConnection db, DbTransaction transaction = null)
    {
        // TODO: Look here for a more efficient implementation
        var sql = "SELECT MAX(NoteNumber) FROM Notes";
        var result = db.ExecuteScalar<int>(sql, transaction: transaction);
            
        return result + 1;
    }

    private long GetCountNotes(DbConnection db, string filter, DynamicParameters parameters)
    {
        var sql =
            @"SELECT count(*)
            FROM Notes "
            + filter;

        var result = db.ExecuteScalar(sql, parameters);

        return (result == null) ? 0 : Convert.ToInt64(result);
    }

    private string GetSelectNotes()
    {
        return @"SELECT NoteId, NoteNumber, Topic, CreationDateTime, ModificationDateTime,            
                        [Description], ContentType, Script, InternalTags, Tags, [Priority], FolderId, NoteTypeId
                FROM Notes ";
    }

    // The ORDER BY of the order asked for (only a known column name gets into the SQL), with the note number
    // breaking ties so that the pages don't overlap; defaultOrderBy if none (or an unknown column) is asked.
    private static string GetOrderBy(string orderColumn, bool ascending, string defaultOrderBy)
    {
        if (!NoteOrderCriteria.IsSortableColumn(orderColumn))
            return defaultOrderBy;

        var orderBy = $" ORDER BY [{orderColumn}] {(ascending ? "ASC" : "DESC")}";
        if (orderColumn != "NoteNumber")
            orderBy += ", NoteNumber";
        return orderBy + " ";
    }

    private string GetMinimalSelectNotes()
    {
        return @"SELECT NoteId, NoteNumber, Topic, CreationDateTime, ModificationDateTime,            
                        InternalTags, Tags, [Priority], FolderId
                FROM Notes ";
    }

    // SQL Server's built-in accent-insensitive collation. SQLite has no equivalent collation, so
    // there LIKE is instead made accent-insensitive by overriding SQLite's "like" function
    // (see KntSqliteAccentFunctions), and this suffix must stay empty on that connection.
    private const string AccentInsensitiveCollate = " COLLATE Latin1_General_100_CI_AI_SC";

    private static string GetAccentInsensitiveCollateSuffix(DbConnection db) =>
        db.GetType().Name == "SqliteConnection" ? "" : AccentInsensitiveCollate;

    private string GetWhereFilterNotesInfoDto(NotesFilterDto notesFilter, DbConnection db, DynamicParameters parameters)
    {
        string strWhere = "" ;
        var collate = GetAccentInsensitiveCollateSuffix(db);
        int paramIndex = 0;

        if (notesFilter.FolderId != null)
        {
            strWhere = AddAndToStringSQL(strWhere);
            if (notesFilter.IncludeChildFolders)
            {
                var folderIds = GetDescendantFolderIds(db, notesFilter.FolderId.Value);
                var folderIdsParam = $"wFolderIds{paramIndex++}";
                parameters.Add(folderIdsParam, folderIds);
                strWhere += $"FolderId IN @{folderIdsParam} ";
            }
            else
            {
                var folderIdParam = $"wFolderId{paramIndex++}";
                parameters.Add(folderIdParam, notesFilter.FolderId.Value);
                strWhere += $"FolderId = @{folderIdParam} ";
            }
        }

        if (notesFilter.NoteTypeId != null)
        {
            strWhere = AddAndToStringSQL(strWhere);
            var noteTypeIdParam = $"wNoteTypeId{paramIndex++}";
            parameters.Add(noteTypeIdParam, notesFilter.NoteTypeId.Value);
            strWhere += $"NoteTypeId = @{noteTypeIdParam} ";
        }

        if (!string.IsNullOrEmpty(notesFilter.Topic))
        {
            strWhere = AddAndToStringSQL(strWhere);
            var topicParam = $"wTopic{paramIndex++}";
            parameters.Add(topicParam, $"%{notesFilter.Topic}%");
            strWhere += $"Topic{collate} LIKE @{topicParam} ";
        }

        if (!string.IsNullOrEmpty(notesFilter.Tags))
        {
            strWhere = AddAndToStringSQL(strWhere);
            var tagsParam = $"wTags{paramIndex++}";
            parameters.Add(tagsParam, $"%{notesFilter.Tags}%");
            strWhere += $"Tags{collate} LIKE @{tagsParam} ";
        }

        if (!string.IsNullOrEmpty(notesFilter.Description))
        {
            strWhere = AddAndToStringSQL(strWhere);
            var descriptionParam = $"wDescription{paramIndex++}";
            parameters.Add(descriptionParam, $"%{notesFilter.Description}%");
            // KNote Atlas, stage 4 (4.6a): also in the note's tasks and resources, if chosen.
            var descriptionParts = new List<string> { $"Description{collate} LIKE @{descriptionParam}" };
            if (notesFilter.SearchInNoteTasks)
                descriptionParts.Add(NoteTasksCondition(descriptionParam, collate));
            if (notesFilter.SearchInResources)
                descriptionParts.Add(ResourcesCondition(descriptionParam, collate, notesFilter.ResourcesExcludedNoteTypeIds, parameters));
            strWhere += "(" + string.Join(" OR ", descriptionParts) + ") ";
        }

        if (notesFilter.TaskUserId != null)
        {
            strWhere = AddAndToStringSQL(strWhere);
            var taskUserIdParam = $"wTaskUserId{paramIndex++}";
            parameters.Add(taskUserIdParam, notesFilter.TaskUserId.Value);
            strWhere += $"Notes.NoteId IN (SELECT NoteTasks.NoteId FROM NoteTasks WHERE NoteTasks.UserId = @{taskUserIdParam}) ";
        }

        void AddDateCondition(string column, string comparison, DateTime? date)
        {
            if (date == null)
                return;
            strWhere = AddAndToStringSQL(strWhere);
            var dateParam = $"wDate{paramIndex++}";
            parameters.Add(dateParam, date.Value);
            strWhere += $"Notes.{column} {comparison} @{dateParam} ";
        }

        // The last day is included: up to the start of the next one.
        AddDateCondition("CreationDateTime", ">=", notesFilter.CreatedFrom?.Date);
        AddDateCondition("CreationDateTime", "<", notesFilter.CreatedTo?.Date.AddDays(1));
        AddDateCondition("ModificationDateTime", ">=", notesFilter.ModifiedFrom?.Date);
        AddDateCondition("ModificationDateTime", "<", notesFilter.ModifiedTo?.Date.AddDays(1));

        if (notesFilter.ExcludeNoteTypeIds?.Count > 0)
        {
            strWhere = AddAndToStringSQL(strWhere);
            var excludeParam = $"wExcludeNoteTypeIds{paramIndex++}";
            parameters.Add(excludeParam, notesFilter.ExcludeNoteTypeIds);
            strWhere += $"(Notes.NoteTypeId IS NULL OR Notes.NoteTypeId NOT IN @{excludeParam}) ";
        }

        // A TagsValue is found by one of its values too («Computers» in «Computers, Manufacturers»): its first one, one in the middle or
        // its last one (TagsValueRules.LikePatterns, the same in the EF repository).
        foreach (var f in notesFilter.AttributesFilter)
        {
            strWhere = AddAndToStringSQL(strWhere);
            var atrIdParam = $"wAtrId{paramIndex++}";
            var atrValueParam = $"wAtrValue{paramIndex++}";
            parameters.Add(atrIdParam, f.AtrId);
            parameters.Add(atrValueParam, f.Value);
            var (first, middle, last) = TagsValueRules.LikePatterns(f.Value);
            var tags = "";
            if (first != null)
            {
                var typeParam = $"wAtrType{paramIndex++}";
                var firstParam = $"wAtrFirst{paramIndex++}";
                var middleParam = $"wAtrMiddle{paramIndex++}";
                var lastParam = $"wAtrLast{paramIndex++}";
                parameters.Add(typeParam, (int)EnumKAttributeDataType.TagsValue);
                parameters.Add(firstParam, first);
                parameters.Add(middleParam, middle);
                parameters.Add(lastParam, last);
                tags = $@" OR (EXISTS (SELECT 1 FROM KAttributes WHERE KAttributes.KAttributeId = NoteKAttributes.KAttributeId
                                    AND KAttributes.KAttributeDataType = @{typeParam})
                            AND (NoteKAttributes.Value LIKE @{firstParam} OR NoteKAttributes.Value LIKE @{middleParam}
                                OR NoteKAttributes.Value LIKE @{lastParam}))";
            }
            strWhere += $@" Notes.NoteId in (SELECT [NoteKAttributes].NoteId FROM NoteKAttributes
                                WHERE [NoteKAttributes].NoteId = [Notes].NoteId
                                    AND NoteKAttributes.KAttributeId = @{atrIdParam}
                                    AND (NoteKAttributes.Value = @{atrValueParam}{tags}) ) ";
        }

        if (!string.IsNullOrEmpty(strWhere))
            strWhere = " WHERE " + strWhere;

        return strWhere;
    }

    private string AddAndToStringSQL (string str)
    {
        if (!string.IsNullOrEmpty(str))
            str += " AND ";
        return str;
    }

    // Positive (non-negated) match for one search token: Topic/Tags, optionally Description, and
    // optionally any related NoteTasks row (1-to-n) whose own Tags/Description matches too, and (KNote Atlas, D18) any
    // resource whose description or text read matches.
    private string BuildSearchTokenCondition(string token, string collate, bool searchDescription, bool searchInNoteTasks,
        bool searchInResources, List<Guid> resourcesExcluded, DynamicParameters parameters, ref int paramIndex)
    {
        var tokenParam = $"tok{paramIndex++}";
        parameters.Add(tokenParam, $"%{token}%");

        var parts = new List<string>
        {
            $"Topic{collate} LIKE @{tokenParam}",
            $"Tags{collate} LIKE @{tokenParam}"
        };

        if (searchDescription)
            parts.Add($"Description{collate} LIKE @{tokenParam}");

        if (searchInNoteTasks)
            parts.Add(NoteTasksCondition(tokenParam, collate));

        if (searchInResources)
            parts.Add(ResourcesCondition(tokenParam, collate, resourcesExcluded, parameters));

        return "(" + string.Join(" OR ", parts) + ")";
    }

    // Negated match (a "!token") for one search token: every field checked above must NOT match. A field without a value doesn't
    // have the word: in SQL Server "NULL NOT LIKE" is not true, and it left out every note without tags or description.
    private string BuildSearchTokenNotCondition(string tokenNot, string collate, bool searchDescription, bool searchInNoteTasks,
        bool searchInResources, List<Guid> resourcesExcluded, DynamicParameters parameters, ref int paramIndex)
    {
        var tokenParam = $"tokNot{paramIndex++}";
        parameters.Add(tokenParam, $"%{tokenNot}%");

        var parts = new List<string>
        {
            NotLike("Topic"),
            NotLike("Tags")
        };

        if (searchDescription)
            parts.Add(NotLike("Description"));

        if (searchInNoteTasks)
            parts.Add($"NOT {NoteTasksCondition(tokenParam, collate)}");

        if (searchInResources)
            parts.Add($"NOT {ResourcesCondition(tokenParam, collate, resourcesExcluded, parameters)}");

        return "(" + string.Join(" AND ", parts) + ")";

        string NotLike(string column) => $"({column} IS NULL OR {column}{collate} NOT LIKE @{tokenParam})";
    }

    // A task of the note whose tags or description match.
    private static string NoteTasksCondition(string tokenParam, string collate) =>
        $@"EXISTS (SELECT 1 FROM NoteTasks WHERE [NoteTasks].NoteId = [Notes].NoteId
                            AND ([NoteTasks].Tags{collate} LIKE @{tokenParam} OR [NoteTasks].Description{collate} LIKE @{tokenParam}))";

    // KNote Atlas, stage 4 (D18): a resource of the note whose description or text read (also the transcriptions) matches; never
    // the resources of the notes of the excluded types (the system ones: the attachments of the conversations). The list goes in one
    // parameter for all the words: numbered (resExcluded1, resExcluded3…), Dapper expanded resExcluded1 to resExcluded11, resExcluded12…, which
    // collided with the parameter resExcluded11 from six words on (a SQL error).
    private static string ResourcesCondition(string tokenParam, string collate, List<Guid> resourcesExcluded, DynamicParameters parameters)
    {
        var excluded = "";
        if (resourcesExcluded?.Count > 0)
        {
            const string excludedParam = "resExcluded";
            parameters.Add(excludedParam, resourcesExcluded);
            excluded = $" AND ([Notes].NoteTypeId IS NULL OR [Notes].NoteTypeId NOT IN @{excludedParam})";
        }
        return $@"(EXISTS (SELECT 1 FROM Resources WHERE [Resources].NoteId = [Notes].NoteId
                            AND ([Resources].[Description]{collate} LIKE @{tokenParam} OR [Resources].ExtractedText{collate} LIKE @{tokenParam})){excluded})";
    }

    // Root folder id plus every descendant in its subtree, computed in-memory (same "load all
    // folders, walk ParentId in C#" approach already used by IKntFolderRepository.GetTreeAsync -
    // the folder table is never large enough to justify a recursive CTE per SQL engine).
    private List<Guid> GetDescendantFolderIds(DbConnection db, Guid rootFolderId)
    {
        var allFolders = db.Query<FolderDto>("SELECT FolderId, ParentId FROM Folders").ToList();

        var childrenByParent = allFolders
            .Where(f => f.ParentId != null)
            .GroupBy(f => f.ParentId.Value)
            .ToDictionary(g => g.Key, g => g.Select(f => f.FolderId).ToList());

        var result = new List<Guid> { rootFolderId };
        var pending = new Queue<Guid>();
        pending.Enqueue(rootFolderId);

        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            if (!childrenByParent.TryGetValue(current, out var children))
                continue;

            foreach (var childId in children)
            {
                result.Add(childId);
                pending.Enqueue(childId);
            }
        }

        return result;
    }

    public async Task<List<NoteKAttributeDto>> CompleteNoteAttributesAsync(List<NoteKAttributeDto> attributesNotes, Guid noteId, Guid? noteTypeId = null)
    {
        var db = GetOpenConnection();
        return await CompleteNoteAttributes(db, attributesNotes, noteId, noteTypeId);
    }

    private async Task<List<NoteKAttributeDto>> CompleteNoteAttributes(DbConnection conn, List<NoteKAttributeDto> attributesNotes, Guid noteId, Guid? noteTypeId = null)
    {
        //var kattributes = new KntKAttributeRepository(ConnectionString, Provider, ThrowKntException);
        var kattributes = new KntKAttributeRepository(conn, _repositoryRef);
        var attributes = (await kattributes.GetAllIncludeNullTypeAsync(noteTypeId)).Entity;
            
        if (attributes == null)
            return null;

        foreach (KAttributeInfoDto a in attributes)
        {
            var atrTmp = attributesNotes
                .Where(na => na.KAttributeId == a.KAttributeId)
                .Select(at => at).SingleOrDefault();
            if (atrTmp == null)
            {
                attributesNotes.Add(new NoteKAttributeDto
                {
                    NoteKAttributeId = Guid.NewGuid(),
                    KAttributeId = a.KAttributeId,
                    NoteId = noteId,
                    Value = "",
                    Name = a.Name,
                    Description = a.Description,
                    KAttributeDataType = a.KAttributeDataType,
                    KAttributeNoteTypeId = a.NoteTypeId,
                    RequiredValue = a.RequiredValue,
                    Order = a.Order,
                    Script = a.Script,
                    Disabled = a.Disabled
                });
            }
            else
            {
                atrTmp.Name = a.Name;
                atrTmp.Description = a.Description;
                atrTmp.KAttributeDataType = a.KAttributeDataType;
                atrTmp.KAttributeNoteTypeId = a.NoteTypeId;
                atrTmp.RequiredValue = a.RequiredValue;
                atrTmp.Order = a.Order;
                atrTmp.Script = a.Script;
                atrTmp.Disabled = a.Disabled;
            }
        }
        return attributesNotes.OrderBy(_ => _.Order).ThenBy(_ => _.Name).ToList();
    }

    public async Task<Result<List<T>>> GetAllPrivateAsync<T>()
    {
        try
        {
            var result = new Result<List<T>>();

            var db = GetOpenConnection();

            var sql = GetSelectNotes();
            sql += @" ORDER BY [Priority], Topic ;";

            var entity = await db.QueryAsync<T>(sql.ToString(), new { });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    private async Task<Result<List<T>>> GetByFolderPrivateAsync<T>(Guid folderId)
    {
        try
        {
            var result = new Result<List<T>>();

            var db = GetOpenConnection();

            string sql = "";

            if (typeof(T).GetProperty("Description", BindingFlags.Public | BindingFlags.Instance) != null)
                sql = GetSelectNotes();
            else
                sql = GetMinimalSelectNotes();

            sql += @" WHERE FolderId = @folderId ORDER BY NoteNumber ;";
            var entity = await db.QueryAsync<T>(sql.ToString(), new { folderId });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    private async Task<Result<List<T>>> GetFilterPrivateAsync<T>(NotesFilterDto notesFilter)
    {
        try
        {
            var result = new Result<List<T>>();

            var db = GetOpenConnection();

            IEnumerable<T> entity;

            string sql = "";

            if (typeof(T).GetProperty("Description", BindingFlags.Public | BindingFlags.Instance) != null)
                sql = GetSelectNotes();
            else
                sql = GetMinimalSelectNotes();

            var parameters = new DynamicParameters();
            var sqlWhere = GetWhereFilterNotesInfoDto(notesFilter, db, parameters);

            result.TotalCount = GetCountNotes(db, sqlWhere, parameters);

            sql = sql + sqlWhere + GetOrderBy(notesFilter.OrderColumn, notesFilter.OrderAscending, @" ORDER BY [Priority], Topic ");

            var pagination = notesFilter.PageIdentifier;

            if (pagination != null)
            {
                // Pagination SqlServer != SQlite
                if (db.GetType().Name == "SqliteConnection")
                    sql += " LIMIT @NumRecords OFFSET @Offset ;";
                else
                    sql += " OFFSET @Offset ROWS FETCH NEXT @NumRecords ROWS ONLY;";

                parameters.Add("Offset", pagination.Offset);
                parameters.Add("NumRecords", pagination.PageSize);
            }

            entity = await db.QueryAsync<T>(sql.ToString(), parameters);

            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    private async Task<Result<List<T>>> GetSearchPrivateAsync<T>(NotesSearchDto notesSearch)
    {
        try
        {
            var result = new Result<List<T>>();
            var searchNumber = 0;
            var sql = "";
            var sqlWhere = "";
            var sqlOrder = "";
            IEnumerable<T> entity;

            var db = GetOpenConnection();
            var collate = GetAccentInsensitiveCollateSuffix(db);

            searchNumber = ExtractNoteNumberSearch(notesSearch.TextSearch);

            if (typeof(T).GetProperty("Description", BindingFlags.Public | BindingFlags.Instance) != null)
                sql = GetSelectNotes();
            else
                sql = GetMinimalSelectNotes();

            sqlWhere = "";
            sqlOrder = GetOrderBy(notesSearch.OrderColumn, notesSearch.OrderAscending, @" ORDER BY Topic ");
            var parameters = new DynamicParameters();
            var paramIndex = 0;

            if (searchNumber > 0)
            {
                sqlWhere = "NoteNumber = @searchNumber ";
                parameters.Add("searchNumber", searchNumber);
            }
            else
            {
                var listTokens = ExtractListTokensSearch(notesSearch.TextSearch);
                // The description only with its option (the token "***" that also turned it on is gone: KNote Atlas 4.6a).
                var flagSearchDescription = notesSearch.SearchInDescription;

                foreach (var token in listTokens)
                {
                    if (string.IsNullOrEmpty(token))
                        continue;

                    sqlWhere = AddAndToStringSQL(sqlWhere);
                    sqlWhere += token[0] != '!'
                        ? BuildSearchTokenCondition(token, collate, flagSearchDescription, notesSearch.SearchInNoteTasks,
                            notesSearch.SearchInResources, notesSearch.ResourcesExcludedNoteTypeIds, parameters, ref paramIndex) + " "
                        : BuildSearchTokenNotCondition(token.Substring(1, token.Length - 1), collate, flagSearchDescription, notesSearch.SearchInNoteTasks,
                            notesSearch.SearchInResources, notesSearch.ResourcesExcludedNoteTypeIds, parameters, ref paramIndex) + " ";
                }
            }

            if (notesSearch.ExcludeNoteTypeIds?.Count > 0)
            {
                sqlWhere = AddAndToStringSQL(sqlWhere);
                sqlWhere += "(Notes.NoteTypeId IS NULL OR Notes.NoteTypeId NOT IN @excludeNoteTypeIds) ";
                parameters.Add("excludeNoteTypeIds", notesSearch.ExcludeNoteTypeIds);
            }

            if (sqlWhere != "")
                sqlWhere = " WHERE " + sqlWhere;

            sql = sql + sqlWhere + sqlOrder;

            result.TotalCount = GetCountNotes(db, sqlWhere, parameters);

            if (db.GetType().Name == "SqliteConnection")
                sql += " LIMIT @NumRecords OFFSET @Offset ;";
            else
                sql += " OFFSET @Offset ROWS FETCH NEXT @NumRecords ROWS ONLY;";

            var pagination = notesSearch.PageIdentifier;
            parameters.Add("Offset", pagination.Offset);
            parameters.Add("NumRecords", pagination.PageSize);
            entity = await db.QueryAsync<T>(sql.ToString(), parameters);

            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    #endregion
}

