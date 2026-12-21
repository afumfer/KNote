using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The suggested relations of KNote Atlas (stage 3b, B3-B8, B25), without the database: which notes a note cites (@Mentions) and how they
/// are kept, the similar notes kept (@Similar), whether what is kept has to change, which notes each run of the job does (the changed ones
/// and the rotation) and up to when the changes were seen.
/// </summary>
public static class RelationSuggestionRules
{
    // B3: a note that lists many others (an index) keeps at most these.
    public const int MaxMentions = 200;
    // B7: the notes of each run (the job's MaxItems) and, of them, the ones of the rotation.
    public const int DefaultMaxNotes = 100;
    public const int RotationNotes = 25;
    // B25: the changes are looked at again from this before the mark (as the cache of the vectors: IndexedDateTime is when the note was read).
    public static readonly TimeSpan ChangesMargin = TimeSpan.FromMinutes(5);

    /// <summary>A relation suggested from a note to another one: its place and its weight (times cited, or the similarity).</summary>
    public readonly record struct Suggestion(Guid ToId, int Order, double Weight);

    /// <summary>A number of a note cited, how many times, in the order of its first citation.</summary>
    public readonly record struct Cited(int Number, int Times);

    private static readonly Regex InlineCode = new(@"`[^`\r\n]*`", RegexOptions.Compiled);

    /// <summary>
    /// B3: the notes a note cites with #123 (with the repository's mark: KN#123) in what a person writes in it: its topic, its text
    /// (Markdown without its code and its links; HTML only in its text, not in its tags, links or code, as NoteCitationLinker links them)
    /// and the descriptions of its tasks. Each number once, in the order of its first citation, with how many times it is cited.
    /// </summary>
    public static List<Cited> CitedNumbers(string topic, string description, bool isHtml, IEnumerable<string> taskDescriptions,
        string mark = NoteCitationLinker.DefaultMark)
    {
        var numbers = new List<int>();
        numbers.AddRange(NoteCitationLinker.Citations(topic, mark));
        numbers.AddRange(isHtml ? NoteCitationLinker.CitationsInHtml(description, mark) : NoteCitationLinker.Citations(WithoutCode(description), mark));
        foreach (var task in taskDescriptions ?? Enumerable.Empty<string>())
            numbers.AddRange(NoteCitationLinker.Citations(WithoutCode(task), mark));

        var cited = new List<Cited>();
        var index = new Dictionary<int, int>();
        foreach (var number in numbers)
        {
            if (index.TryGetValue(number, out var i))
                cited[i] = cited[i] with { Times = cited[i].Times + 1 };
            else
            {
                index[number] = cited.Count;
                cited.Add(new Cited(number, 1));
            }
        }
        return cited;
    }

    /// <summary>A Markdown text without its code blocks and its inline code: a #123 of an example is not a citation.</summary>
    public static string WithoutCode(string markdown)
    {
        if (string.IsNullOrEmpty(markdown) || !markdown.Contains('#'))
            return markdown;
        var lines = NoteTextCleaner.NormalizeLineEnds(markdown).Split('\n');
        var kept = new List<string>(lines.Length);
        var inCode = false;
        foreach (var line in lines)
        {
            if (NoteTextCleaner.IsFence(line))
            {
                inCode = !inCode;
                continue;
            }
            if (!inCode)
                kept.Add(InlineCode.Replace(line, ""));
        }
        return string.Join("\n", kept);
    }

