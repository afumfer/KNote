using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Interfaces;
using Microsoft.Extensions.Logging;

namespace KNote.Service.Core;

/// <summary>
/// A run of the suggested relations (KNote Atlas, stage 3b, B3-B8, B13, B25), what the job «Suggested relations» does through the command
/// Relations.MaintainAsync:
/// <list type="number">
/// <item>The types of KNote (@Mentions, @Similar, @Dismissed), created the first time.</item>
/// <item>The notes that can be suggested: the people's (out the system notes and KNote's: summaries, translations).</item>
/// <item>The semantic index of the repository's model, from the vectors kept (KntSemanticIndexCache: without its generator); without an
/// index, only the mentions. Another index than the one of the @Similar kept: they are all deleted and the rotation starts again.</item>
/// <item>The notes of the run: in the first pass, the next ones by their number, up to its limit; then the ones changed since the mark (the
/// history and the index, the oldest first) and RotationNotes of the rotation (B7).</item>
/// <item>For each note, its mentions and its similar notes, without the pairs with a relation of a person or dismissed (B13), compared with
/// the ones kept (RelationSuggestionRules.Diff) and written only if they change (ReplaceSuggestedAsync, never noted: B14).</item>
/// <item>It stops between notes when it is asked to (it yields to a person), keeping what it did, and keeps where it is
/// (AI_RELATIONS_STATE).</item>
/// </list>
/// </summary>
internal static class KntRelationsMaintainer
{
    private const string BypassReason = "the types of the suggested relations (RelationsMaintenance)";

    // What every note of a run needs.
    private sealed record Context(Guid MentionsId, Guid SimilarId, ISet<Guid> EligibleIds, IReadOnlyDictionary<int, Guid> EligibleByNumber,
        KntSemanticIndexCache.Snapshot Snapshot, string CitationMark);

