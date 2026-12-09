using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Jobs;

namespace KNote.Service.Core;

/// <summary>
/// The suggested relations of a note as the people see them (KNote Atlas, stage 3b, B9-B12): the group «Suggested by KNote» (what the job
/// keeps or, in a note pending and with the job off, what is calculated at the moment), and confirming or dismissing a suggestion, always
/// on the pair of notes (so what was calculated at the moment can be confirmed or dismissed too).
/// </summary>
internal static class KntSuggestedRelations
{
    private const string BypassReason = "the type of the dismissed suggestions (Relations.DismissAsync)";

    /// <summary>
    /// B9, B10: the group of a note. With the job off, the similar notes at the moment (as always, without the pairs dismissed), only if the
    /// repository can search by meaning. With the job on, what is kept; in a note pending (RelationSuggestionRules.IsPending), its mentions
    /// from its text and tasks now, the mentions of the others kept, and its similar notes at the moment (the ones kept if they cannot be
    /// calculated here), «Not saved yet». Never of a note of the system or of KNote.
    /// </summary>
    public static async Task<Result<NoteSuggestionsDto>> GetAsync(IKntService service, Guid noteId, CancellationToken cancellationToken)
    {
        var result = new Result<NoteSuggestionsDto> { Entity = new NoteSuggestionsDto() };
        var group = result.Entity;

        var note = (await service.Repository.Notes.GetAsync(noteId)).Entity;
        if (note == null)
        {
            result.AddErrorMessage("The note does not exist.");
            return result;
        }

        var eligible = await KntRelationsMaintainer.EligibleNotesAsync(service, result);
        if (eligible == null)
            return result;
        var eligibleIds = eligible.Select(n => n.NoteId).ToHashSet();
        if (!eligibleIds.Contains(noteId))
            return result;

        group.JobOn = await RelationsMaintenanceJob.IsOnAsync(service);
        var resModels = await service.SystemValues.GetRepositoryAiModelsAsync();
        var indexKey = resModels.IsValid ? resModels.Entity?.GetIndexKey() : null;
        // Without an index here (no model, no generator, no rows), no similar notes at the moment: the reason is not an error of the group.
        var index = await KntSemanticSearcher.OpenAsync(service, new Result());

        var paired = await KntRelationTypes.PairedNoteIdsAsync(service, noteId);
        var rows = new List<SuggestedRelationRowDto>();
        var fragments = new Dictionary<Guid, string>();

        if (!group.JobOn)
        {
            // As in delivery 0.5: without the index, no group.
            if (index == null)
                return result;
            group.Available = true;
            if (!await SimilarAtTheMomentAsync(service, index, noteId, SemanticSearchRules.MaxSimilarNotes, id => !paired.Contains(id), rows,
                    fragments, group, result, cancellationToken))
                return result;
            group.Relations = Lines(noteId, rows, fragments);
            return result;
        }

        group.Available = true;
        var resKept = await service.Repository.TraceNotes.GetSuggestedAsync(noteId, await KntRelationTypes.SuggestedTypeIdsAsync(service));
        if (!resKept.IsValid)
        {
            result.AddListErrorMessage(resKept.ListErrorMessage);
            return result;
        }
        var kept = resKept.Entity ?? new();

        var state = await KntRelationsState.ReadAsync(service);
        var citationMark = await KntCitationMark.ReadAsync(service);
        var lastChange = await LastChangeAsync(service, noteId, indexKey);
        if (!RelationSuggestionRules.IsPending(state, note.NoteNumber, lastChange, indexKey, citationMark))
        {
            group.Relations = RelationSuggestionRules.Lines(noteId, kept);
            return result;
        }

        // B9: a note pending. The mentions of the others depend on their text: the ones kept.
        group.NotSavedYet = true;
        rows.AddRange(kept.Where(r => r.TraceNoteTypeName == KntConst.MentionsTraceNoteType && r.ToId == noteId));

        var resTasks = await service.Repository.Notes.GetNoteTasksAsync(noteId);
        var eligibleByNumber = eligible.GroupBy(n => n.NoteNumber).ToDictionary(g => g.Key, g => g.First().NoteId);
        foreach (var mention in KntRelationsMaintainer.Mentions(note, resTasks.Entity, eligibleByNumber, paired, citationMark))
        {
            var other = (await service.Repository.Notes.GetAsync(mention.ToId)).Entity;
            if (other != null)
                rows.Add(Row(noteId, other.NoteId, other.NoteNumber, other.Topic, KntConst.MentionsTraceNoteType, mention.Order, mention.Weight));
        }

        if (index != null)
        {
            if (!await SimilarAtTheMomentAsync(service, index, noteId, SemanticSearchRules.MaxSavedSimilarNotes,
                    id => eligibleIds.Contains(id) && !paired.Contains(id), rows, fragments, group, result, cancellationToken))
                return result;
        }
        else
            // They cannot be calculated here (no generator of the model): the ones kept, which may be out of date.
            rows.AddRange(kept.Where(r => r.TraceNoteTypeName == KntConst.SimilarTraceNoteType));

        group.Relations = Lines(noteId, rows, fragments);
        return result;
    }

