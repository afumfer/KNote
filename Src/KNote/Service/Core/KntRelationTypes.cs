using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;

namespace KNote.Service.Core;

/// <summary>
/// The types of relation of KNote (KNote Atlas, stage 3b, B1: KntConst.KNoteTraceNoteTypeNames) that exist in a repository, by their
/// exact name (not by the prefix @: @IncludeCode, also of the system, is for the people's own relations).
/// </summary>
internal static class KntRelationTypes
{
    /// <summary>The ids of the types of KNote of the repository (only the ones created).</summary>
    public static Task<List<Guid>> KNoteTypeIdsAsync(IKntService service) => IdsAsync(service, KntConst.IsKNoteTraceNoteType);

    /// <summary>B2: the ids of the types of the suggestions (@Mentions, @Similar, @Dismissed), out of the readings of always.</summary>
    public static Task<List<Guid>> SuggestionTypeIdsAsync(IKntService service) => IdsAsync(service, KntConst.IsSuggestionTraceNoteType);

    /// <summary>The ids of the types of the suggested relations themselves: @Mentions and @Similar (not @Dismissed).</summary>
    public static Task<List<Guid>> SuggestedTypeIdsAsync(IKntService service) => IdsAsync(service, IsSuggested);

    /// <summary>
    /// B13: the other notes of the pairs of a note that are never suggested: the ones related to it by a person (any type, or none, either
    /// direction), by KNote (@DerivedFrom) or dismissed.
    /// </summary>
    public static async Task<HashSet<Guid>> PairedNoteIdsAsync(IKntService service, Guid noteId)
    {
        var suggested = (await SuggestedTypeIdsAsync(service)).ToHashSet();
        bool Paired(Model.Dto.TraceNoteDto t) => !(t.TraceNoteTypeId is Guid typeId && suggested.Contains(typeId));
        var outgoing = await service.Repository.TraceNotes.GetAllByFromIdAsync(noteId);
        var incoming = await service.Repository.TraceNotes.GetAllByToIdAsync(noteId);
        if (!outgoing.IsValid || !incoming.IsValid)
            throw new KntServiceException(string.Join(" ", outgoing.ListErrorMessage.Concat(incoming.ListErrorMessage)));
        return (outgoing.Entity ?? new()).Where(Paired).Select(t => t.ToId)
            .Concat((incoming.Entity ?? new()).Where(Paired).Select(t => t.FromId))
            .ToHashSet();
    }

    private static bool IsSuggested(string name) => name == KntConst.MentionsTraceNoteType || name == KntConst.SimilarTraceNoteType;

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
