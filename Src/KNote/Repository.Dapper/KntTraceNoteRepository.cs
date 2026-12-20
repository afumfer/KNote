using System.Data.Common;
using System.Reflection;
using Dapper;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Repository.Dapper;

public class KntTraceNoteRepository : KntRepositoryDapperBase, IKntTraceNoteRepository
{
    public KntTraceNoteRepository(DbConnection singletonConnection, RepositoryRef repositoryRef)
        : base(singletonConnection, repositoryRef)
    {
    }

    public KntTraceNoteRepository(RepositoryRef repositoryRef)
        : base(repositoryRef)
    {
    }

    public async Task<Result<List<TraceNoteDto>>> GetAllByFromIdAsync(Guid fromId, IReadOnlyCollection<Guid> excludedTypeIds = null)
    {
        try
        {
            var result = new Result<List<TraceNoteDto>>();

            var db = GetOpenConnection();

            var sql = @"SELECT TraceNoteId, FromId, ToId, [Order], Weight, TraceNoteTypeId FROM TraceNotes
                    WHERE FromId = @FromId" + ExcludedTypesFilter(excludedTypeIds) + " ORDER BY [Order]";
            var entity = await db.QueryAsync<TraceNoteDto>(sql, new { FromId = fromId, Excluded = excludedTypeIds?.ToList() });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<TraceNoteDto>>> GetAllByToIdAsync(Guid toId, IReadOnlyCollection<Guid> excludedTypeIds = null)
    {
        try
        {
            var result = new Result<List<TraceNoteDto>>();

            var db = GetOpenConnection();

            var sql = @"SELECT TraceNoteId, FromId, ToId, [Order], Weight, TraceNoteTypeId FROM TraceNotes
                    WHERE ToId = @ToId" + ExcludedTypesFilter(excludedTypeIds) + " ORDER BY [Order]";
            var entity = await db.QueryAsync<TraceNoteDto>(sql, new { ToId = toId, Excluded = excludedTypeIds?.ToList() });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<TraceNoteDto>> GetAsync(Guid id)
    {
        try
        {
            var result = new Result<TraceNoteDto>();

            var db = GetOpenConnection();

            var sql = @"SELECT TraceNoteId, FromId, ToId, [Order], Weight, TraceNoteTypeId FROM TraceNotes
                    WHERE TraceNoteId = @Id";
            var entity = await db.QueryFirstOrDefaultAsync<TraceNoteDto>(sql.ToString(), new { Id = id });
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

    public async Task<Result<TraceNoteDto>> AddAsync(TraceNoteDto entity, IReadOnlyList<KLogWriteDto> history = null)
    {
        try
        {
            var result = new Result<TraceNoteDto>();

            var db = GetOpenConnection();

            var sql = @"INSERT INTO TraceNotes (TraceNoteId, FromId, ToId, [Order], Weight, TraceNoteTypeId)
                        VALUES (@TraceNoteId, @FromId, @ToId, @Order, @Weight, @TraceNoteTypeId)";
            var r = await ExecuteNotedAsync(db, sql.ToString(),
                new { entity.TraceNoteId, entity.FromId, entity.ToId, entity.Order, entity.Weight, entity.TraceNoteTypeId }, history);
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

    public async Task<Result<TraceNoteDto>> UpdateAsync(TraceNoteDto entity, IReadOnlyList<KLogWriteDto> history = null)
    {
        try
        {
            var result = new Result<TraceNoteDto>();

            var db = GetOpenConnection();

            var sql = @"UPDATE TraceNotes SET
                    FromId = @FromId,
                    ToId = @ToId,
                    [Order] = @Order,
                    Weight = @Weight,
                    TraceNoteTypeId = @TraceNoteTypeId
                WHERE TraceNoteId = @TraceNoteId";
            var r = await ExecuteNotedAsync(db, sql.ToString(),
                new { entity.TraceNoteId, entity.FromId, entity.ToId, entity.Order, entity.Weight, entity.TraceNoteTypeId }, history);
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

    public async Task<Result> DeleteAsync(Guid id, IReadOnlyList<KLogWriteDto> history = null)
    {
        try
        {
            var result = new Result();

            var db = GetOpenConnection();

            var sql = @"DELETE FROM TraceNotes WHERE TraceNoteId = @Id";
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

    public async Task<Result> ReplaceSuggestedAsync(Guid fromId, Guid traceNoteTypeId, IReadOnlyList<TraceNoteDto> traceNotes)
    {
        try
        {
            var db = GetOpenConnection();
            try
            {
                await using var transaction = await BeginTransactionAsync(db);

                await db.ExecuteAsync("DELETE FROM TraceNotes WHERE FromId = @FromId AND TraceNoteTypeId = @TypeId",
                    new { FromId = fromId, TypeId = traceNoteTypeId }, transaction);

                // Only to a note that exists (it may have been deleted since it was read).
                var sql = @"INSERT INTO TraceNotes (TraceNoteId, FromId, ToId, [Order], Weight, TraceNoteTypeId)
                    SELECT @TraceNoteId, @FromId, @ToId, @Order, @Weight, @TraceNoteTypeId
                    WHERE EXISTS (SELECT 1 FROM Notes WHERE NoteId = @ToId)";
                await db.ExecuteAsync(sql, (traceNotes ?? Array.Empty<TraceNoteDto>())
                    .Where(t => t.ToId != fromId)
                    .GroupBy(t => t.ToId).Select(g => g.First())
                    .Select(t => new
                    {
                        TraceNoteId = t.TraceNoteId == Guid.Empty ? Guid.NewGuid() : t.TraceNoteId,
                        FromId = fromId,
                        t.ToId,
                        t.Order,
                        t.Weight,
                        TraceNoteTypeId = traceNoteTypeId
                    }).ToList(), transaction);

                await transaction.CommitAsync();
            }
            finally
            {
                await CloseIsTempConnection(db);
            }

            return new Result();
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<int>> DeleteAllOfTypeAsync(Guid traceNoteTypeId)
    {
        try
        {
            var db = GetOpenConnection();

            var rows = await db.ExecuteAsync("DELETE FROM TraceNotes WHERE TraceNoteTypeId = @TypeId", new { TypeId = traceNoteTypeId });

            await CloseIsTempConnection(db);

            return new Result<int> { Entity = rows };
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<NotePairDto>>> GetLinkedPairsAsync(Guid? similarTypeId, double minWeight, IReadOnlyCollection<Guid> kNoteTypeIds)
    {
        try
        {
            var db = GetOpenConnection();

            var kNotes = (kNoteTypeIds ?? Array.Empty<Guid>()).Distinct().ToList();
            var ofPeople = kNotes.Count == 0 ? "1 = 1" : "TraceNoteTypeId IS NULL OR TraceNoteTypeId NOT IN @KNotes";
            var similar = similarTypeId == null ? "" : " OR (TraceNoteTypeId = @SimilarId AND Weight >= @MinWeight)";
            var rows = await db.QueryAsync<NotePairDto>($@"SELECT FromId, ToId, CASE WHEN TraceNoteTypeId = @SimilarId THEN Weight ELSE 1.0 END AS Weight
                FROM TraceNotes WHERE ({ofPeople}){similar};",
                new { KNotes = kNotes, SimilarId = similarTypeId, MinWeight = minWeight });

            await CloseIsTempConnection(db);

            return new Result<List<NotePairDto>>(rows.ToList());
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<List<SuggestedRelationRowDto>>> GetSuggestedAsync(Guid noteId, IReadOnlyCollection<Guid> suggestedTypeIds)
    {
        try
        {
            var result = new Result<List<SuggestedRelationRowDto>> { Entity = new() };
            var types = suggestedTypeIds?.Distinct().ToList() ?? new List<Guid>();
            if (types.Count == 0)
                return result;

            var db = GetOpenConnection();

            // B13: not a pair with a relation of another type (or without one), in either direction.
            var sql = @"SELECT t.FromId, t.ToId, t.[Order], t.Weight, tt.Name AS TraceNoteTypeName,
                    n.NoteId AS OtherNoteId, n.NoteNumber AS OtherNoteNumber, n.Topic AS OtherNoteTopic
                FROM TraceNotes t
                    INNER JOIN TraceNoteTypes tt ON tt.TraceNoteTypeId = t.TraceNoteTypeId
                    INNER JOIN Notes n ON n.NoteId = CASE WHEN t.FromId = @NoteId THEN t.ToId ELSE t.FromId END
                WHERE (t.FromId = @NoteId OR t.ToId = @NoteId) AND t.TraceNoteTypeId IN @Types
                    AND NOT EXISTS (SELECT 1 FROM TraceNotes o
                        WHERE ((o.FromId = t.FromId AND o.ToId = t.ToId) OR (o.FromId = t.ToId AND o.ToId = t.FromId))
                            AND (o.TraceNoteTypeId IS NULL OR o.TraceNoteTypeId NOT IN @Types))";
            var rows = await db.QueryAsync<SuggestedRelationRowDto>(sql, new { NoteId = noteId, Types = types });
            result.Entity = rows.ToList();

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<TraceNoteDto>> AddReplacingAsync(TraceNoteDto entity, IReadOnlyCollection<Guid> replacedTypeIds,
        IReadOnlyList<KLogWriteDto> history = null)
    {
        try
        {
            var result = new Result<TraceNoteDto>();
            var types = replacedTypeIds?.Distinct().ToList() ?? new List<Guid>();

            var db = GetOpenConnection();
            try
            {
                await using var transaction = await BeginTransactionAsync(db);

                if (types.Count > 0)
                    await db.ExecuteAsync(@"DELETE FROM TraceNotes
                        WHERE ((FromId = @FromId AND ToId = @ToId) OR (FromId = @ToId AND ToId = @FromId)) AND TraceNoteTypeId IN @Types",
                        new { entity.FromId, entity.ToId, Types = types }, transaction);

                var sql = @"INSERT INTO TraceNotes (TraceNoteId, FromId, ToId, [Order], Weight, TraceNoteTypeId)
                        VALUES (@TraceNoteId, @FromId, @ToId, @Order, @Weight, @TraceNoteTypeId)";
                var r = await db.ExecuteAsync(sql,
                    new { entity.TraceNoteId, entity.FromId, entity.ToId, entity.Order, entity.Weight, entity.TraceNoteTypeId }, transaction);
                if (r == 0)
                    result.AddErrorMessage(KntTexts.FolderRepository_EntityNotInserted);
                else
                {
                    foreach (var write in history?.Where(w => w?.Row != null) ?? Enumerable.Empty<KLogWriteDto>())
                        await KntHistoryWriter.WriteAsync(db, transaction, write);
                    await transaction.CommitAsync();
                }
                result.Entity = entity;
            }
            finally
            {
                await CloseIsTempConnection(db);
            }

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // B2: without the relations of these types (the ones without a type are kept).
    private static string ExcludedTypesFilter(IReadOnlyCollection<Guid> excludedTypeIds) =>
        excludedTypeIds == null || excludedTypeIds.Count == 0
            ? ""
            : " AND (TraceNoteTypeId IS NULL OR TraceNoteTypeId NOT IN @Excluded)";
}
