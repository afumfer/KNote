using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// The document of an extraction of knowledge (KNote Atlas, stage 5, K28-K30): a hidden header with its request (to bring it up to
/// date, K31), the data of the extraction, the body written by the AI in its format, the key points (AI), what was not found (the
/// concepts without sources, by KNote, and what the AI did not find in them), the contradictions (AI) and the table of the sources (KNote).
/// The citations of notes not read are left without a link (SummaryCitationRules). The headings in English, as KNote's interface.
/// </summary>
public static class ExtractionDocument
{
    public const string KeyPointsHeading = "## Key points";
    public const string NotFoundHeading = "## Not found";
    public const string ContradictionsHeading = "## Contradictions";
    public const string SourcesHeading = "## Sources";
    // The body of the original attached, as the AI wrote it.
    public const string BodyHeading = "## Body";

    public const int MinWords = 300;
    public const int MaxWords = 5000;
    public const int DefaultWords = 1500;
    public const int MaxTopicLength = 120;

    public const string NothingWritten = PeriodSummaryDocument.NothingWritten;
    public const string NothingNotFound = "Nothing: every concept has sources.";
    public const string NoContradictions = "None found.";

    private const string MarkerName = "knt-extraction";
    private static readonly Regex Marker = new(@"<!--\s*knt-extraction\s+(\{.*?\})\s*-->[ \t]*(\r?\n)?", RegexOptions.Compiled | RegexOptions.Singleline);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>A note the extraction comes from (K30): its order (of its first citation; the ones not cited after them, in the order
    /// they are read) and its weight (its score).</summary>
    public sealed record Source(Guid NoteId, int NoteNumber, int Order, double Weight);

    public static int ClampWords(int words) => Math.Clamp(words <= 0 ? DefaultWords : words, MinWords, MaxWords);

    /// <summary>The name of a format, as the screens and the document say it.</summary>
    public static string FormatName(EnumExtractionFormat format) => format switch
    {
        EnumExtractionFormat.StudyGuide => "Study guide",
        EnumExtractionFormat.StoryWithPhotos => "Story with photos",
        _ => format.ToString()
    };

    /// <summary>What the AI is asked to write in each format (K29), in the request of the task (its instructions are the person's).</summary>
    public static string FormatInstructions(EnumExtractionFormat format) => format switch
    {
        EnumExtractionFormat.StudyGuide =>
            "A study guide: the concepts in a logical order to learn them, each one explained with what the notes say, and at the end " +
            "«### Review questions» with 5 to 10 questions the text answers.",
        EnumExtractionFormat.Catalog =>
            "A catalog: one Markdown table with one row per item the notes talk about (a product, a person, a place, a document…) and " +
            "the columns that describe them best, with the citation in the last column; a short introduction before it.",
        EnumExtractionFormat.Report =>
            "A report: «### Situation», «### Decisions», «### Pending» and «### Risks», with what the notes say of each one.",
        EnumExtractionFormat.Timeline =>
            "A timeline: what happened in order of date, one line per event as «- yyyy-mm-dd: what happened (citation)»; without a " +
            "known date, at the end, «### Without a date».",
        EnumExtractionFormat.StoryWithPhotos =>
            "A story told in order, with the photos of the notes where they fit: name each photo by its file name and cite its note " +
            "(«the photo name.jpg of #12»). Only photos whose description you received.",
        _ => "A synthesis: what the notes say about the request, explained in order and grouped by concept, with «###» headings."
    };

    /// <summary>The topic of the note: the request in one line, cut to MaxTopicLength.</summary>
    public static string Topic(string request)
    {
        var line = PeriodSummaryRules.Line(request);
        line = Regex.Replace(line, @"\s+", " ");
        return line.Length <= MaxTopicLength ? line : line[..(MaxTopicLength - 1)].TrimEnd() + "…";
    }

    /// <summary>The text of the note of the extraction, with its hidden header first.</summary>
    public static string Build(ExtractionSaveDto extraction, string searchFolderPath, DateTime date)
    {
        var text = Text(extraction, searchFolderPath, date);
        var header = Header(extraction, date, TextHash(text));
        return $"<!-- {MarkerName} {JsonSerializer.Serialize(header, JsonOptions)} -->\n{text}";
    }

    /// <summary>The header of a note of an extraction; null if it has none or it can't be read.</summary>
    public static ExtractionHeaderDto ReadHeader(string description)
    {
        var match = Marker.Match(description ?? "");
        if (!match.Success)
            return null;
        try
        {
            return JsonSerializer.Deserialize<ExtractionHeaderDto>(match.Groups[1].Value, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The text of a note of an extraction without its hidden header.</summary>
    public static string WithoutHeader(string description) => Marker.Replace(description ?? "", "", 1);

    /// <summary>
    /// The fingerprint of what KNote wrote (K31): the text without the header, line ends and spaces at its ends not counted. With the one
    /// of the header, whether a person changed it.
    /// </summary>
    public static string TextHash(string text) => NoteRelevanceRules.ContentHash("", WithoutHeader(text));

    /// <summary>Whether the text of the note is still the one KNote wrote (its fingerprint, the one of its header).</summary>
    public static bool IsAsWritten(string description) =>
        ReadHeader(description) is { TextHash: string hash } && hash == TextHash(description);

    /// <summary>What the AI wrote, as it wrote it, with KNote's headings (K30: the original attached).</summary>
    public static string Original(ExtractionSaveDto extraction)
    {
        var text = new StringBuilder();
        text.Append(BodyHeading).Append("\n\n").Append(extraction.Body?.Trim()).Append("\n\n");
        text.Append(KeyPointsHeading).Append("\n\n").Append(extraction.KeyPoints?.Trim()).Append("\n\n");
        text.Append(NotFoundHeading).Append("\n\n").Append(extraction.NotFound?.Trim()).Append("\n\n");
        text.Append(ContradictionsHeading).Append("\n\n").Append(extraction.Contradictions?.Trim());
        return text.ToString().TrimEnd() + "\n";
    }

    /// <summary>The notes the extraction comes from, in their order (K30): the ones read, the cited ones first.</summary>
    public static List<Source> Sources(ExtractionSaveDto extraction)
    {
        var prepared = extraction.Prepared ?? new ExtractionPreparedDto();
        var notes = prepared.Notes ?? new List<PeriodNoteDto>();
        var byNumber = notes.GroupBy(n => n.NoteNumber).ToDictionary(g => g.Key, g => g.First());
        var texts = new[] { extraction.Body, extraction.KeyPoints, extraction.NotFound, extraction.Contradictions };
        var cited = SummaryCitationRules.CitedInOrder(texts, prepared.CitationMark).Where(byNumber.ContainsKey).Select(n => byNumber[n]).ToList();
        return cited.Concat(notes.Where(n => !cited.Contains(n)))
            .Select((n, i) => new Source(n.NoteId, n.NoteNumber, i + 1, n.Score))
            .ToList();
    }

    private static string Text(ExtractionSaveDto extraction, string searchFolderPath, DateTime date)
    {
        var prepared = extraction.Prepared ?? new ExtractionPreparedDto();
        var read = (prepared.Notes ?? new List<PeriodNoteDto>()).Select(n => n.NoteNumber).ToHashSet();
        var notRecognized = new List<int>();
        string Part(string part)
        {
            var clean = PeriodSummaryRules.CleanPart(part);
            if (clean.Length == 0)
                return "";
            var check = SummaryCitationRules.Check(clean, read, prepared.CitationMark);
            notRecognized.AddRange(check.NotRecognized.Where(n => !notRecognized.Contains(n)));
            return check.Text;
        }

        var body = Part(extraction.Body);
        var keyPoints = Part(extraction.KeyPoints);
        var notFound = Part(extraction.NotFound);
        var contradictions = Part(extraction.Contradictions);

        var text = new StringBuilder();
        text.Append(Data(extraction, searchFolderPath, date, notRecognized)).Append("\n\n");
        text.Append(body.Length == 0 ? NothingWritten : body).Append("\n\n");
        text.Append(KeyPointsHeading).Append("\n\n").Append(keyPoints.Length == 0 ? NothingWritten : keyPoints).Append("\n\n");
        text.Append(NotFoundHeading).Append("\n\n").Append(NotFound(prepared.ConceptsWithoutSources, notFound)).Append("\n\n");
        text.Append(ContradictionsHeading).Append("\n\n").Append(contradictions.Length == 0 ? NoContradictions : contradictions).Append("\n\n");
        text.Append(SourcesHeading).Append("\n\n").Append(SourcesTable(prepared));
        return text.ToString().TrimEnd();
    }

    private static string Data(ExtractionSaveDto extraction, string searchFolderPath, DateTime date, IReadOnlyCollection<int> notRecognized)
    {
        var request = extraction.Request ?? new ExtractionRequestDto();
        var prepared = extraction.Prepared ?? new ExtractionPreparedDto();
        var data = new StringBuilder();
        data.Append($"> Extraction of knowledge: «{PeriodSummaryRules.Line(request.Request)}»");
        data.Append($"\n>\n> **{FormatName(request.Format)}**, about {ClampWords(request.Words):N0} words");
        if (!string.IsNullOrWhiteSpace(searchFolderPath))
            data.Append($" · folder **{searchFolderPath}** and its subfolders");
        if (PeriodText(request.From, request.To) is string period)
            data.Append($" · {period}");
        var concepts = prepared.Concepts ?? new List<ExtractionConceptDto>();
        if (concepts.Count > 0)
            data.Append($" · concepts: {string.Join(", ", concepts.Select(c => $"«{PeriodSummaryRules.Line(c.Name)}»"))}");

        var found = prepared.Sources?.Count ?? 0;
        data.Append($"\n>\n> {PeriodSummaryRules.Notes(prepared.Notes?.Count ?? 0)} read of {found:N0} found");
        if (prepared.OverTheLimit > 0)
            data.Append($", {prepared.OverTheLimit:N0} left out by the limit of {ExtractionSourceRules.MaxSources}");
        if (prepared.KNoteNotes > 0)
            data.Append($" (and {prepared.KNoteNotes:N0} of KNote's own, never read)");
        data.Append($" · {extraction.Model} · {date:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(extraction.Language))
            data.Append($" · {extraction.Language.Trim()}");
        data.Append($"\n>\n> {(extraction.Calls == 1 ? "1 call" : $"{extraction.Calls:N0} calls")} to the model, {Duration(extraction.Seconds)}");
        if (SummaryCitationRules.NotRecognizedText(notRecognized, prepared.CitationMark) is string citations)
            data.Append($" · {citations}");
        return data.ToString();
    }

    private static string NotFound(IReadOnlyList<string> conceptsWithoutSources, string byTheAi)
    {
        var text = new StringBuilder();
        foreach (var concept in conceptsWithoutSources ?? new List<string>())
            text.Append($"- «{PeriodSummaryRules.Line(concept)}»: no note was found searching for it.\n");
        if (byTheAi.Length > 0)
            text.Append(text.Length > 0 ? "\n" : "").Append(byTheAi);
        return text.Length == 0 ? NothingNotFound : text.ToString().TrimEnd();
    }

    private static string SourcesTable(ExtractionPreparedDto prepared)
    {
        var read = (prepared.Notes ?? new List<PeriodNoteDto>()).ToDictionary(n => n.NoteId);
        var sources = (prepared.Sources ?? new List<ExtractionSourceDto>()).Where(s => s.Included && read.ContainsKey(s.NoteId)).ToList();
        if (sources.Count == 0)
            return "None.";
        var text = new StringBuilder("| Note | Topic | Folder | Concept | Why |\n|---|---|---|---|---|\n");
        foreach (var source in sources)
        {
            var note = read[source.NoteId];
            text.Append($"| {PeriodSummaryRules.Label(source.NoteNumber, prepared.CitationMark)} | {Cell(note.Topic)} | {Cell(note.FolderPath)} | " +
                $"{Cell(source.Concept)} | {Cell(ExtractionSourceRules.ReasonText(source, prepared.CitationMark))} |\n");
        }
        return text.ToString().TrimEnd();
    }

    private static ExtractionHeaderDto Header(ExtractionSaveDto extraction, DateTime date, string textHash)
    {
        var request = extraction.Request ?? new ExtractionRequestDto();
        return new ExtractionHeaderDto
        {
            Request = request.Request?.Trim(), ExtractionFormat = request.Format, Words = ClampWords(request.Words),
            SearchFolderId = request.SearchFolderId, From = request.From?.Date, To = request.To?.Date, FolderId = request.FolderId,
            Language = extraction.Language, Model = extraction.Model, Date = date,
            Sources = (extraction.Prepared?.Notes ?? new List<PeriodNoteDto>())
                .Select(n => new ExtractionHeaderSourceDto { NoteId = n.NoteId, NoteNumber = n.NoteNumber, Hash = ExtractionSourceRules.Hash(n) }).ToList(),
            TextHash = textHash
        };
    }

    /// <summary>The period of the search in words, or null without one: «2026-01-01 – 2026-06-30», «from 2026-01-01», «until …».</summary>
    public static string PeriodText(DateTime? from, DateTime? to) => (from, to) switch
    {
        (DateTime f, DateTime t) => $"{PeriodSummaryRules.Day(f)} – {PeriodSummaryRules.Day(t)}",
        (DateTime f, null) => $"from {PeriodSummaryRules.Day(f)}",
        (null, DateTime t) => $"until {PeriodSummaryRules.Day(t)}",
        _ => null
    };

    private static string Cell(string text) => PeriodSummaryRules.Line(text).Replace("|", "\\|");

    private static string Duration(double seconds) =>
        seconds < 90 ? $"{Math.Round(seconds):0} s" : $"{Math.Round(seconds / 60):0} min";
}
