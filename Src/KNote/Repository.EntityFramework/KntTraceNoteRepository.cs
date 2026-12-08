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

    // The relations deleted with ExecuteDelete no longer tracked (a context kept between calls would still have them).
    internal static void DetachTraceNotes(KntDbContext ctx, Func<TraceNote, bool> predicate)
    {
        foreach (var entry in ctx.ChangeTracker.Entries<TraceNote>().Where(e => predicate(e.Entity)).ToList())
            entry.State = EntityState.Detached;
    }
}
