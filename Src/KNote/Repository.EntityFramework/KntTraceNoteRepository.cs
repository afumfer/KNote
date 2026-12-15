using KNote.Model;
using KNote.Model.Dto;
using KNote.Repository.EntityFramework.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace KNote.Repository.EntityFramework;

public class KntTraceNoteRepository : KntRepositoryEFBase, IKntTraceNoteRepository
{
    public KntTraceNoteRepository(KntDbContext singletonContext, RepositoryRef repositoryRef)
        : base(singletonContext, repositoryRef)
    {
    }

    public KntTraceNoteRepository(RepositoryRef repositoryRef)
        : base(repositoryRef)
    {
    }

    public async Task<Result<List<TraceNoteDto>>> GetAllByFromIdAsync(Guid fromId, IReadOnlyCollection<Guid> excludedTypeIds = null)
    {
        var result = new Result<List<TraceNoteDto>>();

        try
        {
            var ctx = GetOpenConnection();
            var traceNotes = new GenericRepositoryEF<KntDbContext, TraceNote>(ctx);

            var resGenRep = excludedTypeIds == null || excludedTypeIds.Count == 0
                ? await traceNotes.GetAllAsync(t => t.FromId == fromId)
                : await traceNotes.GetAllAsync(t => t.FromId == fromId
                    && (t.TraceNoteTypeId == null || !excludedTypeIds.Contains(t.TraceNoteTypeId.Value)));
            result.Entity = resGenRep.Entity?
                .Select(t => t.GetSimpleDto<TraceNoteDto>())
                .OrderBy(t => t.Order)
                .ToList();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result<List<TraceNoteDto>>> GetAllByToIdAsync(Guid toId, IReadOnlyCollection<Guid> excludedTypeIds = null)
    {
        var result = new Result<List<TraceNoteDto>>();

        try
        {
            var ctx = GetOpenConnection();
            var traceNotes = new GenericRepositoryEF<KntDbContext, TraceNote>(ctx);

            var resGenRep = excludedTypeIds == null || excludedTypeIds.Count == 0
                ? await traceNotes.GetAllAsync(t => t.ToId == toId)
                : await traceNotes.GetAllAsync(t => t.ToId == toId
                    && (t.TraceNoteTypeId == null || !excludedTypeIds.Contains(t.TraceNoteTypeId.Value)));
            result.Entity = resGenRep.Entity?
                .Select(t => t.GetSimpleDto<TraceNoteDto>())
                .OrderBy(t => t.Order)
                .ToList();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result<TraceNoteDto>> GetAsync(Guid id)
    {
        var result = new Result<TraceNoteDto>();

        try
        {
            var ctx = GetOpenConnection();
            var traceNotes = new GenericRepositoryEF<KntDbContext, TraceNote>(ctx);

            var resGenRep = await traceNotes.GetAsync((object)id);

            result.Entity = resGenRep.Entity?.GetSimpleDto<TraceNoteDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result<TraceNoteDto>> AddAsync(TraceNoteDto entity, IReadOnlyList<KLogWriteDto> history = null)
    {
        var result = new Result<TraceNoteDto>();

        try
        {
            var ctx = GetOpenConnection();
            var traceNotes = new GenericRepositoryEF<KntDbContext, TraceNote>(ctx);

            var newEntity = new TraceNote();
            newEntity.SetSimpleDto(entity);

            var resGenRep = await NotedAsync(ctx, history, () => traceNotes.AddAsync(newEntity));

            result.Entity = resGenRep.Entity?.GetSimpleDto<TraceNoteDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result<TraceNoteDto>> UpdateAsync(TraceNoteDto entity, IReadOnlyList<KLogWriteDto> history = null)
    {
        var result = new Result<TraceNoteDto>();
        var resGenRep = new Result<TraceNote>();

        try
        {
            var ctx = GetOpenConnection();
            var traceNotes = new GenericRepositoryEF<KntDbContext, TraceNote>(ctx);

            var resGenRepGet = await traceNotes.GetAsync(entity.TraceNoteId);
            TraceNote entityForUpdate;

            if (resGenRepGet.IsValid)
            {
                entityForUpdate = resGenRepGet.Entity;
                entityForUpdate.SetSimpleDto(entity);
                resGenRep = await NotedAsync(ctx, history, () => traceNotes.UpdateAsync(entityForUpdate));
            }
            else
            {
                resGenRep.Entity = null;
                resGenRep.AddErrorMessage("Can't find entity for update.");
            }

            result.Entity = resGenRep.Entity?.GetSimpleDto<TraceNoteDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result> DeleteAsync(Guid id, IReadOnlyList<KLogWriteDto> history = null)
    {
        var result = new Result();

        try
        {
            var ctx = GetOpenConnection();
            var traceNotes = new GenericRepositoryEF<KntDbContext, TraceNote>(ctx);

            var resGenRep = await NotedAsync(ctx, history, () => traceNotes.DeleteAsync(id));
            if (!resGenRep.IsValid)
                result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result> ReplaceSuggestedAsync(Guid fromId, Guid traceNoteTypeId, IReadOnlyList<TraceNoteDto> traceNotes)
    {
        try
        {
            var ctx = GetOpenConnection();
            try
            {
                var fresh = (traceNotes ?? Array.Empty<TraceNoteDto>())
                    .Where(t => t.ToId != fromId)
                    .GroupBy(t => t.ToId).Select(g => g.First())
                    .ToList();

                await using var transaction = await ctx.Database.BeginTransactionAsync();

                await ctx.TraceNotes.Where(t => t.FromId == fromId && t.TraceNoteTypeId == traceNoteTypeId).ExecuteDeleteAsync();
                DetachTraceNotes(ctx, t => t.FromId == fromId && t.TraceNoteTypeId == traceNoteTypeId);

                // Only to a note that exists (it may have been deleted since it was read).
                var toIds = fresh.Select(t => t.ToId).ToList();
                var existing = toIds.Count == 0
                    ? new HashSet<Guid>()
                    : (await ctx.Notes.AsNoTracking().Where(n => toIds.Contains(n.NoteId)).Select(n => n.NoteId).ToListAsync()).ToHashSet();
                ctx.TraceNotes.AddRange(fresh.Where(t => existing.Contains(t.ToId)).Select(t => new TraceNote
                {
                    TraceNoteId = t.TraceNoteId == Guid.Empty ? Guid.NewGuid() : t.TraceNoteId,
                    FromId = fromId,
                    ToId = t.ToId,
                    Order = t.Order,
                    Weight = t.Weight,
                    TraceNoteTypeId = traceNoteTypeId
                }));
                await ctx.SaveChangesAsync();

                await transaction.CommitAsync();
            }
            finally
            {
                await CloseIsTempConnection(ctx);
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
            var ctx = GetOpenConnection();

            var rows = await ctx.TraceNotes.Where(t => t.TraceNoteTypeId == traceNoteTypeId).ExecuteDeleteAsync();
            DetachTraceNotes(ctx, t => t.TraceNoteTypeId == traceNoteTypeId);

            await CloseIsTempConnection(ctx);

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
            var ctx = GetOpenConnection();

            var kNotes = (kNoteTypeIds ?? Array.Empty<Guid>()).Distinct().ToList();
            var rows = await ctx.TraceNotes.AsNoTracking()
                .Where(t => t.TraceNoteTypeId == null || !kNotes.Contains(t.TraceNoteTypeId.Value)
                    || (similarTypeId != null && t.TraceNoteTypeId == similarTypeId && t.Weight >= minWeight))
                .Select(t => new NotePairDto { FromId = t.FromId, ToId = t.ToId, Weight = similarTypeId != null && t.TraceNoteTypeId == similarTypeId ? t.Weight : 1.0 })
                .ToListAsync();

            await CloseIsTempConnection(ctx);

            return new Result<List<NotePairDto>>(rows);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    // The relations deleted with ExecuteDelete no longer tracked (a context kept between calls would still have them).
    public async Task<Result<List<SuggestedRelationRowDto>>> GetSuggestedAsync(Guid noteId, IReadOnlyCollection<Guid> suggestedTypeIds)
    {
        try
        {
            var result = new Result<List<SuggestedRelationRowDto>> { Entity = new() };
            var types = suggestedTypeIds?.Distinct().ToList() ?? new List<Guid>();
            if (types.Count == 0)
                return result;

            var ctx = GetOpenConnection();

            var suggested = await ctx.TraceNotes.AsNoTracking()
                .Where(t => (t.FromId == noteId || t.ToId == noteId) && t.TraceNoteTypeId != null && types.Contains(t.TraceNoteTypeId.Value))
                .Select(t => new { t.FromId, t.ToId, t.Order, t.Weight, TypeName = t.TraceNoteType.Name })
                .ToListAsync();

            // B13: not a pair with a relation of another type (or without one), in either direction.
            var excluded = (await ctx.TraceNotes.AsNoTracking()
                .Where(t => (t.FromId == noteId || t.ToId == noteId) && (t.TraceNoteTypeId == null || !types.Contains(t.TraceNoteTypeId.Value)))
                .Select(t => t.FromId == noteId ? t.ToId : t.FromId)
                .ToListAsync()).ToHashSet();

            var otherIds = suggested.Select(t => t.FromId == noteId ? t.ToId : t.FromId).Where(id => !excluded.Contains(id)).Distinct().ToList();
            var notes = otherIds.Count == 0
                ? new Dictionary<Guid, (int Number, string Topic)>()
                : (await ctx.Notes.AsNoTracking().Where(n => otherIds.Contains(n.NoteId))
                    .Select(n => new { n.NoteId, n.NoteNumber, n.Topic }).ToListAsync())
                    .ToDictionary(n => n.NoteId, n => (Number: n.NoteNumber, n.Topic));

            foreach (var t in suggested)
            {
                var otherId = t.FromId == noteId ? t.ToId : t.FromId;
                if (!notes.TryGetValue(otherId, out var other))
                    continue;
                result.Entity.Add(new SuggestedRelationRowDto
                {
                    FromId = t.FromId,
                    ToId = t.ToId,
                    Order = t.Order,
                    Weight = t.Weight,
                    TraceNoteTypeName = t.TypeName,
                    OtherNoteId = otherId,
                    OtherNoteNumber = other.Number,
                    OtherNoteTopic = other.Topic
                });
            }

            await CloseIsTempConnection(ctx);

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
            var fromId = entity.FromId;
            var toId = entity.ToId;

            var ctx = GetOpenConnection();
            try
            {
                await using var transaction = await ctx.Database.BeginTransactionAsync();

                if (types.Count > 0)
                {
                    bool Replaced(TraceNote t) => (t.FromId == fromId && t.ToId == toId || t.FromId == toId && t.ToId == fromId)
                        && t.TraceNoteTypeId is Guid typeId && types.Contains(typeId);
                    await ctx.TraceNotes
                        .Where(t => (t.FromId == fromId && t.ToId == toId || t.FromId == toId && t.ToId == fromId)
                            && t.TraceNoteTypeId != null && types.Contains(t.TraceNoteTypeId.Value))
                        .ExecuteDeleteAsync();
                    DetachTraceNotes(ctx, Replaced);
                }

                var newEntity = new TraceNote();
                newEntity.SetSimpleDto(entity);
                ctx.TraceNotes.Add(newEntity);
                await ctx.SaveChangesAsync();

                foreach (var write in history?.Where(w => w?.Row != null) ?? Enumerable.Empty<KLogWriteDto>())
                    await KntHistoryWriter.WriteAsync(ctx, write);
                await transaction.CommitAsync();

                result.Entity = newEntity.GetSimpleDto<TraceNoteDto>();
            }
            finally
            {
                await CloseIsTempConnection(ctx);
            }

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    internal static void DetachTraceNotes(KntDbContext ctx, Func<TraceNote, bool> predicate)
    {
        foreach (var entry in ctx.ChangeTracker.Entries<TraceNote>().Where(e => predicate(e.Entity)).ToList())
            entry.State = EntityState.Detached;
    }
}