    /// <summary>
    /// B11: a suggestion confirmed: a relation of the person (of the type chosen, or none) in place of the suggestions of the pair, in one
    /// transaction, noted in the two notes as a relation added with what KNote suggested. From then on the system does not touch it.
    /// </summary>
    public static async Task<Result<TraceNoteDto>> ConfirmAsync(IKntService service, RelationConfirmDto request)
    {
        var result = new Result<TraceNoteDto>();
        if (!await CheckPairAsync(service, request.NoteId, request.OtherNoteId, result))
            return result;

        if (await KntRelationTypes.IsKNoteTypeAsync(service, request.TraceNoteTypeId))
        {
            result.AddErrorMessage("This type of relation is KNote's: choose another one.");
            return result;
        }
        if (request.TraceNoteTypeId is Guid typeId && !(await service.Repository.TraceNoteTypes.GetAsync(typeId)).IsValid)
        {
            result.AddErrorMessage("The type of relation does not exist.");
            return result;
        }

        var relation = new TraceNoteDto
        {
            TraceNoteId = Guid.NewGuid(),
            FromId = request.Outgoing ? request.NoteId : request.OtherNoteId,
            ToId = request.Outgoing ? request.OtherNoteId : request.NoteId,
            Order = request.Order,
            Weight = request.Weight,
            TraceNoteTypeId = request.TraceNoteTypeId
        };
        var suggestedBy = RelationSuggestionRules.SuggestedText(request.Mentions, request.Similarity);
        var history = await KntHistory.PrepareRelationAsync(service, null, relation, string.IsNullOrEmpty(suggestedBy) ? null : suggestedBy);
        return await service.Repository.TraceNotes.AddReplacingAsync(relation, await KntRelationTypes.SuggestedTypeIdsAsync(service), history);
    }

    /// <summary>
    /// B12: a suggestion dismissed: the suggestions of the pair deleted and a row @Dismissed from the note seen, for the whole pair (its two
    /// kinds and directions). Not noted (B14). Already dismissed: nothing.
    /// </summary>
    public static async Task<Result> DismissAsync(IKntService service, RelationPairDto pair)
    {
        var result = new Result();
        if (await IsDismissedAsync(service, pair.NoteId, pair.OtherNoteId))
            return result;
        var resPair = new Result<TraceNoteDto>();
        if (!await CheckPairAsync(service, pair.NoteId, pair.OtherNoteId, resPair))
        {
            result.AddListErrorMessage(resPair.ListErrorMessage);
            return result;
        }

        var dismissedId = await KntSystemNotes.EnsureTraceNoteTypeAsync(service, KntConst.DismissedTraceNoteType,
            "Dismissed: a suggestion of KNote a person dismissed.", BypassReason, result);
        if (!result.IsValid || dismissedId == Guid.Empty)
        {
            if (result.IsValid)
                result.AddErrorMessage("The type of the dismissed suggestions could not be created.");
            return result;
        }

        var resAdd = await service.Repository.TraceNotes.AddReplacingAsync(new TraceNoteDto
        {
            TraceNoteId = Guid.NewGuid(),
            FromId = pair.NoteId,
            ToId = pair.OtherNoteId,
            TraceNoteTypeId = dismissedId
        }, await KntRelationTypes.SuggestedTypeIdsAsync(service));
        if (!resAdd.IsValid)
            result.AddListErrorMessage(resAdd.ListErrorMessage);
        return result;
    }

    // Two notes that exist, of the people, not related yet (B13: a pair with a relation of a person, @DerivedFrom or dismissed is never
    // suggested, so it is not confirmed or dismissed either).
    private static async Task<bool> CheckPairAsync(IKntService service, Guid noteId, Guid otherNoteId, Result<TraceNoteDto> result)
    {
        if (noteId == Guid.Empty || otherNoteId == Guid.Empty || noteId == otherNoteId)
        {
            result.AddErrorMessage("Two different notes are required.");
            return false;
        }
        var eligible = await KntRelationsMaintainer.EligibleNotesAsync(service, result);
        if (eligible == null)
            return false;
        var eligibleIds = eligible.Select(n => n.NoteId).ToHashSet();
        if (!eligibleIds.Contains(noteId) || !eligibleIds.Contains(otherNoteId))
        {
            result.AddErrorMessage("The note does not exist, or KNote does not suggest relations of it.");
            return false;
        }
        if ((await KntRelationTypes.PairedNoteIdsAsync(service, noteId)).Contains(otherNoteId))
        {
            result.AddErrorMessage("These notes are already related, or the suggestion was dismissed.");
            return false;
        }
        return true;
    }

