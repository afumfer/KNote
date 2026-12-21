using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The notes of an extraction (KNote Atlas, stage 5, K26): of each concept, the ones found by meaning (from MinSimilarity, the first
/// MaxPerSearch) and by words (MaxPerSearch); from the first MaxWidenedFrom of each concept, one level out: the relations of the people,
/// the suggested ones (@Mentions, @Similar) and the notes cited in their text. A note found several ways keeps its best one; the ones
/// found by a search go first. The score: by meaning, its similarity; by words, KeywordsScore; both, the best and BothBonus; each other
/// concept that finds it, ConceptBonus; one level out, the score of the note it comes from by the factor of the way. At most MaxSources
/// are read, the selection deciding as in the summaries (KNote's own notes and the ones out, never).
/// </summary>
public static class ExtractionSourceRules
{
    public const float MinSimilarity = SemanticSearchRules.MinSimilarity;
    public const int MaxPerSearch = 30;
    public const int MaxWidenedFrom = 15;
    public const int MaxSources = 60;
    // The fragments of the documents of a note about the concepts that are read with it, and of all of them.
    public const int MaxFragmentsPerNote = 2;
    public const int MaxFragments = 30;
    public const int MaxFragmentLength = 1500;

    public const double KeywordsScore = 0.5;
    public const double BothBonus = 0.1;
    public const double ConceptBonus = 0.05;
    public const double MaxConceptBonus = 0.15;
    public const double RelationFactor = 0.6;
    public const double CitedFactor = 0.6;
    public const double SuggestedFactor = 0.5;
    // The notes a card starts from (K4): before any found by a search.
    public const double StartScore = 1.2;

    public static string NoSources => KntTexts.ExtractionSource_NoNoteTalksAboutWhatYou;

    /// <summary>A way a note was found: of a concept, by a search (FromNoteId null) or one level out from a note found so.</summary>
    public sealed record Found(Guid NoteId, string Concept, EnumExtractionReason Reason, double Score, float? Similarity = null,
        string Keyword = null, Guid? FromNoteId = null, string RelationType = null)
    {
        public bool IsDirect => FromNoteId == null;
    }

    /// <summary>The score of a note found by meaning, by words or both, in one concept.</summary>
    public static double DirectScore(float? similarity, bool byKeywords)
    {
        var score = Math.Max(similarity ?? 0, byKeywords ? KeywordsScore : 0);
        if (similarity != null && byKeywords)
            score += BothBonus;
        return Math.Round(score, 3);
    }

    /// <summary>The score of a note found one level out from a note with this score.</summary>
    public static double WidenedScore(double fromScore, EnumExtractionReason reason) => Math.Round(fromScore * reason switch
    {
        EnumExtractionReason.Relation => RelationFactor,
        EnumExtractionReason.Cited => CitedFactor,
        EnumExtractionReason.Suggested => SuggestedFactor,
        _ => 1
    }, 3);

    /// <summary>
    /// The notes found of a concept by meaning and by words (each list in its order, at most MaxPerSearch of each), as one list: the best
    /// first, the note's id breaking ties.
    /// </summary>
    public static List<Found> OfConcept(string concept, IEnumerable<(Guid NoteId, float Similarity)> byMeaning,
        IEnumerable<(Guid NoteId, string Keyword)> byKeywords)
    {
        var meaning = (byMeaning ?? Enumerable.Empty<(Guid, float)>()).GroupBy(m => m.Item1).Select(g => g.First()).Take(MaxPerSearch)
            .ToDictionary(m => m.Item1, m => m.Item2);
        var words = (byKeywords ?? Enumerable.Empty<(Guid, string)>()).GroupBy(k => k.Item1).Select(g => g.First()).Take(MaxPerSearch)
            .ToDictionary(k => k.Item1, k => k.Item2);
        return meaning.Keys.Concat(words.Keys).Distinct()
            .Select(id =>
            {
                float? similarity = meaning.TryGetValue(id, out var s) ? s : null;
                var keyword = words.GetValueOrDefault(id);
                return new Found(id, concept, similarity != null ? EnumExtractionReason.Meaning : EnumExtractionReason.Keywords,
                    DirectScore(similarity, keyword != null), similarity, keyword);
            })
            .OrderByDescending(f => f.Score).ThenBy(f => f.NoteId)
            .ToList();
    }

    /// <summary>The notes of a concept the search widens from: its first MaxWidenedFrom.</summary>
    public static List<Found> WidenFrom(IReadOnlyList<Found> ofConcept) => (ofConcept ?? new List<Found>()).Take(MaxWidenedFrom).ToList();

    /// <summary>
    /// What the search of always is asked for a keyword (stage 6.2): its words together, between quotes when it has several (a phrase,
    /// not each word anywhere in the note), without the quotes or a leading «!» of the search's own marks. Null: nothing to search.
    /// </summary>
    public static string KeywordSearch(string keyword)
    {
        var words = KeywordWords(keyword);
        if (words.Count == 0)
            return null;
        var text = string.Join(" ", words);
        return words.Count > 1 ? $"\"{text}\"" : text;
    }

    /// <summary>
    /// Whether a keyword is in the text as whole words (its words in a row, whatever space between them; each one also with the «s» or
    /// «es» of a plural), without minding capitals or accents: «dirigible» is in «dos dirigibles», not in «E/S redirigible»; «Apolo» is not
    /// in «apology», nor «luna» in «Lunar». The search of always finds it anywhere in a word: a note found by words is kept only if this is
    /// so in one of the parts searched (stage 6.2).
    /// </summary>
    public static bool HasTheWords(string text, string keyword)
    {
        var words = KeywordWords(keyword).Select(GlossaryTable.Normalize).Where(w => w.Length > 0).ToList();
        if (words.Count == 0 || string.IsNullOrEmpty(text))
            return false;
        var pattern = @"(?<![\p{L}\p{N}])" + string.Join(@"\s+", words.Select(w => Regex.Escape(w) + "(?:e?s)?")) + @"(?![\p{L}\p{N}])";
        return Regex.IsMatch(GlossaryTable.Normalize(text), pattern, RegexOptions.CultureInvariant);
    }

    private static List<string> KeywordWords(string keyword) =>
        (keyword ?? "").Replace("\"", " ").Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.TrimStart('!')).Where(w => w.Length > 0).ToList();

    /// <summary>
    /// Every way each note was found, as one per note: its best way (found by a search before one level out; then the highest score), with
    /// ConceptBonus for each other concept whose search found it (at most MaxConceptBonus). The ones found by a search first, then by score
    /// and by number (numbers: the note's number, to order the same always).
    /// </summary>
    public static List<Found> Merge(IEnumerable<Found> found, IReadOnlyDictionary<Guid, int> numbers)
    {
        var result = new List<Found>();
        foreach (var group in (found ?? Enumerable.Empty<Found>()).GroupBy(f => f.NoteId))
        {
            var best = group.OrderByDescending(f => f.IsDirect).ThenByDescending(f => f.Score).ThenBy(f => f.Concept, StringComparer.Ordinal).First();
            var otherConcepts = group.Where(f => f.IsDirect).Select(f => f.Concept).Distinct().Count(c => c != best.Concept);
            if (best.IsDirect && otherConcepts > 0)
                best = best with { Score = Math.Round(best.Score + Math.Min(MaxConceptBonus, otherConcepts * ConceptBonus), 3) };
            result.Add(best);
        }
        return result
            .OrderByDescending(f => f.IsDirect).ThenByDescending(f => f.Score)
            .ThenBy(f => numbers?.GetValueOrDefault(f.NoteId) ?? int.MaxValue).ThenBy(f => f.NoteId)
            .ToList();
    }

    /// <summary>
    /// Which notes are read (K26, K27), in the order of the sources: without a choice, the ones the selection does not leave out, the
    /// first MaxSources; with the choice of «Review sources…», the ones chosen (also one the selection leaves out: the person decides), the
    /// first MaxSources. Sets Included and gives how many were left out by the limit.
    /// </summary>
    public static int Include(IReadOnlyList<ExtractionSourceDto> sources, IReadOnlyCollection<Guid> chosen, int maxSources = MaxSources)
    {
        var read = 0;
        var overTheLimit = 0;
        foreach (var source in sources ?? new List<ExtractionSourceDto>())
        {
            // The notes a card starts from are read: a person chose them, as in «Review sources…».
            var wanted = chosen != null ? chosen.Contains(source.NoteId) : source.Reason == EnumExtractionReason.Start || source.Decision != EnumSelectionDecision.Out;
            source.Included = wanted && read < maxSources;
            if (source.Included)
                read++;
            else if (wanted)
                overTheLimit++;
        }
        return overTheLimit;
    }

    /// <summary>The concepts no note read talks about (the ones found by them, or widened from them, all out).</summary>
    public static List<string> WithoutSources(IEnumerable<ExtractionConceptDto> concepts, IEnumerable<ExtractionSourceDto> sources)
    {
        var withSources = (sources ?? Enumerable.Empty<ExtractionSourceDto>()).Where(s => s.Included).Select(s => s.Concept).ToHashSet(StringComparer.Ordinal);
        return (concepts ?? Enumerable.Empty<ExtractionConceptDto>()).Select(c => c.Name).Where(n => !withSources.Contains(n)).ToList();
    }

    /// <summary>Why a note is a source, as the lists and the document say it: «meaning 0.71», «keywords «CPC 464»», «cited by KN#12»…</summary>
    public static string ReasonText(ExtractionSourceDto source, string mark = NoteCitationLinker.DefaultMark)
    {
        string From() => source.FromNoteNumber is int number ? PeriodSummaryRules.Label(number, mark) : "another note";
        return source.Reason switch
        {
            EnumExtractionReason.Meaning => $"meaning {(source.Similarity ?? 0).ToString("0.00", CultureInfo.InvariantCulture)}"
                + (string.IsNullOrWhiteSpace(source.Keyword) ? "" : $" and keywords «{source.Keyword.Trim()}»"),
            EnumExtractionReason.Keywords => $"keywords «{source.Keyword?.Trim()}»",
            EnumExtractionReason.Relation => $"related to {From()}",
            EnumExtractionReason.Cited => $"cited by {From()}",
            EnumExtractionReason.Start => "chosen to start the card",
            EnumExtractionReason.Changed => "a source of the card, changed since it was written",
            EnumExtractionReason.Suggested => source.RelationType == KntConst.MentionsTraceNoteType ? $"mentions or is mentioned by {From()}" : $"similar to {From()}",
            _ => ""
        };
    }

    /// <summary>The fingerprint of a note read (K30, K31): its topic, cleaned text, tasks and resources as the AI read them.</summary>
    public static string Hash(PeriodNoteDto note) => NoteRelevanceRules.ContentHash(note?.Topic,
        string.Join("\n", new[] { note?.Text ?? "" }.Concat(note?.Tasks ?? new List<string>()).Concat(note?.Resources ?? new List<string>())));

    /// <summary>A fragment of a document read with its note: «Fragment of manual.pdf, p. 12: …», cut to MaxFragmentLength.</summary>
    public static string FragmentText(string fileName, int? page, string content)
    {
        var place = $"{fileName?.Trim()}{(page is int number ? $", p. {number}" : "")}";
        var text = (content ?? "").Trim();
        if (text.Length > MaxFragmentLength)
            text = text[..MaxFragmentLength].TrimEnd() + "…";
        return $"Fragment of {place}: {text}";
    }
}