    /// <summary>
    /// B3: the @Mentions of a note from its citations: only to the notes that can be suggested (eligible: of the people, existing; never the
    /// note itself) and not in a pair excluded (a relation of a person or dismissed, B13), at most MaxMentions. Order: of the first citation;
    /// weight: the times it is cited.
    /// </summary>
    public static List<Suggestion> Mentions(Guid noteId, IEnumerable<Cited> cited, IReadOnlyDictionary<int, Guid> eligibleByNumber,
        Func<Guid, bool> excluded = null)
    {
        var mentions = new List<Suggestion>();
        foreach (var citation in cited ?? Enumerable.Empty<Cited>())
        {
            if (mentions.Count >= MaxMentions)
                break;
            if (eligibleByNumber == null || !eligibleByNumber.TryGetValue(citation.Number, out var toId) || toId == noteId)
                continue;
            if (excluded != null && excluded(toId))
                continue;
            mentions.Add(new Suggestion(toId, mentions.Count + 1, citation.Times));
        }
        return mentions;
    }

    /// <summary>B5: the @Similar of a note from its similar notes (already ranked, from MinSimilarNotes, without the excluded ones): the first
    /// MaxSavedSimilarNotes, with their similarity (3 decimals: the same similarity gives the same weight) as weight and their place as order.</summary>
    public static List<Suggestion> Similar(IEnumerable<SemanticSearchRules.NoteMatch> matches) =>
        (matches ?? Enumerable.Empty<SemanticSearchRules.NoteMatch>())
            .Take(SemanticSearchRules.MaxSavedSimilarNotes)
            .Select((m, i) => new Suggestion(m.NoteId, i + 1, Math.Round(m.Similarity, 3)))
            .ToList();

    /// <summary>What changes from the suggestions kept of a note (of a kind) to the new ones: the ones added and the ones removed; with both
    /// at 0 and the same order and weights, nothing is written.</summary>
    public static (int Added, int Removed, bool Changed) Diff(IEnumerable<TraceNoteDto> kept, IReadOnlyList<Suggestion> fresh)
    {
        var old = (kept ?? Enumerable.Empty<TraceNoteDto>()).GroupBy(t => t.ToId).ToDictionary(g => g.Key, g => g.First());
        var now = (fresh ?? Array.Empty<Suggestion>()).GroupBy(s => s.ToId).ToDictionary(g => g.Key, g => g.First());
        var added = now.Keys.Count(id => !old.ContainsKey(id));
        var removed = old.Keys.Count(id => !now.ContainsKey(id));
        var changed = added > 0 || removed > 0
            || (kept ?? Enumerable.Empty<TraceNoteDto>()).Count() != old.Count
            || now.Any(n => old[n.Key].Order != n.Value.Order || Math.Abs(old[n.Key].Weight - n.Value.Weight) > 0.0005);
        return (added, removed, changed);
    }

    /// <summary>
    /// B7: the notes of the rotation, after the cursor (the number of the last note it went through) by their number, going back to the
    /// first one after the last, as many as count, skipping the ones already done in this run (the cursor moves past them too). Cursor:
    /// the number of the last note it went through; Completed: it went through the last note (the first pass is done).
    /// </summary>
    public static (List<(Guid NoteId, int Number)> Notes, int Cursor, bool Completed) Rotation(IEnumerable<(Guid NoteId, int Number)> notes,
        int cursor, int count, ISet<Guid> skip = null)
    {
        var ordered = (notes ?? Enumerable.Empty<(Guid NoteId, int Number)>()).OrderBy(n => n.Number).ToList();
        var taken = new List<(Guid NoteId, int Number)>();
        if (count <= 0 || ordered.Count == 0)
            return (taken, cursor, false);

        var start = ordered.FindIndex(n => n.Number > cursor);
        if (start < 0)
            start = 0;
        var completed = false;
        for (var i = 0; i < ordered.Count && taken.Count < count; i++)
        {
            var note = ordered[(start + i) % ordered.Count];
            cursor = note.Number;
            if (skip == null || !skip.Contains(note.NoteId))
                taken.Add(note);
            if ((start + i) % ordered.Count == ordered.Count - 1)
                completed = true;
        }
        return (taken, cursor, completed);
    }

    /// <summary>B25: the mark from when a run began (or the first pass): ChangesMargin before it.</summary>
    public static DateTime MarkFrom(DateTime started) => started - ChangesMargin;

