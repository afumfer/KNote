using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Resources;

namespace KNote.Service.Core;

/// <summary>
/// The candidates of the knowledge base (KNote Atlas, stage 5, K9-K13): the ones found in the notes, without the AI (KnowledgeCandidateRules),
/// and the ones people proposed, in AI/AI_KNOWLEDGE_CANDIDATES; what was dismissed, in AI/AI_KNOWLEDGE_DISMISSED (both protected from the
/// generic commands, never noted). The job and the people write them at the same time: every change is a conditional update, read again if
/// somebody wrote meanwhile.
/// </summary>
public static class KntKnowledgeCandidates
{
    // The notes read in each query of a detection.
    public const int PageSize = 200;

    /// <summary>What a detection found, before leaving out what has a card or was dismissed (it can change while the notes are read).</summary>
    public sealed record Detection(List<KnowledgeCandidateRules.Note> Notes, List<KnowledgeCandidateRules.Found> Found, double Seconds);

    public static async Task<KnowledgeCandidatesDto> ReadAsync(IKntService service) =>
        Candidates(await KntAiValues.ReadAsync(service, KntConst.AiKnowledgeCandidatesKey));

    public static async Task<KnowledgeDismissedDto> ReadDismissedAsync(IKntService service) =>
        Dismissed(await KntAiValues.ReadAsync(service, KntConst.AiKnowledgeDismissedKey));

    /// <summary>
    /// Reads the people's notes the noise policy leaves in, by pages, and finds the subjects with enough notes (K10, K11). Nothing is
    /// written. Null: an error, in result; canceled, OperationCanceledException.
    /// </summary>
    public static async Task<Detection> DetectAsync(IKntService service, ResultBase result, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var classifications = await service.Repository.Notes.GetClassificationsAsync().ConfigureAwait(false);
        if (!Valid(classifications, result))
            return null;
        var folders = await service.Repository.Folders.GetAllAsync().ConfigureAwait(false);
        if (!Valid(folders, result))
            return null;
        var context = await KntNoisePolicy.LoadContextAsync(service).ConfigureAwait(false);
        var policy = context.Clean(await KntNoisePolicy.ReadAsync(service).ConfigureAwait(false));
        var inside = classifications.Entity
            .Where(n => !NoiseRules.IsOut(NoiseRules.Classify(n, policy, context.KNoteNoteTypeIds, context.KNoteFolderIds)))
            .OrderBy(n => n.NoteNumber).ToList();
        var glossary = await KntGlossaryProposals.TermsAsync(service).ConfigureAwait(false);

        var parents = folders.Entity.ToDictionary(f => f.FolderId, f => f.ParentId);
        var branches = parents.Keys.ToDictionary(id => id, id => KnowledgeCandidateRules.Branch(id, parents));
        var notes = new List<KnowledgeCandidateRules.Note>(inside.Count);
        var terms = glossary.ToDictionary(t => t, _ => new List<int>());
        var names = new KnowledgeNameCounter();
        foreach (var page in inside.Chunk(PageSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var texts = await service.Repository.Notes.GetNoteTextsAsync(page.Select(n => n.NoteId).ToList()).ConfigureAwait(false);
            if (!Valid(texts, result))
                return null;
            var byId = texts.Entity.ToDictionary(t => t.NoteId);
            var read = new List<(int, string)>();
            foreach (var note in page)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!byId.TryGetValue(note.NoteId, out var text))
                    continue; // deleted meanwhile
                var index = notes.Count;
                notes.Add(new KnowledgeCandidateRules.Note(note.NoteId, note.NoteNumber, text.Topic, note.FolderId,
                    branches.TryGetValue(note.FolderId, out var branch) ? branch : note.FolderId));
                var clean = KntNoteSelection.ReadingText(service, text.ContentType, text.Description);
                names.Add(index, clean);
                read.Add((index, text.Topic + "\n" + clean));
            }
            foreach (var (term, keys) in GlossaryTable.KeysPerTerm(glossary, read))
                terms[term].AddRange(keys);
            // Between pages, whoever waits for the processor goes first.
            await Task.Yield();
        }

