using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// A card of the knowledge base brought up to date by parts (KNote Atlas, stage 5, K17, K18, K19), without the AI: which of its facts and
/// contradictions stay as they are (their notes didn't change), which go to the AI to be reviewed (a note of theirs changed) and which
/// are taken out (their notes were deleted; a fact with other notes only loses the citation of the deleted one); when it is written
/// whole instead; and when it is proposed for archiving.
/// </summary>
public static class KnowledgeUpdateRules
{
    // K19: a card whose sources have not changed in these months (nor was it written or kept) is proposed for archiving.
    public const int ArchiveAfterMonths = 12;

    private static readonly Regex Bullet = new(@"^\s*(?:[-*+•]|\d+[.)])\s+", RegexOptions.Compiled);

    /// <summary>The lines of a part of the card: the ones that stay as they are (with their marks) and the ones to review (without them).</summary>
    public sealed record Split(List<string> Kept, List<string> ToReview);

    /// <summary>
    /// Whether a written card is written whole instead of by parts (K17): no source in its header, or more than half of them changed or
    /// deleted (then reading them all again costs about the same and the card comes out more coherent).
    /// </summary>
    public static bool WriteWhole(int sources, int changedOrDeleted) => sources <= 0 || changedOrDeleted * 2 > sources;

    /// <summary>
    /// The text of a part of the card, between its heading and the next one (empty if it is not there or says there is nothing).
    /// </summary>
    public static string Part(string description, string heading)
    {
        var lines = KnowledgeCard.SystemPart(description).Split('\n');
        var start = Array.FindIndex(lines, l => string.Equals(l.Trim(), heading, StringComparison.OrdinalIgnoreCase));
        if (start < 0)
            return "";
        var part = lines.Skip(start + 1).TakeWhile(l => !l.TrimStart().StartsWith("## ", StringComparison.Ordinal));
        var text = string.Join("\n", part).Trim();
        return text == KnowledgeCard.None || text == KnowledgeCard.NotWrittenYet ? "" : text;
    }

    /// <summary>
    /// The facts of a card split by their notes (their marks): a fact of a note changed goes to the AI to be reviewed; one whose notes
    /// were all deleted is taken out; one with a note deleted and others stays without the citation of the deleted one (numbers: the
    /// numbers of the notes, from the header); the others stay as they are, with their marks.
    /// </summary>
    public static Split Facts(string description, IReadOnlySet<Guid> changed, IReadOnlySet<Guid> deleted, IReadOnlyDictionary<Guid, int> numbers,
        string mark = NoteCitationLinker.DefaultMark)
    {
        var split = new Split(new List<string>(), new List<string>());
        foreach (var line in Items(Part(description, KnowledgeCard.FactsHeading)))
        {
            var ids = KnowledgeCard.FactNotes(line);
            if (ids.Any(id => changed?.Contains(id) == true))
                split.ToReview.Add(KnowledgeCard.WithoutMarks(line));
            else if (ids.Count > 0 && ids.All(id => deleted?.Contains(id) == true))
                continue;
            else if (ids.Any(id => deleted?.Contains(id) == true))
                split.Kept.Add(WithoutNotes(line, ids, ids.Where(deleted.Contains).ToHashSet(), numbers, mark));
            else
                split.Kept.Add(line);
        }
        return split;
    }

    /// <summary>
    /// The contradictions of a card split by the notes they cite (K18): one with a note deleted is taken out (one side is gone); one with a
    /// note changed goes to the AI to be reviewed; the others stay as they are, with their marks (a reviewed one stays reviewed).
    /// </summary>
    public static Split Contradictions(string description, IReadOnlySet<int> changed, IReadOnlySet<int> deleted, string mark = NoteCitationLinker.DefaultMark)
    {
        var split = new Split(new List<string>(), new List<string>());
        foreach (var line in Items(Part(description, KnowledgeCard.ContradictionsHeading)))
        {
            var cited = NoteCitationLinker.Citations(KnowledgeCard.WithoutMarks(line), mark);
            if (cited.Any(n => deleted?.Contains(n) == true))
                continue;
            if (cited.Any(n => changed?.Contains(n) == true))
                split.ToReview.Add(KnowledgeCard.WithoutMarks(line));
            else
                split.Kept.Add(line);
        }
        return split;
    }

    /// <summary>
    /// A fact without some of its notes: their citations out of its text (and its brackets, if they are left empty) and their ids out of its mark.
    /// </summary>
    public static string WithoutNotes(string line, IReadOnlyList<Guid> ids, IReadOnlySet<Guid> removed, IReadOnlyDictionary<Guid, int> numbers,
        string mark = NoteCitationLinker.DefaultMark)
    {
        var gone = removed.Where(id => numbers?.ContainsKey(id) == true).Select(id => numbers[id]).ToHashSet();
        var m = Regex.Escape(mark);
        var text = Regex.Replace(KnowledgeCard.WithoutMarks(line), $@"\s*\((?<cites>\s*{m}\d+(?:\s*[,;]\s*{m}\d+)*\s*)\)", match =>
        {
            var cites = Regex.Matches(match.Groups["cites"].Value, $@"{m}(\d+)").Select(c => int.Parse(c.Groups[1].Value)).ToList();
            var kept = cites.Where(n => !gone.Contains(n)).ToList();
            if (kept.Count == cites.Count)
                return match.Value;
            return kept.Count == 0 ? "" : $" ({string.Join(", ", kept.Select(n => $"{mark}{n}"))})";
        });
        text = Regex.Replace(text, @"\s+([.,;])", "$1").TrimEnd();
        var left = ids.Where(id => !removed.Contains(id)).ToList();
        return left.Count == 0 ? text : $"{text} <!-- knt-fact {string.Join(",", left)} -->";
    }

    /// <summary>
    /// K19: since when a card has been still, if it is proposed for archiving (its sources not changed, and the card not written nor kept,
    /// for ArchiveAfterMonths); null if not.
    /// </summary>
    public static DateTime? ProposeArchive(DateTime? lastSourceChange, DateTime? written, DateTime? kept, DateTime now)
    {
        var dates = new[] { lastSourceChange, written, kept }.Where(d => d != null).Select(d => d.Value).ToList();
        if (dates.Count == 0)
            return null;
        var since = dates.Max();
        return since.AddMonths(ArchiveAfterMonths) <= now ? since : null;
    }

    // The items of a list (the lines that start with a list mark), as they are.
    private static IEnumerable<string> Items(string part) =>
        (part ?? "").Split('\n').Select(l => l.TrimEnd()).Where(l => Bullet.IsMatch(l));
}