    public static async Task<Result<RelationsProgressDto>> RunAsync(IKntService service, RelationsMaintainRequest request)
    {
        var result = new Result<RelationsProgressDto>();
        var progress = new RelationsProgressDto();
        result.Entity = progress;
        var cancel = request.CancellationToken;
        var maxNotes = Math.Max(1, request.MaxNotes);
        var runStarted = DateTime.Now;

        // B1: the types of KNote, created the first time (as @DerivedFrom).
        var mentionsId = await KntSystemNotes.EnsureTraceNoteTypeAsync(service, KntConst.MentionsTraceNoteType,
            "Mentions: the note cites the other one (suggested by KNote).", BypassReason, result);
        var similarId = await KntSystemNotes.EnsureTraceNoteTypeAsync(service, KntConst.SimilarTraceNoteType,
            "Similar: notes with a similar content (suggested by KNote).", BypassReason, result);
        var dismissedId = await KntSystemNotes.EnsureTraceNoteTypeAsync(service, KntConst.DismissedTraceNoteType,
            "Dismissed: a suggestion of KNote a person dismissed.", BypassReason, result);
        if (!result.IsValid || mentionsId == Guid.Empty || similarId == Guid.Empty || dismissedId == Guid.Empty)
        {
            if (result.IsValid)
                result.AddErrorMessage("The types of the suggested relations could not be created.");
            return result;
        }

        // B3, B5: only between the people's notes.
        var eligible = await EligibleNotesAsync(service, result);
        if (eligible == null)
            return result;
        var eligibleIds = eligible.Select(n => n.NoteId).ToHashSet();
        var eligibleByNumber = eligible.GroupBy(n => n.NoteNumber).ToDictionary(g => g.Key, g => g.First().NoteId);
        var numbers = eligible.ToDictionary(n => n.NoteId, n => n.NoteNumber);

        // B7: another index, the @Similar kept made again from the start.
        var state = await KntRelationsState.ReadAsync(service);
        var resModels = await service.SystemValues.GetRepositoryAiModelsAsync();
        var indexKey = resModels.IsValid ? resModels.Entity?.GetIndexKey() : null;
        if (state.IndexKey != indexKey)
        {
            if (state.IndexKey != null)
            {
                var resDeleted = await service.Repository.TraceNotes.DeleteAllOfTypeAsync(similarId);
                if (!resDeleted.IsValid)
                {
                    result.AddListErrorMessage(resDeleted.ListErrorMessage);
                    return result;
                }
                progress.IndexChanged = true;
                progress.SimilarRemoved += resDeleted.Entity;
            }
            state = new RelationsStateDto { IndexKey = indexKey };
        }

        // Another mark of the citations (NOTE_CITATION_MARK): the @Mentions kept were cited with the old one. Removed now and made again
        // in a first pass (the @Similar kept stay). A state from before the mark is of "#".
        var citationMark = await KntCitationMark.ReadAsync(service);
        if (NoteCitationLinker.NormalizeMark(state.CitationMark) != citationMark)
        {
            if (state.CitationMark != null || citationMark != NoteCitationLinker.DefaultMark)
            {
                var resDeleted = await service.Repository.TraceNotes.DeleteAllOfTypeAsync(mentionsId);
                if (!resDeleted.IsValid)
                {
                    result.AddListErrorMessage(resDeleted.ListErrorMessage);
                    return result;
                }
                progress.MentionsRemoved += resDeleted.Entity;
                state = new RelationsStateDto { IndexKey = state.IndexKey };
            }
            state.CitationMark = citationMark;
        }

        try
        {
            // B6: the vectors kept, without the embeddings generator.
            KntSemanticIndexCache.Snapshot snapshot = null;
            if (indexKey != null)
            {
                var resWatermark = await service.Repository.SemanticIndex.GetIndexWatermarkAsync(indexKey);
                if (resWatermark.IsValid && resWatermark.Entity.Count > 0)
                    snapshot = await KntSemanticIndexCache.For(service.RepositoryRef?.ConnectionString ?? "", indexKey)
                        .GetAsync(service.Repository.SemanticIndex, indexKey, cancel);
            }
            progress.WithoutIndex = snapshot == null;
            var context = new Context(mentionsId, similarId, eligibleIds, eligibleByNumber, snapshot, citationMark);

            // B7: the notes of this run.
            var firstPass = !state.FirstPassDone;
            var order = eligible.Select(n => (n.NoteId, n.NoteNumber)).ToList();
            var changed = new List<(Guid NoteId, DateTime ChangedAt)>();
            var takenChanged = new List<(Guid NoteId, DateTime ChangedAt)>();
            int rotationCount;
            if (firstPass)
            {
                state.FirstPassStarted ??= runStarted;
                rotationCount = maxNotes;
            }
            else
            {
                var since = state.ChangesSeenUntil ?? RelationSuggestionRules.MarkFrom(runStarted);
                changed = await ChangedNotesAsync(service, since, indexKey, eligibleIds);
                rotationCount = Math.Min(RelationSuggestionRules.RotationNotes, maxNotes / 4);
                takenChanged = changed.Take(maxNotes - rotationCount).ToList();
                progress.MoreChanged = changed.Count > takenChanged.Count;
            }
            var rotation = RelationSuggestionRules.Rotation(order, state.Cursor, rotationCount,
                takenChanged.Select(c => c.NoteId).ToHashSet());

            var work = takenChanged.Select(c => c.NoteId).Concat(rotation.Notes.Select(n => n.NoteId)).ToList();
            progress.NotesTotal = work.Count;
            request.Progress?.Report(progress);

            var changedDone = 0;
            var rotationDone = 0;
            for (var i = 0; i < work.Count; i++)
            {
                if (cancel.IsCancellationRequested)
                {
                    progress.Stopped = true;
                    break;
                }
                try
                {
                    await DoNoteAsync(service, work[i], context, progress);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    progress.Errors++;
                    progress.LastError = numbers.TryGetValue(work[i], out var number) ? $"#{number}: {ex.Message}" : ex.Message;
                    service.Logger?.LogWarning(ex, "Suggested relations: note {noteId} failed.", work[i]);
                }
                progress.NotesDone++;
                if (i < takenChanged.Count)
                    changedDone++;
                else
                    rotationDone++;
                request.Progress?.Report(progress);
            }

            // B25: the mark; the cursor of the rotation, up to the last note it did.
            if (!firstPass)
                state.ChangesSeenUntil = RelationSuggestionRules.NextMark(state.ChangesSeenUntil, runStarted,
                    changed.Select(c => c.ChangedAt).ToList(), changedDone);
            if (rotationDone == rotation.Notes.Count)
            {
                state.Cursor = rotation.Cursor;
                if (firstPass && (rotation.Completed || order.Count == 0))
                {
                    state.FirstPassDone = true;
                    state.ChangesSeenUntil = RelationSuggestionRules.MarkFrom(state.FirstPassStarted ?? runStarted);
                    state.FirstPassStarted = null;
                }
            }
            else if (rotationDone > 0)
                state.Cursor = rotation.Notes[rotationDone - 1].Number;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            progress.Stopped = true;
        }

        var resState = await KntRelationsState.WriteAsync(service, state);
        if (!resState.IsValid)
            result.AddListErrorMessage(resState.ListErrorMessage);

        progress.Finished = state.FirstPassDone && !progress.Stopped && !progress.MoreChanged;
        progress.Message = RelationSuggestionRules.Line(progress);
        return result;
    }

