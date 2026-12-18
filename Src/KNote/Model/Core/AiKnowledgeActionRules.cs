using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// The two actions of the assistant on the knowledge of the repository (KNote Atlas, stage 6, L6-L9): extract_knowledge, that starts an
/// extraction as «Extract knowledge» does, and propose_card, a candidate for the knowledge base. What the model writes, the line of the
/// card and what the model is told. In English, as KNote's interface.
/// </summary>
public static class AiKnowledgeActionRules
{
    /// <summary>The notes of a card proposed, at most: the ones a card starts from.</summary>
    public const int MaxCardNotes = KnowledgeCandidateRules.MaxStartNotes;

    /// <summary>The format the model asks for; by default, a synthesis.</summary>
    public static (EnumExtractionFormat? Format, string Error) Format(string format) =>
        GlossaryTable.Normalize(format).Replace("_", " ").Replace("-", " ").Trim() switch
        {
            "" or "synthesis" or "sintesis" => (EnumExtractionFormat.Synthesis, null),
            "study guide" or "studyguide" or "guide" or "guia" or "guia de estudio" => (EnumExtractionFormat.StudyGuide, null),
            "catalog" or "catalogue" or "catalogo" => (EnumExtractionFormat.Catalog, null),
            "report" or "informe" => (EnumExtractionFormat.Report, null),
            "timeline" or "chronology" or "cronologia" => (EnumExtractionFormat.Timeline, null),
            "story with photos" or "storywithphotos" or "story" or "relato" => (EnumExtractionFormat.StoryWithPhotos, null),
            _ => (null, $"Error: '{format}' is not a format: use synthesis, study guide, catalog, report, timeline or story with photos.")
        };

    /// <summary>The words of an extraction when the model gives no length: the ones its request says (small models leave them there), or 0,
    /// the default.</summary>
    public static int Words(string request)
    {
        var match = Regex.Match(request ?? "", @"\b(\d{1,2}[.,]?\d{3}|\d{3})\s+(?:words|palabras)\b", RegexOptions.IgnoreCase);
        return match.Success ? int.Parse(match.Groups[1].Value.Replace(".", "").Replace(",", ""), CultureInfo.InvariantCulture) : 0;
    }

    /// <summary>The line of the card and of the record of the conversation (it goes to the model in every turn: one line).</summary>
    public static string ExtractionText(ExtractionRequestDto extraction, string folderPath, string language)
    {
        var text = $"Extract knowledge: «{KnowledgeRules.Name(extraction.Request)}», {ExtractionDocument.FormatName(extraction.Format).ToLowerInvariant()} " +
            $"of about {ExtractionDocument.ClampWords(extraction.Words):N0} words";
        if (!string.IsNullOrWhiteSpace(folderPath))
            text += $", from the notes of {folderPath}";
        if (extraction.From != null || extraction.To != null)
            text += extraction.To == null ? $", modified from {extraction.From:yyyy-MM-dd}"
                : extraction.From == null ? $", modified until {extraction.To:yyyy-MM-dd}" : $", modified from {extraction.From:yyyy-MM-dd} to {extraction.To:yyyy-MM-dd}";
        if (!string.IsNullOrWhiteSpace(language))
            text += $", in {language.Trim()}";
        return text + ", in a new note";
    }

    /// <summary>The notes of an extraction the card shows, at most (the first ones it reads).</summary>
    public const int MaxListedNotes = 10;
    private const int MaxListedTopic = 60;

    /// <summary>What the card adds under the line: the estimate of «Extract knowledge», the first notes it reads and that it runs in the
    /// background.</summary>
    public static string ExtractionDetail(DocumentProcessEstimateDto estimate, string providerName)
    {
        var lines = SummaryTexts.EstimateLines(estimate, providerName).ToList();
        if (NotesLine(estimate?.Extraction) is string notes)
            lines.Add(notes);
        lines.Add(RunsInBackground);
        return string.Join("\n\n", lines);
    }

    /// <summary>
    /// The first notes the extraction reads (MaxListedNotes, in their order: number and topic), so that the user sees what was found before
    /// accepting (6.2: a word inside another one, or a note that only names the subject). Null: none.
    /// </summary>
    public static string NotesLine(ExtractionPreparedDto prepared)
    {
        var included = prepared?.Included.ToList() ?? new List<ExtractionSourceDto>();
        if (included.Count == 0)
            return null;
        var listed = included.Take(MaxListedNotes).Select(s => $"{prepared.CitationMark}{s.NoteNumber} «{ShortTopic(s.Topic)}»");
        var more = included.Count - MaxListedNotes;
        return "Notes it reads: " + string.Join(", ", listed) + (more > 0 ? $" and {more} more" : "") + ".";
    }

    private static string ShortTopic(string topic)
    {
        var text = (topic ?? "").Trim();
        return text.Length <= MaxListedTopic ? text : text[..(MaxListedTopic - 1)].TrimEnd() + "…";
    }

    public const string RunsInBackground = "It runs in the background: you can go on working, and «Extract knowledge» shows how it goes.";

    /// <summary>What the model is told when the user accepted it: it was started, not done.</summary>
    public const string ExtractionStarted = "Started in the background, NOT finished: the new note will be ready when it ends, and the user can " +
        "follow it in «Extract knowledge». Do not say that it is done.";

    public const string NoModel = "Error: there is no AI model here to extract knowledge: tell the user to configure a chat provider.";

    /// <summary>No note talks about it: nothing is proposed, and the model has to say so.</summary>
    public static string NoNotes(IEnumerable<ExtractionConceptDto> concepts) =>
        $"Nothing was proposed: no note was found about it (searched: {string.Join(", ", (concepts ?? Enumerable.Empty<ExtractionConceptDto>()).Select(c => $"«{c.Name}»"))}). " +
        "Tell the user so. If they asked for a folder or some dates, offer to search without them.";

    /// <summary>The line of the card of a card proposed: its name and the notes it would start from.</summary>
    public static string CardText(string name, IReadOnlyList<int> noteNumbers) =>
        $"Propose the knowledge card «{KnowledgeRules.Name(name)}», from {(noteNumbers.Count == 1 ? "1 note" : $"{noteNumbers.Count} notes")}: " +
        string.Join(", ", noteNumbers.Select(n => $"#{n}"));

    public const string CardNeedsNotes = "Error: a card is proposed with the notes that talk about its subject: give their numbers (find them " +
        "first if you don't know them). What KNote writes (cards, extractions, summaries) doesn't count.";

    /// <summary>Where the user finds what was proposed, for the model.</summary>
    public const string CardProposed = "It is in the list «Candidates» of the knowledge base: a responsible of the repository accepts it or dismisses it. " +
        "The card is NOT created.";
}
