using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// How much a card of the knowledge base reads (stage 5, 5.3a): a card says what the notes say about one subject, it doesn't need whole
/// articles. Measured on a copy of a real repository (2026-12-13): «Sinclair QL» read 40 notes, 25 of them articles of 20,000 to 112,000
/// characters, 1.43 million characters in 38 calls, about an hour with a local model of 35B. So: of each note, at most PerNote characters
/// (its beginning and the paragraphs that name the subject); in all, at most PerCard (the notes that don't fit are left out, as the ones
/// over MaxSources); and the notes found only by words after the others, because the name of a subject a repository is about appears in
/// almost every note (the histories of Motorola and Intel came in by «Sinclair QL»).
/// </summary>
public static class KnowledgeReadingRules
{
    public const int PerNote = 12_000;
    public const int PerCard = 300_000;

    // The beginning of a long note that is always read: what it is about.
    public const int BeginningCharacters = 3_000;
    public const string Gap = "[…]";

    /// <summary>
    /// The sources in the order a card reads them: the notes it starts from, then the ones found by meaning, by relations or cited (in their
    /// order), then the ones found only by words.
    /// </summary>
    public static List<ExtractionSourceDto> Ordered(IEnumerable<ExtractionSourceDto> sources)
    {
        var all = (sources ?? Enumerable.Empty<ExtractionSourceDto>()).ToList();
        int Rank(ExtractionSourceDto source) =>
            source.Reason == EnumExtractionReason.Start ? 0 : source.Reason == EnumExtractionReason.Keywords ? 2 : 1;
        return all.Select((source, index) => (source, index)).OrderBy(s => Rank(s.source)).ThenBy(s => s.index).Select(s => s.source).ToList();
    }

    /// <summary>
    /// What is read of a text: all of it if it fits in max; if not, its beginning, the paragraphs new or changed since before (a card
    /// brought up to date, K17: what changed is read even if it doesn't name the subject) and the paragraphs that name one of the terms
    /// (without case or accents), in their order, with «[…]» where something was left out, until max. Without any of them, only its beginning.
    /// </summary>
    public static string Passages(string text, IEnumerable<string> terms, int max = PerNote, string before = null)
    {
        text ??= "";
        if (text.Length <= max)
            return text;
        var names = (terms ?? Enumerable.Empty<string>()).Select(GlossaryTable.Normalize).Where(t => t.Length > 1).Distinct().ToList();
        var paragraphs = text.Replace("\r\n", "\n").Split("\n\n").Select(p => p.Trim('\n')).Where(p => p.Trim().Length > 0).ToList();

        var kept = new SortedDictionary<int, string>();
        var used = 0;
        bool Add(int index, string paragraph)
        {
            var room = max - used - Gap.Length - 4;
            if (room <= 0)
                return false;
            var piece = paragraph.Length <= room ? paragraph : Cut(paragraph, room);
            if (piece.Length == 0)
                return false;
            kept[index] = piece;
            used += piece.Length + Gap.Length + 4;
            return piece.Length == paragraph.Length;
        }

        // Its beginning, then the paragraphs changed since before, then the ones that name the subject.
        for (var i = 0; i < paragraphs.Count && used < Math.Min(BeginningCharacters, max); i++)
            if (!Add(i, paragraphs[i]))
                break;
        var changed = Changed(paragraphs, before);
        for (var i = 0; i < paragraphs.Count && used < max; i++)
            if (!kept.ContainsKey(i) && changed.Contains(i) && !Add(i, paragraphs[i]))
                break;
        for (var i = 0; i < paragraphs.Count && used < max; i++)
        {
            if (kept.ContainsKey(i))
                continue;
            var normalized = GlossaryTable.Normalize(paragraphs[i]);
            if (names.Any(n => normalized.Contains(n, StringComparison.Ordinal)) && !Add(i, paragraphs[i]))
                break;
        }

        var result = new StringBuilder();
        var previous = -1;
        foreach (var (index, paragraph) in kept)
        {
            if (result.Length > 0)
                result.Append("\n\n");
            if (index != previous + 1)
                result.Append(Gap).Append("\n\n");
            result.Append(paragraph);
            previous = index;
        }
        if (previous < paragraphs.Count - 1)
            result.Append("\n\n").Append(Gap);
        return result.ToString();
    }

    /// <summary>
    /// The paragraphs (their indexes) that are not in the text before, compared without case, accents or spaces: the ones added or
    /// changed. None without a text before.
    /// </summary>
    public static HashSet<int> Changed(IReadOnlyList<string> paragraphs, string before)
    {
        if (before == null)
            return new HashSet<int>();
        var known = before.Replace("\r\n", "\n").Split("\n\n").Select(Key).Where(k => k.Length > 0).ToHashSet();
        return Enumerable.Range(0, paragraphs?.Count ?? 0).Where(i => Key(paragraphs[i]) is { Length: > 0 } key && !known.Contains(key)).ToHashSet();
    }

    private static string Key(string paragraph) => string.Join(" ", GlossaryTable.Normalize(paragraph ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The characters a note read takes: its text, tasks and resources.</summary>
    public static int Size(PeriodNoteDto note) =>
        (note?.Text?.Length ?? 0) + (note?.Tasks?.Sum(t => t?.Length ?? 0) ?? 0) + (note?.Resources?.Sum(r => r?.Length ?? 0) ?? 0);

    // A paragraph cut at the last space before max.
    private static string Cut(string paragraph, int max)
    {
        if (max < 200)
            return "";
        var cut = paragraph.LastIndexOf(' ', Math.Min(max, paragraph.Length) - 1);
        return (cut > max / 2 ? paragraph[..cut] : paragraph[..max]).TrimEnd() + " …";
    }
}
