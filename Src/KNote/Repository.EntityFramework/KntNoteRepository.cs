using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Repository.EntityFramework.Entities;
using System.Transactions;
using System.Reflection;

namespace KNote.Repository.EntityFramework;

public class KntNoteRepository: KntRepositoryEFBase, IKntNoteRepository
{
    // SQL Server's built-in accent-insensitive collation. SQLite has no equivalent collation, so
    // there LIKE is instead made accent-insensitive by overriding SQLite's "like" function
    // (see KntSqliteAccentInterceptor); EF.Functions.Like is used there instead of Contains()
    // because EF's SQLite provider translates string.Contains to instr(...), not LIKE.
    private const string AccentInsensitiveCollation = "Latin1_General_100_CI_AI_SC";

    #region Constructor

    public KntNoteRepository(KntDbContext singletonContext, RepositoryRef repositoryRef)
        : base(singletonContext, repositoryRef)
    {
    }

    public KntNoteRepository(RepositoryRef repositoryRef)
        : base(repositoryRef)
    {
    }

    #endregion

    #region IKntNoteRepository implementation

    public async Task<Result<List<NoteInfoDto>>> GetAllAsync()
    {
        return await GetAllPrivateAsync<NoteInfoDto>();
    }

    public async Task<Result<List<NoteMinimalDto>>> GetAllMinimalAsync()
    {
        return await GetAllPrivateAsync<NoteMinimalDto>();
    }