    /// <summary>B3, B5: the notes that can be suggested: the people's (out the system notes and KNote's: summaries, translations). Null with
    /// the reason in result.</summary>
    internal static async Task<List<NoteClassificationDto>> EligibleNotesAsync(IKntService service, ResultBase result)
    {
        var noise = await KntNoisePolicy.LoadContextAsync(service);
        var resNotes = await service.Repository.Notes.GetClassificationsAsync();
        if (!resNotes.IsValid)
        {
            result.AddListErrorMessage(resNotes.ListErrorMessage);
            return null;
        }
        return (resNotes.Entity ?? new())
            .Where(n => !(n.NoteTypeId is Guid typeId && noise.KNoteNoteTypeIds.Contains(typeId)) && !noise.KNoteFolderIds.Contains(n.FolderId))
            .ToList();
    }

    /// <summary>B3: the mentions of a note from what a person writes in it (its topic, its text and its tasks), to the eligible notes, without
    /// the pairs excluded (B13).</summary>
    internal static List<RelationSuggestionRules.Suggestion> Mentions(NoteDto note, IEnumerable<NoteTaskDto> tasks,
        IReadOnlyDictionary<int, Guid> eligibleByNumber, ISet<Guid> excluded, string citationMark)
    {
        var isHtml = string.Equals(note.GetContentTypeExt().ForDescription, "html", StringComparison.OrdinalIgnoreCase);
        var cited = RelationSuggestionRules.CitedNumbers(note.Topic, note.Description, isHtml, (tasks ?? Enumerable.Empty<NoteTaskDto>())
            .Select(t => t.Description), citationMark);
        return RelationSuggestionRules.Mentions(note.NoteId, cited, eligibleByNumber, excluded.Contains);
    }

    /// <summary>B7: the people's notes changed since a time (their history or their index), each with its last change, the oldest first.</summary>
    private static async Task<List<(Guid NoteId, DateTime ChangedAt)>> ChangedNotesAsync(IKntService service, DateTime since, string indexKey,
        ISet<Guid> eligibleIds)
    {
        var changedAt = new Dictionary<Guid, DateTime>();
        void Add(Guid noteId, DateTime at)
        {
            if (at < since || !eligibleIds.Contains(noteId))
                return;
            if (!changedAt.TryGetValue(noteId, out var last) || at > last)
                changedAt[noteId] = at;
        }

        var resHistory = await service.Repository.History.GetNotesChangedBetweenAsync(since, null);
        if (!resHistory.IsValid)
            throw new KntServiceException(string.Join(" ", resHistory.ListErrorMessage));
        foreach (var row in resHistory.Entity ?? new())
            Add(row.EntityId, row.LastDateTime);

        if (indexKey != null)
        {
            var resIndexed = await service.Repository.SemanticIndex.GetNotesIndexedSinceAsync(indexKey, since);
            if (!resIndexed.IsValid)
                throw new KntServiceException(string.Join(" ", resIndexed.ListErrorMessage));
            foreach (var row in resIndexed.Entity ?? new())
                Add(row.NoteId, row.IndexedDateTime);
        }

        return changedAt.OrderBy(c => c.Value).ThenBy(c => c.Key).Select(c => (c.Key, c.Value)).ToList();
    }