        var found = KnowledgeCandidateRules.Terms(terms.Select(t => (t.Key, (IReadOnlyCollection<int>)t.Value)), notes);
        found.AddRange(KnowledgeCandidateRules.Names(names, glossary, notes));
        var groups = await GroupsAsync(service, notes, result).ConfigureAwait(false);
        if (groups == null)
            return null;
        found.AddRange(groups);
        return new Detection(notes, found, watch.Elapsed.TotalSeconds);
    }

    /// <summary>
    /// What was found kept in place of the last detection (K9): the ones people proposed stay; the cards and what was dismissed are read
    /// now. How many there are and how many were not there before; null, an error in result.
    /// </summary>
    public static async Task<KnowledgeDetectionDto> KeepAsync(IKntService service, Detection detection, DateTime date, ResultBase result)
    {
        KnowledgeDetectionDto done = null;
        var written = await KntAiValues.UpdateAsync(service, KntConst.AiKnowledgeCandidatesKey, Candidates, async stored =>
        {
            var cards = await KntKnowledgeNotes.GetCardsAsync(service, result).ConfigureAwait(false);
            if (!result.IsValid)
                return false;
            var dismissed = await ReadDismissedAsync(service).ConfigureAwait(false);
            var proposed = stored.Candidates.Where(KnowledgeCandidateRules.IsProposed).ToList();
            var before = stored.Candidates.Select(c => c.Key).ToHashSet();
            var candidates = KnowledgeCandidateRules.Candidates(detection.Found, detection.Notes, cards, dismissed.Items, proposed);
            stored.DetectedDate = date;
            stored.Seconds = Math.Round(detection.Seconds, 1);
            stored.NotesRead = detection.Notes.Count;
            stored.Candidates = proposed.Concat(candidates).ToList();
            done = new KnowledgeDetectionDto
            {
                Ran = true, Candidates = stored.Candidates.Count, New = candidates.Count(c => !before.Contains(c.Key)),
                NotesRead = stored.NotesRead, Seconds = stored.Seconds
            };
            return true;
        }).ConfigureAwait(false);
        if (!result.IsValid)
            return null;
        if (!written)
            result.AddErrorMessage(KntKnowledgeCandidateTexts.Busy);
        return written ? done : null;
    }

    /// <summary>A candidate a person proposed added, in place of the one of its name if there is one. Whether it was written.</summary>
    public static Task<bool> AddProposalAsync(IKntService service, KnowledgeCandidateDto candidate) =>
        KntAiValues.UpdateAsync(service, KntConst.AiKnowledgeCandidatesKey, Candidates, stored =>
        {
            stored.Candidates.RemoveAll(c => c.Key == candidate.Key);
            stored.Candidates.Insert(0, candidate);
            return Task.FromResult(true);
        });

    /// <summary>The candidates of these keys out of the list (accepted, dismissed, or with a card now). Whether there is nothing left to do.</summary>
    public static async Task<bool> RemoveAsync(IKntService service, params string[] keys)
    {
        var none = false;
        return await KntAiValues.UpdateAsync(service, KntConst.AiKnowledgeCandidatesKey, Candidates, stored =>
        {
            none = stored.Candidates.RemoveAll(c => keys.Contains(c.Key)) == 0;
            return Task.FromResult(!none);
        }).ConfigureAwait(false) || none;
    }

    /// <summary>A candidate kept as dismissed (K12). Whether it was written.</summary>
    public static Task<bool> AddDismissedAsync(IKntService service, KnowledgeCandidateDto candidate, DateTime date) =>
        KntAiValues.UpdateAsync(service, KntConst.AiKnowledgeDismissedKey, Dismissed, stored =>
        {
            stored.Items = KnowledgeCandidateRules.Dismiss(stored, candidate, date).Items;
            return Task.FromResult(true);
        });

    // K10 c: the similar notes saved by «Suggested relations» (without them, no groups) and the ones a person related.
    private static async Task<List<KnowledgeCandidateRules.Found>> GroupsAsync(IKntService service, List<KnowledgeCandidateRules.Note> notes, ResultBase result)
    {
        var types = await service.Repository.TraceNoteTypes.GetAllAsync().ConfigureAwait(false);
        if (!Valid(types, result))
            return null;
        if (types.Entity.FirstOrDefault(t => t.Name == KntConst.SimilarTraceNoteType) is not { } similar)
            return new List<KnowledgeCandidateRules.Found>();
        var pairs = await service.Repository.TraceNotes.GetLinkedPairsAsync(similar.TraceNoteTypeId, KnowledgeCandidateRules.MinSimilarity,
            types.Entity.Where(t => KntConst.IsKNoteTraceNoteType(t.Name)).Select(t => t.TraceNoteTypeId).ToList()).ConfigureAwait(false);
        if (!Valid(pairs, result))
            return null;
        var indexes = notes.Select((n, i) => (n.NoteId, i)).ToDictionary(n => n.NoteId, n => n.i);
        return KnowledgeCandidateRules.Groups(pairs.Entity
            .Where(p => indexes.ContainsKey(p.FromId) && indexes.ContainsKey(p.ToId))
            .Select(p => (indexes[p.FromId], indexes[p.ToId], p.Weight)), notes);
    }

    private static bool Valid<T>(Result<List<T>> read, ResultBase result)
    {
        if (read.IsValid && read.Entity != null)
            return true;
        result.AddErrors(read);
        if (result.IsValid)
            result.AddErrorMessage(ServiceTexts.KnowledgeCandidates_TheNotesOfTheRepositoryCould);
        return false;
    }

    private static KnowledgeCandidatesDto Candidates(string json)
    {
        var candidates = KntAiValues.Deserialize<KnowledgeCandidatesDto>(json);
        candidates.Candidates = (candidates.Candidates ?? new()).Where(c => !string.IsNullOrEmpty(c?.Key)).ToList();
        return candidates;
    }

    private static KnowledgeDismissedDto Dismissed(string json)
    {
        var dismissed = KntAiValues.Deserialize<KnowledgeDismissedDto>(json);
        dismissed.Items = (dismissed.Items ?? new()).Where(d => !string.IsNullOrEmpty(d?.Key)).ToList();
        return dismissed;
    }
}

/// <summary>The texts of the candidates of the knowledge base, common to both apps.</summary>
public static class KntKnowledgeCandidateTexts
{
    public static string Required => ServiceTexts.KnowledgeCandidates_TheCandidateIsRequired;
    public static string NotThere => ServiceTexts.KnowledgeCandidates_ThatCandidateIsNoLongerIn;
    public static string Busy => ServiceTexts.KnowledgeCandidates_TheCandidatesAreBeingChangedBy;
    public static string NoUsableNotes => ServiceTexts.KnowledgeCandidates_NoneOfThoseNotesCanBe;
    public static string NotAnExtraction => ServiceTexts.KnowledgeCandidates_OnlyASavedExtractionOfKnowledge;

    public static string Proposed(string name) => string.Format(ServiceTexts.KnowledgeCandidates_IsProposedAlready, name);
}