    /// <summary>
    /// B25: the new mark after a run (the changes are looked at from it, equal or later): ChangesMargin before the run began if it did
    /// every changed note (oldest first); when the last one it did changed if it stopped before (its limit, yielding), without the margin,
    /// so that the next run always goes on after it; without doing any, the same mark.
    /// </summary>
    public static DateTime? NextMark(DateTime? mark, DateTime runStarted, IReadOnlyList<DateTime> changedAt, int done)
    {
        changedAt ??= Array.Empty<DateTime>();
        if (done >= changedAt.Count)
            return MarkFrom(runStarted);
        return done <= 0 ? mark : changedAt[done - 1];
    }

    /// <summary>
    /// B9: whether the suggestions kept of a note may be out of date (pending), so the group calculates them at the moment: the job has not
    /// gone through it yet (none of its state; in its first pass, a number after the cursor), it changed after the mark (lastChange: its last
    /// row of the history or its last indexing; in the first pass, since it began), the similar notes kept are of another index or the
    /// mentions kept of another mark of the citations (citationMark, the repository's; a state from before the mark is of "#").
    /// </summary>
    public static bool IsPending(RelationsStateDto state, int noteNumber, DateTime? lastChange, string indexKey,
        string citationMark = NoteCitationLinker.DefaultMark)
    {
        if (state == null || state.IndexKey != indexKey
            || NoteCitationLinker.NormalizeMark(state.CitationMark) != NoteCitationLinker.NormalizeMark(citationMark))
            return true;
        if (!state.FirstPassDone)
            return noteNumber > state.Cursor
                || lastChange != null && (state.FirstPassStarted == null || lastChange >= MarkFrom(state.FirstPassStarted.Value));
        return lastChange != null && (state.ChangesSeenUntil == null || lastChange >= state.ChangesSeenUntil);
    }

    /// <summary>
    /// B10: the lines of the group «Suggested by KNote» from the suggestions of a note (in both directions): one for each other note, with
    /// its two kinds. First the similar ones, the most similar first; then the ones only mentioned, the ones this note cites in the order
    /// of their first citation, then the ones that cite it, by their number.
    /// </summary>
    public static List<SuggestedRelationDto> Lines(Guid noteId, IEnumerable<SuggestedRelationRowDto> rows)
    {
        var lines = new Dictionary<Guid, SuggestedRelationDto>();
        var citesOrder = new Dictionary<Guid, int>();
        var timesOut = new Dictionary<Guid, int>();
        var timesIn = new Dictionary<Guid, int>();
        foreach (var row in rows ?? Enumerable.Empty<SuggestedRelationRowDto>())
        {
            if (row == null || row.OtherNoteId == noteId)
                continue;
            if (!lines.TryGetValue(row.OtherNoteId, out var line))
                lines[row.OtherNoteId] = line = new SuggestedRelationDto
                {
                    NoteId = row.OtherNoteId,
                    NoteNumber = row.OtherNoteNumber,
                    Topic = row.OtherNoteTopic
                };
            var outgoing = row.FromId == noteId;
            if (row.TraceNoteTypeName == KntConst.MentionsTraceNoteType)
            {
                var times = Math.Max(1, (int)Math.Round(row.Weight));
                if (outgoing)
                {
                    line.Cites = true;
                    timesOut[row.OtherNoteId] = times;
                    citesOrder[row.OtherNoteId] = row.Order;
                }
                else
                {
                    line.CitedBy = true;
                    timesIn[row.OtherNoteId] = times;
                }
            }
            else if (row.TraceNoteTypeName == KntConst.SimilarTraceNoteType)
                line.Similarity = Math.Max(line.Similarity ?? 0, row.Weight);
        }

        foreach (var line in lines.Values)
            line.Times = timesOut.TryGetValue(line.NoteId, out var times) ? times : timesIn.TryGetValue(line.NoteId, out times) ? times : 0;

        return lines.Values
            .OrderBy(l => l.Similarity.HasValue ? 0 : 1)
            .ThenByDescending(l => l.Similarity ?? 0)
            .ThenBy(l => l.Cites ? 0 : 1)
            .ThenBy(l => citesOrder.TryGetValue(l.NoteId, out var order) ? order : int.MaxValue)
            .ThenBy(l => l.NoteNumber)
            .ToList();
    }

