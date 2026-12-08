using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;

namespace KNote.Service.Core;

/// <summary>
/// The types of relation of KNote (KNote Atlas, stage 3b, B1: KntConst.KNoteTraceNoteTypeNames) that exist in a repository, by their
/// exact name (not by the prefix @: @IncludeCode is a type of the people).
/// </summary>
internal static class KntRelationTypes
{
    /// <summary>The ids of the types of KNote of the repository (only the ones created).</summary>
    public static Task<List<Guid>> KNoteTypeIdsAsync(IKntService service) => IdsAsync(service, KntConst.IsKNoteTraceNoteType);

    /// <summary>B2: the ids of the types of the suggestions (@Mentions, @Similar, @Dismissed), out of the readings of always.</summary>
    public static Task<List<Guid>> SuggestionTypeIdsAsync(IKntService service) => IdsAsync(service, KntConst.IsSuggestionTraceNoteType);

    /// <summary>Whether a type is one of KNote's (null: a relation without a type, of the people).</summary>
    public static async Task<bool> IsKNoteTypeAsync(IKntService service, Guid? traceNoteTypeId, Func<string, bool> which = null)
    {
        if (traceNoteTypeId is not Guid typeId)
            return false;
        var resType = await service.Repository.TraceNoteTypes.GetAsync(typeId);
        return resType.IsValid && (which ?? KntConst.IsKNoteTraceNoteType)(resType.Entity?.Name);
    }

    private static async Task<List<Guid>> IdsAsync(IKntService service, Func<string, bool> which)
    {
        var resTypes = await service.Repository.TraceNoteTypes.GetAllAsync();
        if (!resTypes.IsValid)
            throw new KntServiceException(string.Join(" ", resTypes.ListErrorMessage));
        return (resTypes.Entity ?? new()).Where(t => which(t.Name)).Select(t => t.TraceNoteTypeId).ToList();
    }
}