    // B12: a pair already dismissed (either direction).
    private static async Task<bool> IsDismissedAsync(IKntService service, Guid noteId, Guid otherNoteId)
    {
        if (noteId == Guid.Empty || otherNoteId == Guid.Empty)
            return false;
        var types = (await service.Repository.TraceNoteTypes.GetAllAsync()).Entity ?? new();
        if (types.FirstOrDefault(t => t.Name == KntConst.DismissedTraceNoteType) is not { } dismissed)
            return false;
        var outgoing = (await service.Repository.TraceNotes.GetAllByFromIdAsync(noteId)).Entity ?? new();
        var incoming = (await service.Repository.TraceNotes.GetAllByToIdAsync(noteId)).Entity ?? new();
        return outgoing.Any(t => t.ToId == otherNoteId && t.TraceNoteTypeId == dismissed.TraceNoteTypeId)
            || incoming.Any(t => t.FromId == otherNoteId && t.TraceNoteTypeId == dismissed.TraceNoteTypeId);
    }

    // B9: the last change of a note: its last row of the history or its last indexing (of the model of the repository).
    private static async Task<DateTime?> LastChangeAsync(IKntService service, Guid noteId, string indexKey)
    {
        DateTime? last = (await service.Repository.History.GetLastAsync(HistoryEntities.Note, noteId)).Entity?.LastDateTime;
        if (indexKey != null)
        {
            var chunks = (await service.Repository.SemanticIndex.GetNoteChunksAsync(noteId, indexKey)).Entity;
            if (chunks?.Count > 0)
            {
                var indexed = chunks.Max(c => c.IndexedDateTime);
                if (last == null || indexed > last)
                    last = indexed;
            }
        }
        return last;
    }

    // The similar notes at the moment, as rows (from the note) and their fragments; the notice when there are none for a reason. False: an
    // error, in result.
    private static async Task<bool> SimilarAtTheMomentAsync(IKntService service, KntSemanticSearcher.Index index, Guid noteId, int max,
        Func<Guid, bool> allowed, List<SuggestedRelationRowDto> rows, Dictionary<Guid, string> fragments, NoteSuggestionsDto group,
        ResultBase result, CancellationToken cancellationToken)
    {
        var notes = await KntSemanticSearcher.AllowedNotesAsync(service, null, result);
        if (notes == null)
            return false;
        var similar = await KntSemanticSearcher.SimilarNotesAsync(service, index, noteId, max, notes, allowed, result, cancellationToken);
        if (similar == null)
            return false;
        if (similar.NotIndexed != null)
        {
            group.SimilarNotice = similar.NotIndexed;
            return true;
        }

        var found = similar.Found;
        group.SimilarNotice = !string.IsNullOrEmpty(found.IndexMaintainedBy) ? SemanticIndexTexts.NoteMaintained(found.IndexMaintainedBy)
            : found.IndexBeingUpdated ? SemanticIndexTexts.NoteBeingUpdated : null;
        foreach (var hit in found.Notes)
        {
            rows.Add(Row(noteId, hit.NoteId, hit.NoteNumber, hit.Topic, KntConst.SimilarTraceNoteType, rows.Count + 1, hit.Similarity));
            fragments[hit.NoteId] = hit.FragmentShown();
        }
        return true;
    }

    private static SuggestedRelationRowDto Row(Guid noteId, Guid otherId, int number, string topic, string typeName, int order, double weight) =>
        new()
        {
            FromId = noteId,
            ToId = otherId,
            Order = order,
            Weight = weight,
            TraceNoteTypeName = typeName,
            OtherNoteId = otherId,
            OtherNoteNumber = number,
            OtherNoteTopic = topic
        };

    private static List<SuggestedRelationDto> Lines(Guid noteId, List<SuggestedRelationRowDto> rows, Dictionary<Guid, string> fragments)
    {
        var lines = RelationSuggestionRules.Lines(noteId, rows);
        foreach (var line in lines)
            line.Fragment = fragments.GetValueOrDefault(line.NoteId);
        return lines;
    }
}
