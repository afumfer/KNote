using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The concepts of the request of an extraction (KNote Atlas, stage 5, K25): what the task PlanExtraction is asked (the request and the
/// terms of the glossary in it) and its answer read with tolerance, as the classification of the doubtful notes: «Concept:», «Search:»
/// and «Keywords:» lines (also numbered, in bold or in a list, or a JSON array). From 1 to MaxConcepts; without any readable one, one
/// concept with the whole request. The variants of the terms of the glossary are added by KNote, not by the AI.
/// </summary>
public static class ExtractionPlanRules
{
    public const int MaxConcepts = 6;
    public const int MaxPhrases = 3;
    public const int MaxKeywords = 5;
    // The keywords of a concept with the variants of the glossary added.
    public const int MaxKeywordsWithGlossary = 8;
    public const int MaxNameLength = 80;
    public const int MaxPhraseLength = 200;
    public const int MinRequestLength = 3;
    public const int MaxRequestLength = 2000;

    private static readonly Regex Label = new(@"^\s*(?:[-*•]\s*)?(?:\d+[.)]\s*)?\**\s*(?<label>concept(?:\s*\d+)?|name|search(?:\s+phrases?)?|phrases?|meaning|keywords?|words)\s*\**\s*[:：]\s*\**\s*(?<value>.*)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Think = new(@"<think>.*?</think>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>The request of PlanExtraction: the request of the person and the terms of the glossary that appear in it.</summary>
    public static string Prompt(string request, IReadOnlyList<GlossaryTermDto> glossaryTerms)
    {
        var text = new StringBuilder("Request:\n").Append(request?.Trim()).Append("\n\n");
        if (glossaryTerms?.Count > 0)
        {
            text.Append("Terms of the repository's glossary in the request:\n");
            foreach (var term in glossaryTerms)
                text.Append($"- {term.Term}: {term.Meaning?.Trim()}").Append(term.AlsoWrittenAs?.Count > 0 ? $" (also written as {string.Join(", ", term.AlsoWrittenAs)})" : "").Append('\n');
            text.Append('\n');
        }
        text.Append($"Answer from 1 to {MaxConcepts} concepts, each one as three lines:\nConcept: name\nSearch: phrase; phrase\nKeywords: word; word");
        return text.ToString();
    }

    /// <summary>The concepts of the answer of the model; one concept with the whole request if none can be read.</summary>
    public static List<ExtractionConceptDto> Parse(string answer, string request)
    {
        var text = Think.Replace(answer ?? "", "").Trim();
        var concepts = ParseJson(text) ?? ParseLines(text);
        concepts = Clean(concepts);
        return concepts.Count > 0 ? concepts : new List<ExtractionConceptDto> { Fallback(request) };
    }

    /// <summary>The concept of a request whose concepts are not known: the request itself, searched by its meaning.</summary>
    public static ExtractionConceptDto Fallback(string request)
    {
        var line = Line(request);
        return new ExtractionConceptDto { Name = Cut(line, MaxNameLength), Phrases = { Cut(line, MaxPhraseLength) } };
    }

    /// <summary>
    /// The concepts with the terms of the glossary they name (by a term or a variant, in their name, phrases or keywords): the term and
    /// its variants added to their keywords, without repeating any (without case), at most MaxKeywordsWithGlossary.
    /// </summary>
    public static List<ExtractionConceptDto> WithGlossary(IReadOnlyList<ExtractionConceptDto> concepts, IReadOnlyList<GlossaryTermDto> terms)
    {
        var result = new List<ExtractionConceptDto>();
        foreach (var concept in concepts ?? new List<ExtractionConceptDto>())
        {
            var keywords = new List<string>(concept.Keywords ?? new List<string>());
            var texts = new[] { concept.Name }.Concat(concept.Phrases ?? new List<string>()).Concat(concept.Keywords ?? new List<string>());
            foreach (var term in GlossaryTable.Find(terms ?? new List<GlossaryTermDto>(), texts))
                foreach (var form in new[] { term.Term }.Concat(term.AlsoWrittenAs ?? new List<string>()))
                    if (!string.IsNullOrWhiteSpace(form) && !keywords.Any(k => string.Equals(GlossaryTable.Normalize(k), GlossaryTable.Normalize(form), StringComparison.Ordinal)))
                        keywords.Add(form.Trim());
            result.Add(new ExtractionConceptDto
            {
                Name = concept.Name, Phrases = new List<string>(concept.Phrases ?? new List<string>()), Keywords = keywords.Take(MaxKeywordsWithGlossary).ToList()
            });
        }
        return result;
    }

    /// <summary>Why a request can't be extracted, or null.</summary>
    public static string RequestError(string request)
    {
        var length = request?.Trim().Length ?? 0;
        if (length < MinRequestLength)
            return KntTexts.ExtractionPlan_WriteWhatYouWantToExtract;
        if (length > MaxRequestLength)
            return string.Format(KntTexts.ExtractionPlan_TheRequestIsTooLongAt, MaxRequestLength);
        return null;
    }

    private static List<ExtractionConceptDto> ParseLines(string text)
    {
        var concepts = new List<ExtractionConceptDto>();
        ExtractionConceptDto current = null;
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var match = Label.Match(raw);
            if (!match.Success)
                continue;
            var label = match.Groups["label"].Value.ToLowerInvariant();
            var value = match.Groups["value"].Value.Trim().Trim('*').Trim();
            if (label.StartsWith("concept") || label == "name")
            {
                current = new ExtractionConceptDto { Name = value };
                concepts.Add(current);
                continue;
            }
            if (current == null)
                concepts.Add(current = new ExtractionConceptDto());
            if (label.StartsWith("keyword") || label == "words")
                current.Keywords.AddRange(List(value, commas: true));
            else
                current.Phrases.AddRange(List(value));
        }
        return concepts;
    }

    // A JSON array of concepts ({ name, search | phrases, keywords }), in a code block or not; null if it is not one.
    private static List<ExtractionConceptDto> ParseJson(string text)
    {
        var start = text.IndexOf('[');
        var end = text.LastIndexOf(']');
        if (start < 0 || end <= start)
            return null;
        try
        {
            using var document = JsonDocument.Parse(text[start..(end + 1)]);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return null;
            var concepts = new List<ExtractionConceptDto>();
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    continue;
                var concept = new ExtractionConceptDto();
                foreach (var property in item.EnumerateObject())
                {
                    var name = property.Name.ToLowerInvariant();
                    if (name is "name" or "concept")
                        concept.Name = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                    else if (name.StartsWith("keyword") || name == "words")
                        concept.Keywords.AddRange(Strings(property.Value, commas: true));
                    else if (name.StartsWith("search") || name.StartsWith("phrase") || name == "meaning")
                        concept.Phrases.AddRange(Strings(property.Value));
                }
                concepts.Add(concept);
            }
            return concepts.Count > 0 ? concepts : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<string> Strings(JsonElement value, bool commas = false) => value.ValueKind switch
    {
        JsonValueKind.String => List(value.GetString(), commas),
        JsonValueKind.Array => value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).SelectMany(v => List(v.GetString(), commas)),
        _ => Enumerable.Empty<string>()
    };

    // The concepts with a name (the first phrase, if it had none), without repeated phrases or keywords, cut to their limits; a concept
    // with nothing to search is left out.
    private static List<ExtractionConceptDto> Clean(List<ExtractionConceptDto> concepts)
    {
        var result = new List<ExtractionConceptDto>();
        foreach (var concept in concepts)
        {
            var phrases = Distinct(concept.Phrases).Select(p => Cut(p, MaxPhraseLength)).Take(MaxPhrases).ToList();
            var keywords = Distinct(concept.Keywords).Select(k => Cut(k, MaxNameLength)).Take(MaxKeywords).ToList();
            var name = Cut(Line(concept.Name), MaxNameLength);
            if (name.Length == 0)
                name = phrases.FirstOrDefault() ?? keywords.FirstOrDefault() ?? "";
            if (name.Length == 0)
                continue;
            if (phrases.Count == 0)
                phrases.Add(Cut(name, MaxPhraseLength));
            if (result.Any(c => string.Equals(GlossaryTable.Normalize(c.Name), GlossaryTable.Normalize(name), StringComparison.Ordinal)))
                continue;
            result.Add(new ExtractionConceptDto { Name = name, Phrases = phrases, Keywords = keywords });
            if (result.Count == MaxConcepts)
                break;
        }
        return result;
    }

    // Phrases are separated by ; or |; keywords, also by commas.
    private static IEnumerable<string> List(string value, bool commas = false) =>
        (value ?? "").Split(commas ? new[] { ';', '|', ',' } : new[] { ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(v => Line(v).Trim('"', '\'', '«', '»', '*', '`', ' ', '.'))
            .Where(v => v.Length > 0);

    private static IEnumerable<string> Distinct(IEnumerable<string> values) =>
        (values ?? Enumerable.Empty<string>()).Select(Line).Where(v => v.Length > 0)
            .GroupBy(GlossaryTable.Normalize).Select(g => g.First());

    private static string Line(string text) => Regex.Replace(text ?? "", @"\s+", " ").Trim();

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max].TrimEnd();
}