    /// <summary>B11: the direction of the relation of a person that confirms a line: from the note that cites to the cited one; a similar
    /// one, from the note seen.</summary>
    public static bool ConfirmOutgoing(SuggestedRelationDto line) => line == null || line.Cites || !line.CitedBy;

    /// <summary>B10: the kinds of a line: «Mentions ×2 · Similar 0.91».</summary>
    public static string KindText(SuggestedRelationDto line)
    {
        var parts = new List<string>();
        if (line?.Cites == true || line?.CitedBy == true)
            parts.Add(line.Times > 1 ? string.Format(KntTexts.RelationSuggestion_MentionsTimes, line.Times) : KntTexts.RelationSuggestion_Mentions);
        if (line?.Similarity is double value)
            parts.Add(string.Format(KntTexts.RelationSuggestion_Similar, value.ToString("0.00", CultureInfo.InvariantCulture)));
        return string.Join(" · ", parts);
    }

    /// <summary>B10: the direction of the mentions of a line (nothing for a similar one: it is so both ways).</summary>
    public static string DirectionText(SuggestedRelationDto line) => line switch
    {
        { Cites: true, CitedBy: true } => KntTexts.RelationSuggestion_TheyCiteEachOther,
        { Cites: true } => KntTexts.RelationSuggestion_ThisNoteCitesIt,
        { CitedBy: true } => KntTexts.RelationSuggestion_ItCitesThisNote,
        _ => ""
    };

    /// <summary>B11: what was suggested, for the history of a suggestion confirmed: «Mentions · Similar 0.87».</summary>
    public static string SuggestedText(bool mentions, double? similarity, int times = 1)
    {
        var parts = new List<string>();
        if (mentions)
            parts.Add(times > 1 ? $"Mentions ×{times}" : "Mentions");
        if (similarity is double value)
            parts.Add("Similar " + value.ToString("0.00", CultureInfo.InvariantCulture));
        return string.Join(" · ", parts);
    }

    /// <summary>The line of a run of the job (the panel and the history): «120 notes · Similar +34 −12 · Mentions +5 −1».</summary>
    public static string Line(RelationsProgressDto progress)
    {
        if (progress == null)
            return "";
        var parts = new List<string> { progress.NotesDone == 1 ? KntTexts.RelationSuggestion_NotesOne : string.Format(KntTexts.RelationSuggestion_NotesMany, progress.NotesDone) };
        if (progress.SimilarAdded > 0 || progress.SimilarRemoved > 0)
            parts.Add(string.Format(KntTexts.RelationSuggestion_SimilarChanges, progress.SimilarAdded, progress.SimilarRemoved));
        if (progress.MentionsAdded > 0 || progress.MentionsRemoved > 0)
            parts.Add(string.Format(KntTexts.RelationSuggestion_MentionsChanges, progress.MentionsAdded, progress.MentionsRemoved));
        if (progress.IndexChanged)
            parts.Add(KntTexts.RelationSuggestion_IndexChanged);
        if (progress.WithoutIndex)
            parts.Add(KntTexts.RelationSuggestion_WithoutIndex);
        if (progress.Errors > 0)
            parts.Add(progress.Errors == 1 ? string.Format(KntTexts.RelationSuggestion_FailedOne, progress.LastError)
                : string.Format(KntTexts.RelationSuggestion_FailedMany, progress.Errors, progress.LastError));
        return string.Join(" · ", parts);
    }
}