    public async Task<Result<List<NoteInfoDto>>> HomeNotesAsync(Guid? folderId = null)
    {
        try
        {
            var result = new Result<List<NoteInfoDto>>();

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);
            var folders = new KntFolderRepository(ctx, _repositoryRef);

            var idFolderHome = folderId ?? (await folders.GetHomeAsync()).Entity?.FolderId;

            var resRep = await notes.DbSet
                .Include(n => n.Folder)
                .Where(n => n.FolderId == idFolderHome)
                .OrderBy(n => n.Priority).ThenBy(n => n.Topic)
                .Take(25).ToListAsync();

            result.Entity = resRep.Select(u => u.GetSimpleDto<NoteInfoDto>()).ToList();

            await CloseIsTempConnection(ctx);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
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

    public async Task<Result<NoteDto>> NewAsync(NoteInfoDto entity = null)
    {
        try
        {
            var result = new Result<NoteDto>();
            NoteDto newNote;

            newNote = new NoteDto();
            if (entity != null)
                newNote.SetSimpleDto(entity);
            newNote.SetIsNew(true);
            newNote.CreationDateTime = DateTime.Now;
            newNote.ModificationDateTime = DateTime.Now;
            newNote.KAttributesDto = new List<NoteKAttributeDto>();
            newNote.KAttributesDto = await CompleteNoteAttributesAsync(newNote.KAttributesDto, newNote.NoteId, entity?.NoteTypeId);

            result.Entity = newNote;
            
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

            // NoteNumber is generated from an ORDER BY NoteNumber DESC query, which is not atomic:
            // two concurrent inserts can compute the same number. The unique index on NoteNumber is the
            // real guard; on that specific failure we regenerate the number and retry, bounded to a few
            // attempts. The note, its attributes and its row of the history go in one transaction of the
            // context (an ambient TransactionScope does nothing in Sqlite: its connections don't enlist).
            var autoNumber = entity.NoteNumber == 0;
            const int maxAttempts = 10;
            Exception lastConflict = null;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                var ctx = GetOpenConnection();
                var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);
                var newEntity = new Note();
                var writingHistory = false;

                try
                {
                    await using var transaction = await ctx.Database.BeginTransactionAsync();
                    UpdateStandardValuesToNewEntity(notes, entity);
                    newEntity.SetSimpleDto(entity);

                    var resRep = await notes.AddAsync(newEntity);
                    if (!resRep.IsValid)
                    {
                        throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})");
                    }

                    foreach (NoteKAttributeDto atr in entity.KAttributesDto)
                    {
                        atr.NoteId = entity.NoteId;
                        var res = (await SaveAttrtibuteAsync(ctx, atr)).Entity;
                        // TODO: Importante, pendiente de capturar y volcar errores de res en resService
                        atr.KAttributeId = res.KAttributeId;
                        atr.NoteKAttributeId = res.NoteKAttributeId;
                    }

                    history?.TitleNewNote(entity.NoteNumber, entity.Topic);
                    writingHistory = true;
                    await KntHistoryWriter.WriteAsync(ctx, history);

                    await transaction.CommitAsync();

                    result.Entity = entity;
                    result.AddListErrorMessage(resRep.ListErrorMessage);

                    return result;
                }
                catch (Exception ex) when (autoNumber && !writingHistory && ex.IsUniqueConstraintViolation())
                {
                    // Lost the race for this NoteNumber (not a row of the history that can't be written). Detach the failed entity so it is not
                    // resubmitted alongside the next attempt when ctx is a long-lived singleton
                    // context. Caught even on the last attempt so the loop always falls through to
                    // the descriptive exception below instead of letting the raw provider exception
                    // escape uncaught. Retry with a freshly generated number.
                    ctx.Entry(newEntity).State = EntityState.Detached;
                    entity.NoteNumber = 0;
                    lastConflict = ex;
                }
                finally
                {
                    await CloseIsTempConnection(ctx);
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
            Result<Note> resRep = null;

            // The note, its attributes and its row of the history, in one transaction (see AddAsync).
            var ctx = GetOpenConnection();
            try
            {
                await using var transaction = await ctx.Database.BeginTransactionAsync();
                var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

                var entityU = await notes.DbSet.Where(n => n.NoteId == entity.NoteId)
                    .Include(n => n.KAttributes).ThenInclude(n => n.KAttribute)
                    .Include(n => n.Folder)
                    .Include(n => n.NoteType)
                    .SingleOrDefaultAsync();
                var entityForUpdate = entityU;

                if (entityForUpdate != null)
                {
                    if (!keepModificationDate)
                        entity.ModificationDateTime = DateTime.Now;
                    entityForUpdate.SetSimpleDto(entity);
                    // Delete deprecated atttibutes
                    entityForUpdate.KAttributes.RemoveAll(_ => _.KAttribute.NoteTypeId != entityForUpdate.NoteTypeId && _.KAttribute.NoteTypeId != null);

                    resRep = await notes.UpdateAsync(entityForUpdate);
                }
                else
                {
                    resRep.Entity = null;
                    resRep.AddErrorMessage("Can't find entity for update.");
                }
                            
                // TODO: Limiar lo siguiente está sucio ...

                result.Entity = resRep.Entity?.GetSimpleDto<NoteDto>();
                result.Entity.FolderDto = entity.FolderDto;

                foreach (NoteKAttributeDto atr in entity.KAttributesDto)
                {
                    var res = await SaveAttrtibuteAsync(ctx, atr);
                    // TODO: Importante, pendiente de capturar y volcar errores de res en resService
                    result.Entity.KAttributesDto.Add(res.Entity);
                }

                await KntHistoryWriter.WriteAsync(ctx, history);
                await transaction.CommitAsync();
            }
            finally
            {
                await CloseIsTempConnection(ctx);
            }
            result.AddListErrorMessage(resRep.ListErrorMessage);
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

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            // The note, its relations of KNote (alsoTraceNoteTypeIds) and its row of the history (with its last version: the trash), in one transaction.
            await using (var transaction = await ctx.Database.BeginTransactionAsync())
            {
                if (alsoTraceNoteTypeIds != null && alsoTraceNoteTypeIds.Count > 0)
                {
                    var typeIds = alsoTraceNoteTypeIds.Select(t => (Guid?)t).ToList();
                    await ctx.TraceNotes.Where(t => (t.FromId == id || t.ToId == id) && typeIds.Contains(t.TraceNoteTypeId)).ExecuteDeleteAsync();
                    KntTraceNoteRepository.DetachTraceNotes(ctx, t => (t.FromId == id || t.ToId == id) && typeIds.Contains(t.TraceNoteTypeId));
                }

                var resGenRep = await notes.DeleteAsync(id);
                if (!resGenRep.IsValid)
                    result.AddListErrorMessage(resGenRep.ListErrorMessage);
                else
                {
                    await KntHistoryWriter.WriteAsync(ctx, history);
                    await transaction.CommitAsync();
                }
            }

            await CloseIsTempConnection(ctx);
            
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
            var ctx = GetOpenConnection();
            var resourceId = await ctx.Resources.AsNoTracking().Where(r => r.NoteId == noteId && r.Name == name)
                .Select(r => (Guid?)r.ResourceId).FirstOrDefaultAsync();
            await CloseIsTempConnection(ctx);
            return new Result<Guid?> { Entity = resourceId };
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
            var ctx = GetOpenConnection();
            var resources = new List<ResourceDto>();
            foreach (var ids in (resourceIds ?? new()).Distinct().Chunk(500))
                resources.AddRange(await ctx.Resources.AsNoTracking().Where(r => ids.Contains(r.ResourceId))
                    .Select(r => new ResourceDto
                    {
                        ResourceId = r.ResourceId, Name = r.Name, Container = r.Container, Description = r.Description,
                        DescriptionByUser = r.DescriptionByUser, DescriptionModel = r.DescriptionModel, Order = r.Order, FileType = r.FileType,
                        ContentInDB = r.ContentInDB, NoteId = r.NoteId
                    })
                    .ToListAsync());
            await CloseIsTempConnection(ctx);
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

            var ctx = GetOpenConnection();                
            var resources = new GenericRepositoryEF<KntDbContext, Resource>(ctx);

            var resRep = await resources.GetAllAsync(r => r.NoteId == idNote);
            result.Entity = resRep.Entity?.Select(u => u.GetSimpleDto<ResourceDto>()).OrderBy( r => r.Order).ThenBy( r => r.Name).ToList();
            result.AddListErrorMessage(resRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async  Task<Result<ResourceDto>> GetResourceAsync(Guid idNoteResource)
    {            
        try
        {        
            var result = new Result<ResourceDto>();

            var ctx = GetOpenConnection();
            var resources = new GenericRepositoryEF<KntDbContext, Resource>(ctx);

            var resRep = await resources.GetAsync(r => r.ResourceId == idNoteResource);
            result.Entity = resRep.Entity.GetSimpleDto<ResourceDto>(); 
            result.AddListErrorMessage(resRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
            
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

            var ctx = GetOpenConnection();
            var resources = new GenericRepositoryEF<KntDbContext, Resource>(ctx);

            var newEntity = new Resource();
            newEntity.SetSimpleDto(entity);                                    
            if (!string.IsNullOrEmpty(entity.ContentBase64))
                newEntity.ContentArrayBytes = Convert.FromBase64String(entity.ContentBase64);
            else
                newEntity.ContentArrayBytes = null;

            var resGenRep = await NotedAsync(ctx, history, () => resources.AddAsync(newEntity));

            result.Entity = resGenRep.Entity?.GetSimpleDto<ResourceDto>();
            if (result.Entity != null)
                result.Entity.ContentBase64 = entity.ContentBase64;

            result.AddListErrorMessage(resGenRep.ListErrorMessage);
            
            await CloseIsTempConnection(ctx);
            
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
            var resGenRep = new Result<Resource>();

            var ctx = GetOpenConnection();
            var resources = new GenericRepositoryEF<KntDbContext, Resource>(ctx);

            var resGenRepGet = await resources.GetAsync(entity.ResourceId);
            Resource entityForUpdate;

            if (resGenRepGet.IsValid)
            {
                entityForUpdate = resGenRepGet.Entity;
                entityForUpdate.SetSimpleDto(entity);

                if (!string.IsNullOrEmpty(entity.ContentBase64))
                    entityForUpdate.ContentArrayBytes = Convert.FromBase64String(entity.ContentBase64);
                else
                    entityForUpdate.ContentArrayBytes = null;

                resGenRep = await NotedAsync(ctx, history, () => resources.UpdateAsync(entityForUpdate));
            }
            else
            {
                resGenRep.Entity = null;
                resGenRep.AddErrorMessage("Can't find entity for update.");
            }

            result.Entity = resGenRep.Entity?.GetSimpleDto<ResourceDto>();
            if (result.Entity != null)
                result.Entity.ContentBase64 = entity.ContentBase64;

            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
            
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

            var ctx = GetOpenConnection();
            var written = await ctx.Resources
                .Where(r => r.ResourceId == resourceId && !r.DescriptionByUser && r.Name == expectedName && r.Description == expectedDescription)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Description, description)
                    .SetProperty(r => r.DescriptionModel, model));
            result.Entity = written == 1;

            await CloseIsTempConnection(ctx);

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

            var ctx = GetOpenConnection();
            var locked = await ctx.Resources
                .Where(r => r.ResourceId == resourceId && !r.DescriptionByUser && r.DescriptionModel == null && r.Description == expectedDescription)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.DescriptionByUser, true));
            result.Entity = locked == 1;

            await CloseIsTempConnection(ctx);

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
            var ctx = GetOpenConnection();

            var notes = ctx.Notes.AsNoTracking();
            if (excludedNoteTypeIds?.Count > 0)
                notes = notes.Where(n => n.NoteTypeId == null || !excludedNoteTypeIds.Contains(n.NoteTypeId.Value));
            var resources = await ctx.Resources.AsNoTracking()
                .Where(r => !r.DescriptionByUser && r.DescriptionModel == null)
                .Join(notes, r => r.NoteId, n => n.NoteId, (r, n) => new { r, n.NoteNumber })
                .OrderBy(x => x.NoteNumber).ThenBy(x => x.r.Order).ThenBy(x => x.r.Name)
                .Select(x => new ResourceInfoDto
                {
                    ResourceId = x.r.ResourceId, Name = x.r.Name, Container = x.r.Container, Description = x.r.Description,
                    DescriptionByUser = x.r.DescriptionByUser, DescriptionModel = x.r.DescriptionModel, Order = x.r.Order,
                    FileType = x.r.FileType, NoteId = x.r.NoteId
                })
                .ToListAsync();
            var result = new Result<List<ResourceInfoDto>> { Entity = resources };

            await CloseIsTempConnection(ctx);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // The text of the documents is not in the EF model (KntSchemaUpdater, revision 10): EF would read it with every resource.
    private sealed class ResourceTextRow
    {
        public Guid ResourceId { get; set; }
        public Guid NoteId { get; set; }
        public string Name { get; set; }
        public string FileType { get; set; }
        public int ExtractedState { get; set; }
        public string ExtractedText { get; set; }

        public ResourceTextDto ToDto() => new()
        {
            ResourceId = ResourceId, NoteId = NoteId, Name = Name, FileType = FileType,
            State = (EnumExtractedState)ExtractedState, Text = ExtractedText
        };
    }

    public async Task<Result<ResourceTextDto>> GetResourceTextAsync(Guid resourceId)
    {
        try
        {
            var ctx = GetOpenConnection();
            var rows = await ctx.Database.SqlQuery<ResourceTextRow>(
                $"SELECT ResourceId, NoteId, Name, FileType, ExtractedState, ExtractedText FROM Resources WHERE ResourceId = {resourceId}").ToListAsync();
            await CloseIsTempConnection(ctx);
            return new Result<ResourceTextDto> { Entity = rows.FirstOrDefault()?.ToDto() };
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
            var ctx = GetOpenConnection();
            var rows = await ctx.Database.SqlQuery<ResourceTextRow>(
                $"SELECT ResourceId, NoteId, Name, FileType, ExtractedState, ExtractedText FROM Resources WHERE NoteId = {noteId}").ToListAsync();
            var order = await ctx.Resources.AsNoTracking().Where(r => r.NoteId == noteId)
                .Select(r => new { r.ResourceId, r.Order, r.Name }).ToListAsync();
            await CloseIsTempConnection(ctx);
            var position = order.OrderBy(r => r.Order).ThenBy(r => r.Name).Select((r, i) => (r.ResourceId, i)).ToDictionary(p => p.ResourceId, p => p.i);
            return new Result<List<ResourceTextDto>>
            {
                Entity = rows.OrderBy(r => position.GetValueOrDefault(r.ResourceId)).Select(r => r.ToDto()).ToList()
            };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // The state of every resource (an unmapped column, KntSchemaUpdater revision 10), joined in memory with the resources of the
    // notes that are not excluded.
    private sealed class ResourceStateRow
    {
        public Guid ResourceId { get; set; }
        public int ExtractedState { get; set; }
    }

    public async Task<Result<List<ResourceTextDto>>> GetResourceTextStatesAsync(List<Guid> excludedNoteTypeIds = null)
    {
        try
        {
            var ctx = GetOpenConnection();
            var notes = ctx.Notes.AsNoTracking();
            if (excludedNoteTypeIds?.Count > 0)
                notes = notes.Where(n => n.NoteTypeId == null || !excludedNoteTypeIds.Contains(n.NoteTypeId.Value));
            var resources = await ctx.Resources.AsNoTracking()
                .Join(notes, r => r.NoteId, n => n.NoteId, (r, n) => new { r.ResourceId, r.NoteId, r.Name, r.FileType, r.Order, n.NoteNumber })
                .OrderBy(x => x.NoteNumber).ThenBy(x => x.Order).ThenBy(x => x.Name)
                .ToListAsync();
            var states = (await ctx.Database.SqlQuery<ResourceStateRow>($"SELECT ResourceId, ExtractedState FROM Resources").ToListAsync())
                .ToDictionary(s => s.ResourceId, s => (EnumExtractedState)s.ExtractedState);
            await CloseIsTempConnection(ctx);
            return new Result<List<ResourceTextDto>>
            {
                Entity = resources.Select(r => new ResourceTextDto
                {
                    ResourceId = r.ResourceId, NoteId = r.NoteId, Name = r.Name, FileType = r.FileType,
                    State = states.GetValueOrDefault(r.ResourceId)
                }).ToList()
            };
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
            var ctx = GetOpenConnection();
            var written = await ctx.Database.ExecuteSqlAsync(
                $"UPDATE Resources SET ExtractedText = {text}, ExtractedState = {(int)state} WHERE ResourceId = {resourceId} AND Name = {expectedName}");
            await CloseIsTempConnection(ctx);
            return new Result<bool> { Entity = written == 1 };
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
            var ctx = GetOpenConnection();
            await ctx.Database.ExecuteSqlAsync($"UPDATE Resources SET ExtractedText = NULL, ExtractedState = 0 WHERE ResourceId = {resourceId}");
            await CloseIsTempConnection(ctx);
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

            var ctx = GetOpenConnection();
            var resources = new GenericRepositoryEF<KntDbContext, Resource>(ctx);

            var resGenRep = await NotedAsync(ctx, history, () => resources.DeleteAsync(id));
            if (!resGenRep.IsValid)
                result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
            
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

            var ctx = GetOpenConnection();                
            var noteTasks = new GenericRepositoryEF<KntDbContext, NoteTask>(ctx);

            var listTasks = await noteTasks.DbSet.Where(n => n.NoteId == idNote)
                .Include(t => t.User)
                .OrderBy( t => t.Priority)
                .ThenBy(t => t.CreationDateTime)
                .ToListAsync();
            result.Entity = new List<NoteTaskDto>();
            foreach (var e in listTasks)
            {
                var nt = e.GetSimpleDto<NoteTaskDto>();
                nt.UserFullName = e.User.FullName;
                result.Entity.Add(nt);
            }

            await CloseIsTempConnection(ctx);
        
            return result;            
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    #region Tasks panel

    public async Task<Result<TasksPanelCountsDto>> GetTasksPanelCountsAsync(TasksPanelQueryDto query)
    {
        try
        {
            var result = new Result<TasksPanelCountsDto>(new TasksPanelCountsDto());

            var ctx = GetOpenConnection();

            var inWindow = await TasksPanelQueryAsync(ctx, query, true);
            result.Entity.Resolved = await inWindow.Where(TaskPanelColumnCondition(query, EnumTaskPanelColumn.Resolved)).CountAsync();
            result.Entity.InProgress = await inWindow.Where(TaskPanelColumnCondition(query, EnumTaskPanelColumn.InProgress)).CountAsync();
            result.Entity.Pending = await inWindow.Where(TaskPanelColumnCondition(query, EnumTaskPanelColumn.Pending)).CountAsync();
            result.Entity.TotalWithoutWindow = await (await TasksPanelQueryAsync(ctx, query, false)).CountAsync();

            await CloseIsTempConnection(ctx);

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

            var ctx = GetOpenConnection();

            var tasks = (await TasksPanelQueryAsync(ctx, query, true)).Where(TaskPanelColumnCondition(query, column));
            tasks = column == EnumTaskPanelColumn.Resolved
                ? tasks.OrderByDescending(t => t.EndDate).ThenBy(t => t.NoteTaskId)
                : tasks.OrderBy(t => t.StartDate ?? t.CreationDateTime).ThenBy(t => t.CreationDateTime).ThenBy(t => t.NoteTaskId);

            result.Entity = await tasks.Skip(Math.Max(skip, 0)).Take(Math.Max(take, 1))
                .Select(t => new TaskPanelItemDto
                {
                    NoteTaskId = t.NoteTaskId,
                    NoteId = t.NoteId,
                    UserId = t.UserId,
                    CreationDateTime = t.CreationDateTime,
                    ModificationDateTime = t.ModificationDateTime,
                    Description = t.Description,
                    Tags = t.Tags,
                    Priority = t.Priority,
                    Resolved = t.Resolved,
                    EstimatedTime = t.EstimatedTime,
                    SpentTime = t.SpentTime,
                    DifficultyLevel = t.DifficultyLevel,
                    ExpectedStartDate = t.ExpectedStartDate,
                    ExpectedEndDate = t.ExpectedEndDate,
                    StartDate = t.StartDate,
                    EndDate = t.EndDate,
                    UserFullName = t.User.FullName,
                    NoteNumber = t.Note.NoteNumber,
                    NoteTopic = t.Note.Topic,
                    NoteTags = t.Note.Tags,
                    FolderId = t.Note.FolderId,
                    NoteTypeId = t.Note.NoteTypeId,
                    NoteTypeName = t.Note.NoteType.Name
                })
                .ToListAsync();

            await CloseIsTempConnection(ctx);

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

            var ctx = GetOpenConnection();

            var tasks = await TasksPanelQueryAsync(ctx, query, false);
            var windowStart = query.WindowStart.Date;
            var windowEndNext = query.WindowEnd.Date.AddDays(1);
            var lastStart = await tasks.Where(t => (t.StartDate ?? t.CreationDateTime) < windowStart)
                .MaxAsync(t => (DateTime?)(t.StartDate ?? t.CreationDateTime));
            var lastEnd = await tasks.Where(t => t.EndDate < windowStart).MaxAsync(t => t.EndDate);
            result.Entity.LastBefore = lastEnd == null || lastStart > lastEnd ? lastStart : lastEnd;
            result.Entity.FirstAfter = await tasks.Where(t => (t.StartDate ?? t.CreationDateTime) >= windowEndNext)
                .MinAsync(t => (DateTime?)(t.StartDate ?? t.CreationDateTime));

            await CloseIsTempConnection(ctx);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // The tasks of the panel's filters (and with window, only those that overlap it: TaskPanelRules.Overlaps), as the
    // Dapper repository's GetTasksPanelFromWhere. Days are compared with the first moment of the next day.
    private async Task<IQueryable<NoteTask>> TasksPanelQueryAsync(KntDbContext ctx, TasksPanelQueryDto query, bool window)
    {
        var isSqlServer = _repositoryRef.Provider == "Microsoft.Data.SqlClient";
        var tasks = ctx.NoteTasks.AsNoTracking();

        if (query.ExcludeNoteTypeIds?.Count > 0)
        {
            var excluded = query.ExcludeNoteTypeIds;
            tasks = tasks.Where(t => t.Note.NoteTypeId == null || !excluded.Contains(t.Note.NoteTypeId.Value));
        }
        if (query.NoteTypeId != null)
            tasks = tasks.Where(t => t.Note.NoteTypeId == query.NoteTypeId);
        if (query.UserId != null)
            tasks = tasks.Where(t => t.UserId == query.UserId);
        if (query.FolderId != null)
        {
            if (query.IncludeChildFolders)
            {
                var folderIds = await GetDescendantFolderIdsAsync(ctx, query.FolderId.Value);
                tasks = tasks.Where(t => folderIds.Contains(t.Note.FolderId));
            }
            else
                tasks = tasks.Where(t => t.Note.FolderId == query.FolderId);
        }

        Expression<Func<NoteTask, bool>> anyTag = null;
        foreach (var tag in query.Tags?.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()) ?? Enumerable.Empty<string>())
        {
            Expression<Func<NoteTask, bool>> hasTag = isSqlServer
                ? t => EF.Functions.Collate(t.Note.Tags, AccentInsensitiveCollation).Contains(tag)
                : t => EF.Functions.Like(t.Note.Tags, $"%{tag}%");
            anyTag = anyTag == null ? hasTag : OrElse(anyTag, hasTag);
        }
        if (anyTag != null)
            tasks = tasks.Where(anyTag);

        if (!string.IsNullOrWhiteSpace(query.Text))
        {
            var text = query.Text.Trim();
            if (int.TryParse(text.TrimStart('#'), out var noteNumber) && noteNumber > 0)
                tasks = tasks.Where(t => t.Note.NoteNumber == noteNumber);
            else if (isSqlServer)
                tasks = tasks.Where(t => EF.Functions.Collate(t.Tags, AccentInsensitiveCollation).Contains(text)
                    || EF.Functions.Collate(t.Description, AccentInsensitiveCollation).Contains(text)
                    || EF.Functions.Collate(t.Note.Topic, AccentInsensitiveCollation).Contains(text));
            else
                tasks = tasks.Where(t => EF.Functions.Like(t.Tags, $"%{text}%")
                    || EF.Functions.Like(t.Description, $"%{text}%")
                    || EF.Functions.Like(t.Note.Topic, $"%{text}%"));
        }

        if (window)
        {
            var windowStart = query.WindowStart.Date;
            var windowEndNext = query.WindowEnd.Date.AddDays(1);
            // An open task goes on until today: it reaches the window if today does.
            var openReaches = query.Today.Date >= windowStart;
            tasks = tasks.Where(t => (t.StartDate ?? t.CreationDateTime) < windowEndNext
                && ((t.StartDate ?? t.CreationDateTime) >= windowStart || t.EndDate >= windowStart || (openReaches && t.EndDate == null)));
        }

        return tasks;
    }

    // TaskPanelRules.Classify on the cut-off date.
    private static Expression<Func<NoteTask, bool>> TaskPanelColumnCondition(TasksPanelQueryDto query, EnumTaskPanelColumn column)
    {
        var cutOffNext = query.CutOff.Date.AddDays(1);
        return column switch
        {
            EnumTaskPanelColumn.Pending => t => (t.StartDate ?? t.CreationDateTime) >= cutOffNext,
            EnumTaskPanelColumn.Resolved => t => (t.StartDate ?? t.CreationDateTime) < cutOffNext && t.EndDate < cutOffNext,
            _ => t => (t.StartDate ?? t.CreationDateTime) < cutOffNext && (t.EndDate == null || t.EndDate >= cutOffNext)
        };
    }

    // left || right, on the parameter of left.
    private static Expression<Func<T, bool>> OrElse<T>(Expression<Func<T, bool>> left, Expression<Func<T, bool>> right)
    {
        var right2 = new ReplaceParameterVisitor(right.Parameters[0], left.Parameters[0]).Visit(right.Body);
        return Expression.Lambda<Func<T, bool>>(Expression.OrElse(left.Body, right2), left.Parameters[0]);
    }

    private sealed class ReplaceParameterVisitor(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }

    #endregion

    public async Task<Result<NoteTaskDto>> GetNoteTaskAsync(Guid idNoteTask)
    {
        var result = new Result<NoteTaskDto>();

        try
        {
            var ctx = GetOpenConnection();
            var noteTasks = new GenericRepositoryEF<KntDbContext, NoteTask>(ctx);

            var entiy = await noteTasks.DbSet.Where(n => n.NoteTaskId == idNoteTask)
                .Include(t => t.User)
                .SingleOrDefaultAsync();

            result.Entity = entiy.GetSimpleDto<NoteTaskDto>();

            if (entiy != null)
                result.Entity.UserFullName = entiy.User?.FullName;
            else                
                result.AddErrorMessage("Task not found.");
            
            await CloseIsTempConnection(ctx);
            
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

            var ctx = GetOpenConnection();
            var noteTasks = new GenericRepositoryEF<KntDbContext, NoteTask>(ctx);

            var newEntity = new NoteTask();
            newEntity.SetSimpleDto(entity);                
            newEntity.CreationDateTime = DateTime.Now;
            newEntity.ModificationDateTime = DateTime.Now;

            var resGenRep = await NotedAsync(ctx, history, () => noteTasks.AddAsync(newEntity));

            result.Entity = resGenRep.Entity?.GetSimpleDto<NoteTaskDto>();
            if (result.Entity != null)
                result.Entity.UserFullName = entity.UserFullName;

            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
    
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
            var resGenRep = new Result<NoteTask>();

            var ctx = GetOpenConnection();
            var noteTasks = new GenericRepositoryEF<KntDbContext, NoteTask>(ctx);

            var resGenRepGet = await noteTasks.GetAsync(entity.NoteTaskId);
            NoteTask entityForUpdate;
            if (resGenRepGet.IsValid)
            {
                entityForUpdate = resGenRepGet.Entity;
                entityForUpdate.SetSimpleDto(entity);
                entityForUpdate.ModificationDateTime = DateTime.Now;
                resGenRep = await NotedAsync(ctx, history, () => noteTasks.UpdateAsync(entityForUpdate));
            }
            else
            {
                resGenRep.Entity = null;
                resGenRep.AddErrorMessage("Can't find entity for update.");
            }

            result.Entity = resGenRep.Entity?.GetSimpleDto<NoteTaskDto>();
            if (result.Entity != null)
                result.Entity.UserFullName = entity.UserFullName;
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        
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

            var ctx = GetOpenConnection();
            var noteTasks = new GenericRepositoryEF<KntDbContext, NoteTask>(ctx);

            var resGenRep = await NotedAsync(ctx, history, () => noteTasks.DeleteAsync(id));
            if (!resGenRep.IsValid)
                result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
            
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

            var ctx = GetOpenConnection();                
            var kmessages = new GenericRepositoryEF<KntDbContext, KMessage>(ctx);

            var listMessages = await kmessages.DbSet.Where(m => m.NoteId == noteId)
                .Include(m => m.User)
                .OrderBy(m => m.AlarmDateTime)
                .ToListAsync();
            result.Entity = new List<KMessageDto>();
            foreach (var m in listMessages)
            {
                var msg = m.GetSimpleDto<KMessageDto>();
                msg.UserFullName = m.User?.FullName;
                result.Entity.Add(msg);
            }

            await CloseIsTempConnection(ctx);
        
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

            var ctx = GetOpenConnection();
            var kmessages = new GenericRepositoryEF<KntDbContext, KMessage>(ctx);

            // With its user's name, as GetMessagesAsync (and the Dapper repository).
            var message = await kmessages.DbSet.Include(m => m.User).FirstOrDefaultAsync(m => m.KMessageId == messageId);
            if (message == null)
                result.AddErrorMessage("Entity not found.");
            else
            {
                result.Entity = message.GetSimpleDto<KMessageDto>();
                result.Entity.UserFullName = message.User?.FullName;
            }

            await CloseIsTempConnection(ctx);
        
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

            var ctx = GetOpenConnection();
            var kmessages = new GenericRepositoryEF<KntDbContext, KMessage>(ctx);

            var newEntity = new KMessage();
            newEntity.SetSimpleDto(entity);

            var resGenRep = await NotedAsync(ctx, history, () => kmessages.AddAsync(newEntity));

            result.Entity = resGenRep.Entity?.GetSimpleDto<KMessageDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<KMessageDto>> UpdateMessageAsync(KMessageDto entity, KLogWriteDto history = null)
    {
        try
        {
            var result = new Result<KMessageDto>();
            var resGenRep = new Result<KMessage>();

            var ctx = GetOpenConnection();
            var kmessages = new GenericRepositoryEF<KntDbContext, KMessage>(ctx);

            var resGenRepGet = await kmessages.GetAsync(entity.KMessageId);
            KMessage entityForUpdate;

            if (resGenRepGet.IsValid)
            {
                entityForUpdate = resGenRepGet.Entity;
                entityForUpdate.SetSimpleDto(entity);
                resGenRep = await NotedAsync(ctx, history, () => kmessages.UpdateAsync(entityForUpdate));
            }
            else
            {
                resGenRep.Entity = null;
                resGenRep.AddErrorMessage("Can't find entity for update.");
            }

            result.Entity = resGenRep.Entity?.GetSimpleDto<KMessageDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
            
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

            var ctx = GetOpenConnection();
            var kmessages = new GenericRepositoryEF<KntDbContext, KMessage>(ctx);

            var resGenRep = await NotedAsync(ctx, history, () => kmessages.DeleteAsync(messageId));
            if (!resGenRep.IsValid)
                result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
            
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

            var ctx = GetOpenConnection();
            var windows = new GenericRepositoryEF<KntDbContext, Window>(ctx);

            var resGenRep = await windows.GetAsync(_ => _.NoteId == noteId && _.UserId == userId);

            result.Entity = resGenRep.Entity?.GetSimpleDto<WindowDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
    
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

            var ctx = GetOpenConnection();
            var windows = new GenericRepositoryEF<KntDbContext, Window>(ctx);

            var newEntity = new Window();
            newEntity.SetSimpleDto(entity);

            var resGenRep = await windows.AddAsync(newEntity);

            result.Entity = resGenRep.Entity?.GetSimpleDto<WindowDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
    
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
            var resGenRep = new Result<Window>();

            var ctx = GetOpenConnection();
            var window = new GenericRepositoryEF<KntDbContext, Window>(ctx);

            var resGenRepGet = await window.GetAsync(entity.WindowId);
            Window entityForUpdate;

            if (resGenRepGet.IsValid)
            {
                entityForUpdate = resGenRepGet.Entity;
                entityForUpdate.SetSimpleDto(entity);
                resGenRep = await window.UpdateAsync(entityForUpdate);
            }
            else
            {
                resGenRep.Entity = null;
                resGenRep.AddErrorMessage("Can't find entity for update.");
            }

            result.Entity = resGenRep.Entity?.GetSimpleDto<WindowDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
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
            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);
            var rows = await notes.DbSet.AsNoTracking()
                .Select(n => new NoteClassificationDto { NoteId = n.NoteId, NoteNumber = n.NoteNumber, FolderId = n.FolderId, NoteTypeId = n.NoteTypeId, Tags = n.Tags })
                .ToListAsync();
            await CloseIsTempConnection(ctx);
            return new Result<List<NoteClassificationDto>>(rows);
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
            var ctx = GetOpenConnection();
            // 500 ids per query, as Dapper's.
            foreach (var ids in (noteIds ?? Array.Empty<Guid>()).Distinct().Chunk(500).Select(c => c.ToList()))
                texts.AddRange(await ctx.Notes.AsNoTracking().Where(n => ids.Contains(n.NoteId))
                    .Select(n => new NoteTextDto { NoteId = n.NoteId, Topic = n.Topic, Description = n.Description, ContentType = n.ContentType })
                    .ToListAsync());
            await CloseIsTempConnection(ctx);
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
            var ctx = GetOpenConnection();
            var ids = await ctx.Notes.AsNoTracking()
                .Where(n => n.ModificationDateTime < before && (n.Description == null || n.Description.Length < maxStoredCharacters)
                    && !ctx.Resources.Any(r => r.NoteId == n.NoteId)
                    && !ctx.NoteTasks.Any(t => t.NoteId == n.NoteId)
                    && !ctx.KMessages.Any(m => m.NoteId == n.NoteId && m.AlarmActivated == true))
                .Select(n => n.NoteId).ToListAsync();
            await CloseIsTempConnection(ctx);
            return new Result<List<Guid>>(ids);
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
            var ctx = GetOpenConnection();
            // The conditions on the tasks without COALESCE, as Dapper's, for the indexes of NoteTasks.StartDate/EndDate.
            var rows = await SelectionSources(ctx, ctx.Notes.AsNoTracking()
                .Where(n => (n.ModificationDateTime >= from && n.ModificationDateTime < to)
                    || ctx.NoteTasks.Any(t => t.NoteId == n.NoteId
                        && ((t.StartDate >= from && t.StartDate < to)
                            || (t.StartDate == null && t.CreationDateTime >= from && t.CreationDateTime < to)
                            || (t.EndDate >= from && t.EndDate < to)))), from, to)
                .ToListAsync();
            // 3a.3 (A10): the notes the history adds, 500 ids per query.
            var found = rows.Select(r => r.NoteId).ToHashSet();
            foreach (var chunk in (alsoNoteIds ?? Array.Empty<Guid>()).Where(id => !found.Contains(id)).Distinct().Chunk(500))
            {
                var ids = chunk.ToList();
                rows.AddRange(await SelectionSources(ctx, ctx.Notes.AsNoTracking().Where(n => ids.Contains(n.NoteId)), from, to).ToListAsync());
            }
            await CloseIsTempConnection(ctx);
            return new Result<List<NoteSelectionSourceDto>>(rows);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // A note of the period with its texts and how many tasks (and with activity in [from, to)), resources and relations it has.
    private static IQueryable<NoteSelectionSourceDto> SelectionSources(KntDbContext ctx, IQueryable<Note> notes, DateTime from, DateTime to) =>
        notes.Select(n => new NoteSelectionSourceDto
        {
            NoteId = n.NoteId, NoteNumber = n.NoteNumber, Topic = n.Topic, Description = n.Description, ContentType = n.ContentType,
            Tags = n.Tags, FolderId = n.FolderId, NoteTypeId = n.NoteTypeId,
            CreationDateTime = n.CreationDateTime, ModificationDateTime = n.ModificationDateTime,
            Tasks = ctx.NoteTasks.Count(t => t.NoteId == n.NoteId),
            TasksWithActivity = ctx.NoteTasks.Count(t => t.NoteId == n.NoteId
                && ((t.StartDate >= from && t.StartDate < to)
                    || (t.StartDate == null && t.CreationDateTime >= from && t.CreationDateTime < to)
                    || (t.EndDate >= from && t.EndDate < to))),
            Resources = ctx.Resources.Count(r => r.NoteId == n.NoteId),
            Relations = ctx.TraceNotes.Count(tr => tr.FromId == n.NoteId || tr.ToId == n.NoteId)
        });

    public async Task<Result<List<NoteAttributeValueDto>>> GetAttributeValuesAsync(IReadOnlyCollection<Guid> kattributeIds)
    {
        try
        {
            if (kattributeIds == null || kattributeIds.Count == 0)
                return new Result<List<NoteAttributeValueDto>>(new List<NoteAttributeValueDto>());
            var ids = kattributeIds.ToList();
            var ctx = GetOpenConnection();
            var rows = await ctx.NoteKAttributes.AsNoTracking()
                .Where(a => ids.Contains(a.KAttributeId) && a.Value != null && a.Value != "")
                .Select(a => new NoteAttributeValueDto { NoteId = a.NoteId, KAttributeId = a.KAttributeId, Value = a.Value })
                .ToListAsync();
            await CloseIsTempConnection(ctx);
            return new Result<List<NoteAttributeValueDto>>(rows);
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

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            var count = await notes.DbSet.CountAsync(_ => _.FolderId == folderId);
            result.Entity = count;

            await CloseIsTempConnection(ctx);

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

            var ctx = GetOpenConnection();
            var messages = new GenericRepositoryEF<KntDbContext, KMessage>(ctx);

            var count = await messages.DbSet.CountAsync(_ => _.UserId == userId);
            result.Entity = count;

            await CloseIsTempConnection(ctx);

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

            var ctx = GetOpenConnection();
            var windows = new GenericRepositoryEF<KntDbContext, Window>(ctx);

            var count = await windows.DbSet.CountAsync(_ => _.UserId == userId);
            result.Entity = count;

            await CloseIsTempConnection(ctx);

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

            var ctx = GetOpenConnection();
            var tasks = new GenericRepositoryEF<KntDbContext, NoteTask>(ctx);

            var count = await tasks.DbSet.CountAsync(_ => _.UserId == userId);
            result.Entity = count;

            await CloseIsTempConnection(ctx);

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

            var ctx = GetOpenConnection();
            foreach (var chunk in noteIds.Distinct().Chunk(500))
            {
                var ids = chunk.ToList();
                existing.AddRange(await ctx.Notes.AsNoTracking().Where(n => ids.Contains(n.NoteId)).Select(n => n.NoteId).ToListAsync());
            }
            await CloseIsTempConnection(ctx);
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

            var ctx = GetOpenConnection();
            foreach (var chunk in noteIds.Distinct().Chunk(500))
            {
                var ids = chunk.ToList();
                titles.AddRange(await ctx.Notes.AsNoTracking().Where(n => ids.Contains(n.NoteId))
                    .Select(n => new NoteTitleDto { NoteId = n.NoteId, NoteNumber = n.NoteNumber, Topic = n.Topic, NoteTypeId = n.NoteTypeId })
                    .ToListAsync());
            }
            await CloseIsTempConnection(ctx);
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

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Window>(ctx);

            var resRep = await notes.GetAllAsync(w => w.UserId == userId && w.Visible == true);
            result.Entity = resRep.Entity?.Select(w => w.NoteId).ToList();
            result.AddListErrorMessage(resRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        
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

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, KMessage>(ctx);

            Result<List<KMessage>> resRep;
            
            if(notificationType == null)
                resRep = await notes.GetAllAsync(m => m.UserId == userId && m.AlarmActivated == true && m.AlarmDateTime <= DateTime.Now && m.NoteId != null);
            else
                resRep = await notes.GetAllAsync(m => m.UserId == userId && m.AlarmActivated == true 
                    && m.AlarmDateTime <= DateTime.Now && m.NoteId != null && m.NotificationType == (EnumNotificationType)notificationType);

            // Entity is null when the query failed; its error is returned in result's error messages below.
            foreach (var m in resRep.Entity ?? new List<KMessage>())
            {
                m.ApplyAlarmControl();
                await UpdateMessageAsync(m.GetSimpleDto<KMessageDto>());
            }

            result.Entity = resRep.Entity?.Select(w => (Guid)w.NoteId).ToList();
            result.AddListErrorMessage(resRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        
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

            var ctx = GetOpenConnection();

            var query = ctx.KMessages.AsNoTracking().Include(m => m.User)
                .Where(m => m.AlarmActivated == true && m.AlarmDateTime <= now && m.NoteId != null && m.NotificationType == notificationType);
            if (userId != null)
                query = query.Where(m => m.UserId == userId);

            foreach (var m in await query.ToListAsync())
            {
                var due = m.GetSimpleDto<KMessageDto>();
                due.UserFullName = m.User?.FullName;
                var next = m.GetSimpleDto<KMessageDto>();
                next.ApplyAlarmControl();

                // Only if nobody consumed it meanwhile (it would no longer be activated and due).
                var id = m.KMessageId;
                var consumed = await ctx.KMessages
                    .Where(x => x.KMessageId == id && x.AlarmActivated == true && x.AlarmDateTime <= now)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.AlarmDateTime, next.AlarmDateTime)
                        .SetProperty(x => x.AlarmActivated, next.AlarmActivated));
                if (consumed == 1)
                    result.Entity.Add(due);
            }

            await CloseIsTempConnection(ctx);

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
            var result = new Result<List<AlarmCalendarItemDto>>(new List<AlarmCalendarItemDto>());

            var ctx = GetOpenConnection();

            var query = ctx.KMessages.AsNoTracking().Include(m => m.User).Include(m => m.Note)
                .Where(m => m.NoteId != null && m.AlarmDateTime != null
                    && ((m.AlarmDateTime >= filter.Start && m.AlarmDateTime < filter.End)
                        || (m.AlarmActivated == true && m.AlarmType != EnumAlarmType.Standard)));
            if (!filter.IncludeDeactivated)
                query = query.Where(m => m.AlarmActivated == true);
            if (filter.UserId != null)
                query = query.Where(m => m.UserId == filter.UserId);
            if (filter.AlarmTypes?.Count > 0)
                query = query.Where(m => filter.AlarmTypes.Contains(m.AlarmType));
            if (filter.NotificationTypes?.Count > 0)
                query = query.Where(m => filter.NotificationTypes.Contains(m.NotificationType));

            foreach (var m in await query.OrderBy(m => m.AlarmDateTime).ToListAsync())
            {
                var alarm = m.GetSimpleDto<AlarmCalendarItemDto>();
                alarm.UserFullName = m.User?.FullName;
                alarm.NoteNumber = m.Note.NoteNumber;
                alarm.NoteTopic = m.Note.Topic;
                alarm.NoteCreationDateTime = m.Note.CreationDateTime;
                result.Entity.Add(alarm);
            }

            await CloseIsTempConnection(ctx);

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
            Result<Note> resRep = null;

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            // The note and its row of the history, in one transaction.
            await using (var transaction = await ctx.Database.BeginTransactionAsync())
            {
                var entityForUpdate = await notes.DbSet.Where(n => n.NoteId == noteId).SingleOrDefaultAsync();

                if (entityForUpdate != null)
                {
                    // Moving a note modifies it (KNote Atlas, stage 2, D6).
                    entityForUpdate.FolderId = folderId;
                    entityForUpdate.ModificationDateTime = DateTime.Now;
                    resRep = await notes.UpdateAsync(entityForUpdate);
                    result.Entity = resRep.IsValid;
                    if (resRep.IsValid)
                    {
                        await KntHistoryWriter.WriteAsync(ctx, history);
                        await transaction.CommitAsync();
                    }
                }
                else
                {
                    result.Entity = false;
                    result.AddErrorMessage("Can't find entity for update.");
                }
            }

            await CloseIsTempConnection(ctx);

            if (resRep != null)
                result.AddListErrorMessage(resRep.ListErrorMessage);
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

            if (string.IsNullOrEmpty(oldTag) && string.IsNullOrEmpty(newTag))
            {
                result.AddErrorMessage("Invalid tags parameters.");
                return result;
            }

            Result<Note> resRep = null;
        
            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            // The note and its row of the history, in one transaction.
            await using (var transaction = await ctx.Database.BeginTransactionAsync())
            {
                var entityForUpdate = await notes.DbSet.Where(n => n.NoteId == noteId).SingleOrDefaultAsync();

                if (entityForUpdate != null)
                {
                    entityForUpdate.Tags = NoteChangeRules.ChangeTag(entityForUpdate.Tags, oldTag, newTag);
                    // Changing its tags modifies the note (KNote Atlas, stage 2, D6).
                    entityForUpdate.ModificationDateTime = DateTime.Now;
                    resRep = await notes.UpdateAsync(entityForUpdate);
                    result.Entity = resRep.IsValid;
                    if (resRep.IsValid)
                    {
                        await KntHistoryWriter.WriteAsync(ctx, history);
                        await transaction.CommitAsync();
                    }
                }
                else
                {
                    result.Entity = false;
                    result.AddErrorMessage("Can't find entity for update.");
                }
            }

            await CloseIsTempConnection(ctx);

            if (resRep != null)
                result.AddListErrorMessage(resRep.ListErrorMessage);
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<List<NoteKAttributeDto>> CompleteNoteAttributesAsync(List<NoteKAttributeDto> attributesNotes, Guid noteId, Guid? noteTypeId = null)
    {
        var ctx = GetOpenConnection();
        var kattributes = new KntKAttributeRepository(ctx, _repositoryRef);

        var attributes = (await kattributes.GetAllIncludeNullTypeAsync(noteTypeId)).Entity;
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

        await CloseIsTempConnection(ctx);

        return attributesNotes.OrderBy(_ => _.Order).ThenBy(_ => _.Name).ToList();
    }

    #endregion 

    #region Utils methods 

    private async Task<Result<NoteDto>> GetAsync(Guid? noteId, int? noteNumber)
    {
        try
        {
            var result = new Result<NoteDto>();

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            Note entity;
            if (noteId != null)
            {
                entity = await notes.DbSet.Where(n => n.NoteId == noteId)
                    .Include(n => n.KAttributes).ThenInclude(n => n.KAttribute)
                    .Include(n => n.Folder)
                    .Include(n => n.NoteType)
                    .SingleOrDefaultAsync();
            }
            else
            {
                entity = await notes.DbSet.Where(n => n.NoteNumber == noteNumber)
                    .Include(n => n.KAttributes).ThenInclude(n => n.KAttribute)
                    .Include(n => n.Folder)
                    .Include(n => n.NoteType)
                    .SingleOrDefaultAsync();
            }

            // Map to dto
            if (entity != null)
            {
                result.Entity = entity?.GetSimpleDto<NoteDto>();
                result.Entity.FolderDto = entity?.Folder.GetSimpleDto<FolderDto>();
                result.Entity.NoteTypeDto = entity?.NoteType?.GetSimpleDto<NoteTypeDto>();
                result.Entity.KAttributesDto = entity?.KAttributes
                    .Select(_ => _.GetSimpleDto<NoteKAttributeDto>())
                    .Where(_ => _.KAttributeNoteTypeId == null || _.KAttributeNoteTypeId == result.Entity.NoteTypeId)
                    .ToList();

                // Complete Attributes list
                result.Entity.KAttributesDto = await CompleteNoteAttributesAsync(result.Entity.KAttributesDto, entity.NoteId, entity.NoteTypeId);
            }
            else
            {
                result.AddErrorMessage("Entity not found.");
            }

            await CloseIsTempConnection(ctx);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    private int GetNextNoteNumber(GenericRepositoryEF<KntDbContext, Note> notes)
    {
        // TODO: Look here for a more efficient implementation
        var lastNote = notes
            .DbSet.OrderByDescending(n => n.NoteNumber).FirstOrDefault();
        return lastNote != null ? lastNote.NoteNumber + 1 : 1;
    }

    private void UpdateStandardValuesToNewEntity(GenericRepositoryEF<KntDbContext, Note> notes, NoteDto newEntity)
    {            
        if (newEntity.NoteNumber == 0)
            newEntity.NoteNumber = GetNextNoteNumber(notes);
        if (newEntity.CreationDateTime == DateTime.MinValue)
            newEntity.CreationDateTime = DateTime.Now;

        if (newEntity.ModificationDateTime == DateTime.MinValue)
            newEntity.ModificationDateTime = DateTime.Now;
    }

    private async Task<Result<NoteKAttributeDto>> SaveAttrtibuteAsync(KntDbContext ctx, NoteKAttributeDto entity)
    {
        try
        {                
            Result<NoteKAttribute> resRep = null;
            var result = new Result<NoteKAttributeDto>();

            var noteKAttributes = new GenericRepositoryEF<KntDbContext, NoteKAttribute>(ctx);
            
            var findNoteAttribute = (noteKAttributes.Get(_ => _.NoteKAttributeId == entity.NoteKAttributeId)).Entity;

            if(findNoteAttribute == null)                
            {
                entity.NoteKAttributeId = Guid.NewGuid();
                var newEntity = new NoteKAttribute();
                newEntity.SetSimpleDto(entity);
                resRep = await noteKAttributes.AddAsync(newEntity);
            }
            else
            {
                var entityForUpdate = (await noteKAttributes.GetAsync(entity.NoteKAttributeId)).Entity;

                if (entityForUpdate != null)
                {
                    entityForUpdate.SetSimpleDto(entity);
                    resRep = await noteKAttributes.UpdateAsync(entityForUpdate);
                }
                else
                {
                    var newEntity = new NoteKAttribute();
                    newEntity.SetSimpleDto(entity);
                    resRep = await noteKAttributes.AddAsync(newEntity);
                }
            }                
            result.Entity = entity;
            Model.ModelExtensions.UtilCopyProperties(result.Entity, resRep.Entity);

            result.AddListErrorMessage(resRep.ListErrorMessage);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }                    
    }

    private async Task<Result<List<T>>> GetAllPrivateAsync<T>() where T : NoteMinimalDto, new()
    {
        try
        {
            var result = new Result<List<T>>();

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            var resRep = await notes.GetAllAsync();
            result.Entity = resRep.Entity?
                .Select(_ => _.GetSimpleDto<T>())
                .OrderBy(_ => _.Priority).ThenBy(_ => _.Topic)
                .ToList();
            result.AddListErrorMessage(resRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    private async Task<Result<List<T>>> GetByFolderPrivateAsync<T>(Guid folderId) where T : NoteMinimalDto, new()
    {
        try
        {
            var result = new Result<List<T>>();

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            var resRep = await notes.GetAllAsync(n => n.FolderId == folderId);
            result.Entity = resRep.Entity?.Select(n => n.GetSimpleDto<T>()).OrderBy(n => n.NoteNumber).ToList();
            result.AddListErrorMessage(resRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // The order asked for (one of NoteOrderCriteria.SortableColumns), with the note number breaking ties so that
    // the pages don't overlap; null if none (or an unknown column) is asked. Same as the Dapper repository.
    private static IQueryable<Note> OrderNotes(IQueryable<Note> query, string orderColumn, bool ascending)
    {
        IOrderedQueryable<Note> By<TKey>(Expression<Func<Note, TKey>> key) =>
            ascending ? query.OrderBy(key) : query.OrderByDescending(key);

        return orderColumn switch
        {
            "NoteNumber" => By(n => n.NoteNumber),
            "Topic" => By(n => n.Topic).ThenBy(n => n.NoteNumber),
            "Priority" => By(n => n.Priority).ThenBy(n => n.NoteNumber),
            "Tags" => By(n => n.Tags).ThenBy(n => n.NoteNumber),
            "InternalTags" => By(n => n.InternalTags).ThenBy(n => n.NoteNumber),
            "ModificationDateTime" => By(n => n.ModificationDateTime).ThenBy(n => n.NoteNumber),
            "CreationDateTime" => By(n => n.CreationDateTime).ThenBy(n => n.NoteNumber),
            _ => null
        };
    }

    private async Task<Result<List<T>>> GetFilterPrivateAsync<T>(NotesFilterDto notesFilter) where T : NoteMinimalDto, new()
    {
        try
        {
            var result = new Result<List<T>>();

            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            var query = notes.Queryable;
            var isSqlServer = _repositoryRef.Provider == "Microsoft.Data.SqlClient";

            // Filters
            if (notesFilter.FolderId != null)
            {
                if (notesFilter.IncludeChildFolders)
                {
                    var folderIds = await GetDescendantFolderIdsAsync(ctx, notesFilter.FolderId.Value);
                    query = query.Where(n => folderIds.Contains(n.FolderId));
                }
                else
                {
                    query = query.Where(n => n.FolderId == notesFilter.FolderId);
                }
            }

            if (notesFilter.NoteTypeId != null)
                query = query.Where(n => n.NoteTypeId == notesFilter.NoteTypeId);

            if (!string.IsNullOrEmpty(notesFilter.Topic))
                query = isSqlServer
                    ? query.Where(n => EF.Functions.Collate(n.Topic, AccentInsensitiveCollation).Contains(notesFilter.Topic))
                    : query.Where(n => EF.Functions.Like(n.Topic, $"%{notesFilter.Topic}%"));

            if (!string.IsNullOrEmpty(notesFilter.Tags))
                query = isSqlServer
                    ? query.Where(n => EF.Functions.Collate(n.Tags, AccentInsensitiveCollation).Contains(notesFilter.Tags))
                    : query.Where(n => EF.Functions.Like(n.Tags, $"%{notesFilter.Tags}%"));

            if (!string.IsNullOrEmpty(notesFilter.Description))
            {
                // KNote Atlas, stage 4 (4.6a): also in the note's tasks and resources, if chosen.
                var text = notesFilter.Description;
                var pattern = $"%{text}%";
                var inTasks = notesFilter.SearchInNoteTasks;
                var inResources = notesFilter.SearchInResources;
                var resourceNotes = inResources ? await NotesWithResourcesMatchingAsync(ctx, pattern, isSqlServer) : new List<Guid>();
                var excluded = notesFilter.ResourcesExcludedNoteTypeIds ?? new List<Guid>();
                query = isSqlServer
                    ? query.Where(n => EF.Functions.Collate(n.Description, AccentInsensitiveCollation).Contains(text)
                                     || (inTasks && n.NoteTasks.Any(t => EF.Functions.Collate(t.Tags, AccentInsensitiveCollation).Contains(text)
                                                                       || EF.Functions.Collate(t.Description, AccentInsensitiveCollation).Contains(text)))
                                     || (inResources && resourceNotes.Contains(n.NoteId) && (n.NoteTypeId == null || !excluded.Contains(n.NoteTypeId.Value))))
                    : query.Where(n => EF.Functions.Like(n.Description, pattern)
                                     || (inTasks && n.NoteTasks.Any(t => EF.Functions.Like(t.Tags, pattern) || EF.Functions.Like(t.Description, pattern)))
                                     || (inResources && resourceNotes.Contains(n.NoteId) && (n.NoteTypeId == null || !excluded.Contains(n.NoteTypeId.Value))));
            }

            if (notesFilter.TaskUserId != null)
                query = query.Where(n => n.NoteTasks.Any(t => t.UserId == notesFilter.TaskUserId));

            // The last day is included: up to the start of the next one.
            if (notesFilter.CreatedFrom is DateTime createdFrom)
            {
                var start = createdFrom.Date;
                query = query.Where(n => n.CreationDateTime >= start);
            }
            if (notesFilter.CreatedTo is DateTime createdTo)
            {
                var end = createdTo.Date.AddDays(1);
                query = query.Where(n => n.CreationDateTime < end);
            }
            if (notesFilter.ModifiedFrom is DateTime modifiedFrom)
            {
                var start = modifiedFrom.Date;
                query = query.Where(n => n.ModificationDateTime >= start);
            }
            if (notesFilter.ModifiedTo is DateTime modifiedTo)
            {
                var end = modifiedTo.Date.AddDays(1);
                query = query.Where(n => n.ModificationDateTime < end);
            }

            if (notesFilter.ExcludeNoteTypeIds?.Count > 0)
            {
                var excludeNoteTypeIds = notesFilter.ExcludeNoteTypeIds;
                query = query.Where(n => n.NoteTypeId == null || !excludeNoteTypeIds.Contains(n.NoteTypeId.Value));
            }

            // A TagsValue is found by one of its values too («Computers» in «Computers, Manufacturers»), as in the Dapper repository.
            foreach (var f in notesFilter.AttributesFilter)
            {
                var atrId = f.AtrId;
                var value = f.Value;
                var (first, middle, last) = TagsValueRules.LikePatterns(value);
                query = first == null
                    ? query.Where(n => n.KAttributes.Any(a => a.KAttributeId == atrId && a.Value == value))
                    : query.Where(n => n.KAttributes.Any(a => a.KAttributeId == atrId && (a.Value == value
                        || (a.KAttribute.KAttributeDataType == EnumKAttributeDataType.TagsValue
                            && (EF.Functions.Like(a.Value, first) || EF.Functions.Like(a.Value, middle) || EF.Functions.Like(a.Value, last))))));
            }

            result.TotalCount = await query.CountAsync();

            // Order by and pagination
            query = OrderNotes(query, notesFilter.OrderColumn, notesFilter.OrderAscending)
                ?? query.OrderBy(n => n.Priority).ThenBy(n => n.Topic);
            query = query.Pagination(notesFilter.PageIdentifier);

            // Get content
            result.Entity = await query
                .Select(u => u.GetSimpleDto<T>())
                .ToListAsync();

            await CloseIsTempConnection(ctx);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // Root folder id plus every descendant in its subtree, computed in-memory (same "load all
    // folders, walk ParentId in C#" approach already used by IKntFolderRepository.GetTreeAsync -
    // the folder table is never large enough to justify a recursive query per SQL engine).
    private static async Task<List<Guid>> GetDescendantFolderIdsAsync(KntDbContext ctx, Guid rootFolderId)
    {
        var allFolders = await ctx.Folders
            .Select(f => new { f.FolderId, f.ParentId })
            .ToListAsync();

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

    // KNote Atlas, stage 4 (D18): the notes with a resource whose description or text read (ExtractedText, out of the model of EF:
    // read with SQL of its own, as GetResourceTextAsync) matches the pattern, accent-insensitive as the other conditions (on SQLite,
    // the LIKE of KntSqliteAccentFunctions).
    private static async Task<List<Guid>> NotesWithResourcesMatchingAsync(KntDbContext ctx, string pattern, bool isSqlServer) =>
        await ctx.Database.SqlQueryRaw<Guid>(isSqlServer ? ResourcesMatchingSqlServer : ResourcesMatchingSqlite, pattern).ToListAsync();

    // The pattern is a parameter ({0}); only the collation (AccentInsensitiveCollation) is in the text.
    private const string ResourcesMatchingSqlServer =
        "SELECT DISTINCT NoteId AS Value FROM Resources WHERE [Description] COLLATE Latin1_General_100_CI_AI_SC LIKE {0} " +
        "OR ExtractedText COLLATE Latin1_General_100_CI_AI_SC LIKE {0}";
    private const string ResourcesMatchingSqlite =
        "SELECT DISTINCT NoteId AS Value FROM Resources WHERE [Description] LIKE {0} OR ExtractedText LIKE {0}";

    private async Task<Result<List<T>>> GetSearchPrivateAsync<T>(NotesSearchDto notesSearch) where T : NoteMinimalDto, new()
    {
        try
        {
            var result = new Result<List<T>>();

            int searchNumber;
            var ctx = GetOpenConnection();
            var notes = new GenericRepositoryEF<KntDbContext, Note>(ctx);

            var query = notes.Queryable;
            var isSqlServer = _repositoryRef.Provider == "Microsoft.Data.SqlClient";

            searchNumber = ExtractNoteNumberSearch(notesSearch.TextSearch);

            if (searchNumber > 0)
                query = query.Where(n => n.NoteNumber == searchNumber);

            else
            {
                var listTokens = ExtractListTokensSearch(notesSearch.TextSearch);
                // The description only with its option (the token "***" that also turned it on is gone: KNote Atlas 4.6a).
                var flagSearchDescription = notesSearch.SearchInDescription;

                var searchInNoteTasks = notesSearch.SearchInNoteTasks;
                // KNote Atlas, stage 4 (D18): the resources, read with SQL of its own (ExtractedText is out of the model of EF).
                var searchInResources = notesSearch.SearchInResources;
                var excluded = notesSearch.ResourcesExcludedNoteTypeIds ?? new List<Guid>();

                foreach (var token in listTokens)
                {
                    if (string.IsNullOrEmpty(token))
                        continue;

                    if (token[0] != '!')
                    {
                        var pattern = $"%{token}%";
                        var resourceNotes = searchInResources ? await NotesWithResourcesMatchingAsync(ctx, pattern, isSqlServer) : new List<Guid>();
                        query = isSqlServer
                            ? query.Where(n => EF.Functions.Collate(n.Topic, AccentInsensitiveCollation).Contains(token)
                                             || EF.Functions.Collate(n.Tags, AccentInsensitiveCollation).Contains(token)
                                             || (flagSearchDescription && EF.Functions.Collate(n.Description, AccentInsensitiveCollation).Contains(token))
                                             || (searchInNoteTasks && n.NoteTasks.Any(t => EF.Functions.Collate(t.Tags, AccentInsensitiveCollation).Contains(token)
                                                                                         || EF.Functions.Collate(t.Description, AccentInsensitiveCollation).Contains(token)))
                                             || (searchInResources && resourceNotes.Contains(n.NoteId) && (n.NoteTypeId == null || !excluded.Contains(n.NoteTypeId.Value))))
                            : query.Where(n => EF.Functions.Like(n.Topic, pattern)
                                             || EF.Functions.Like(n.Tags, pattern)
                                             || (flagSearchDescription && EF.Functions.Like(n.Description, pattern))
                                             || (searchInNoteTasks && n.NoteTasks.Any(t => EF.Functions.Like(t.Tags, pattern) || EF.Functions.Like(t.Description, pattern)))
                                             || (searchInResources && resourceNotes.Contains(n.NoteId) && (n.NoteTypeId == null || !excluded.Contains(n.NoteTypeId.Value))));
                    }
                    else
                    {
                        var tokenNot = token.Substring(1, token.Length - 1);
                        var patternNot = $"%{tokenNot}%";
                        var resourceNotesNot = searchInResources ? await NotesWithResourcesMatchingAsync(ctx, patternNot, isSqlServer) : new List<Guid>();
                        query = isSqlServer
                            ? query.Where(n => !EF.Functions.Collate(n.Topic, AccentInsensitiveCollation).Contains(tokenNot)
                                             && !EF.Functions.Collate(n.Tags, AccentInsensitiveCollation).Contains(tokenNot)
                                             && (!flagSearchDescription || !EF.Functions.Collate(n.Description, AccentInsensitiveCollation).Contains(tokenNot))
                                             && (!searchInNoteTasks || !n.NoteTasks.Any(t => EF.Functions.Collate(t.Tags, AccentInsensitiveCollation).Contains(tokenNot)
                                                                                           || EF.Functions.Collate(t.Description, AccentInsensitiveCollation).Contains(tokenNot)))
                                             && (!searchInResources || !(resourceNotesNot.Contains(n.NoteId) && (n.NoteTypeId == null || !excluded.Contains(n.NoteTypeId.Value)))))
                            : query.Where(n => !EF.Functions.Like(n.Topic, patternNot)
                                             && !EF.Functions.Like(n.Tags, patternNot)
                                             && (!flagSearchDescription || !EF.Functions.Like(n.Description, patternNot))
                                             && (!searchInNoteTasks || !n.NoteTasks.Any(t => EF.Functions.Like(t.Tags, patternNot) || EF.Functions.Like(t.Description, patternNot)))
                                             && (!searchInResources || !(resourceNotesNot.Contains(n.NoteId) && (n.NoteTypeId == null || !excluded.Contains(n.NoteTypeId.Value)))));
                    }
                }
            }

            if (notesSearch.ExcludeNoteTypeIds?.Count > 0)
            {
                var excludeNoteTypeIds = notesSearch.ExcludeNoteTypeIds;
                query = query.Where(n => n.NoteTypeId == null || !excludeNoteTypeIds.Contains(n.NoteTypeId.Value));
            }

            result.TotalCount = await query.CountAsync();

            // Order by and pagination
            // By default by Topic, as the Dapper repository.
            query = OrderNotes(query, notesSearch.OrderColumn, notesSearch.OrderAscending)
                ?? query.OrderBy(n => n.Topic);
            query = query.Pagination(notesSearch.PageIdentifier);

            // Get content
            result.Entity = await query
                .Select(u => u.GetSimpleDto<T>())
                .ToListAsync();

            await CloseIsTempConnection(ctx);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    #endregion
}