    /// <summary>The suggestions of a note calculated again and, if they change, written (B3, B5, B13).</summary>
    private static async Task DoNoteAsync(IKntService service, Guid noteId, Context context, RelationsProgressDto progress)
    {
        var note = (await service.Repository.Notes.GetAsync(noteId)).Entity;
        // Deleted during the run: its relations went with it.
        if (note == null)
            return;

        var tasks = Check(await service.Repository.Notes.GetNoteTasksAsync(noteId));
        var outgoing = Check(await service.Repository.TraceNotes.GetAllByFromIdAsync(noteId));
        var incoming = Check(await service.Repository.TraceNotes.GetAllByToIdAsync(noteId));

        // B13: a pair with a relation of a person (any type and direction), @DerivedFrom or dismissed is never suggested.
        bool Suggested(TraceNoteDto t) => t.TraceNoteTypeId == context.MentionsId || t.TraceNoteTypeId == context.SimilarId;
        var excluded = outgoing.Where(t => !Suggested(t)).Select(t => t.ToId)
            .Concat(incoming.Where(t => !Suggested(t)).Select(t => t.FromId))
            .ToHashSet();

        var mentions = Mentions(note, tasks, context.EligibleByNumber, excluded, context.CitationMark);
        var (mentionsAdded, mentionsRemoved) = await ReplaceAsync(service, noteId, context.MentionsId,
            outgoing.Where(t => t.TraceNoteTypeId == context.MentionsId), mentions);
        progress.MentionsAdded += mentionsAdded;
        progress.MentionsRemoved += mentionsRemoved;

        // Without its vectors (not indexed yet) the @Similar kept stay: they are made when it is indexed (a change of the index).
        if (context.Snapshot != null && context.Snapshot.Notes.TryGetValue(noteId, out var noteChunks))
        {
            var matches = SemanticSearchRules.RankSimilar(noteChunks, context.Snapshot.Chunks, SemanticSearchRules.MinSimilarNotes,
                id => context.EligibleIds.Contains(id) && !excluded.Contains(id));
            var (similarAdded, similarRemoved) = await ReplaceAsync(service, noteId, context.SimilarId,
                outgoing.Where(t => t.TraceNoteTypeId == context.SimilarId), RelationSuggestionRules.Similar(matches));
            progress.SimilarAdded += similarAdded;
            progress.SimilarRemoved += similarRemoved;
        }
    }

    private static async Task<(int Added, int Removed)> ReplaceAsync(IKntService service, Guid noteId, Guid typeId, IEnumerable<TraceNoteDto> kept,
        List<RelationSuggestionRules.Suggestion> fresh)
    {
        var diff = RelationSuggestionRules.Diff(kept.ToList(), fresh);
        if (!diff.Changed)
            return (0, 0);
        Check(await service.Repository.TraceNotes.ReplaceSuggestedAsync(noteId, typeId, fresh
            .Select(s => new TraceNoteDto { FromId = noteId, ToId = s.ToId, Order = s.Order, Weight = s.Weight, TraceNoteTypeId = typeId })
            .ToList()));
        return (diff.Added, diff.Removed);
    }

    private static T Check<T>(Result<T> result)
    {
        if (!result.IsValid)
            throw new KntServiceException(string.Join(" ", result.ListErrorMessage));
        return result.Entity;
    }

    private static void Check(Result result)
    {
        if (!result.IsValid)
            throw new KntServiceException(string.Join(" ", result.ListErrorMessage));
    }
}
