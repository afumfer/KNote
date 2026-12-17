using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Model;

/// <summary>
/// The texts of the summary (2.1a2) and of the translation (2.1b2) of a long document in both apps (KNote Atlas, stage 2): the window or
/// dialog «Extended summary» / «Translate document», its estimate and its progress. In English, as KNote's interface.
/// </summary>
public static class SummaryTexts
{
    public const string Title = "Extended summary";
    public const string MenuItem = "Extended summary of the document...";
    public const string Estimate = "Estimate";
    public const string Generate = "Generate";
    public const string Cancel = "Cancel";
    public const string OpenNote = "Open the note";
    public const string TranscribeFirst = "Transcribe them first";
    public const string LanguageHelp = "Empty: the language of the document.";
    public const string Intro =
        "The AI reads the whole document by parts and writes its extended summary in a new note, next to the note of the document and related " +
        "to it. The note of the document doesn't change.";
    public const string Running = "An extended summary is being written: it goes on if you close this window.";
    public const string IndexRunning = "Updating the search index: wait until it ends.";

    // Several queued, one after another (T.3a, T24): the most of a user (DocumentProcessRules.MaxPerUser).
    public static readonly string TooMany =
        $"You already have {DocumentProcessRules.MaxPerUser} extended summaries, translations, period summaries or extractions queued or running: " +
        "wait until one ends.";

    /// <summary>What a new run would wait for (the estimate, T24): nothing if the AI queue is empty.</summary>
    public static string JobsAhead(int jobs) => jobs switch
    {
        <= 0 => "",
        1 => "It will start after 1 job of the AI queue.",
        _ => $"It will start after {jobs} jobs of the AI queue."
    };

    /// <summary>Of a run the assistant started (process_document, T24): where it waits, if it is queued; null if it started.</summary>
    public static string QueuedAs(DocumentProcessProgressDto run) =>
        run is { Phase: EnumDocumentProcessPhase.Queued }
            ? run.QueuePosition > 0 ? $"queued, number {run.QueuePosition} in the AI queue" : "queued in the AI queue"
            : null;

    // The translation (2.1b2).
    public const string TranslateTitle = "Translate document";
    public const string TranslateMenuItem = "Translate the whole document...";
    public const string Continue = "Continue";
    public const string TranslateLanguageHelp = "The language to translate it into.";
    public const string TranslateIntro =
        "The AI translates the whole document page by page into the text of a new note, next to the note of the document and related " +
        "to it. The note of the document doesn't change. If it stops, «Continue» goes on with it.";
    public const string TranslateRunning = "A translation is being written: it goes on if you close this window.";

    // The summary of a period (2.5b): the section «Period summary» of KNote Atlas.
    public const string PeriodTitle = "Period summary";
    public const string PeriodRunning = "A summary is being written: it goes on if you leave this page or close the window.";
    public const string SubjectHelp = "Empty: the period and the subject of the filters.";
    public const string PeriodLanguageHelp = "Empty: the language of the notes.";
    public const string ConceptAttributesLabel = "Concept attributes";
    public const string ConceptAttributesHelp = "The index «By concept» groups the notes by the values of these attributes, and the AI reads them.";
    public static string WordsHelp => $"From {PeriodSummaryRules.MinWords} to {PeriodSummaryRules.MaxWords:N0}.";

    // The extraction of knowledge (stage 5): the section «Extract knowledge» of KNote Atlas (5.2).
    public const string ExtractionTitle = "Extract knowledge";
    public const string ExtractionRunning = "An extraction is being written: it goes on if you leave this page or close the window.";

    // A card of the knowledge base (stage 5, «Write now»).
    public const string KnowledgeCardTitle = "Knowledge card";
    public const string KnowledgeCardRunning = "A card is being written: it goes on if you leave this page or close the window.";

    public static string TitleOf(EnumDocumentProcessKind kind) => kind switch
    {
        EnumDocumentProcessKind.Translate => TranslateTitle,
        EnumDocumentProcessKind.PeriodSummary => PeriodTitle,
        EnumDocumentProcessKind.Extraction => ExtractionTitle,
        EnumDocumentProcessKind.KnowledgeCard => KnowledgeCardTitle,
        _ => Title
    };

    public static string IntroOf(EnumDocumentProcessKind kind) => kind == EnumDocumentProcessKind.Translate ? TranslateIntro : Intro;

    public static string RunningOf(EnumDocumentProcessKind kind) => kind switch
    {
        EnumDocumentProcessKind.Translate => TranslateRunning,
        EnumDocumentProcessKind.PeriodSummary => PeriodRunning,
        EnumDocumentProcessKind.Extraction => ExtractionRunning,
        EnumDocumentProcessKind.KnowledgeCard => KnowledgeCardRunning,
        _ => Running
    };

    public static string LanguageHelpOf(EnumDocumentProcessKind kind) => kind == EnumDocumentProcessKind.Translate ? TranslateLanguageHelp : LanguageHelp;

    /// <summary>A translation not finished of the document, in a line: its language, how far it went and its note.</summary>
    public static string Unfinished(DocumentTranslationDto translation) =>
        $"Not finished: {translation.Language}, {Done(translation)} (note #{translation.NoteNumber}).";

    /// <summary>The question before starting a translation into the language of one not finished.</summary>
    public static string ContinueInstead(DocumentTranslationDto translation) =>
        $"There is a translation into {translation.Language} not finished (note #{translation.NoteNumber}, {Done(translation)}).\n\n" +
        "Continue it instead of starting another one? (No: start another one.)";

    /// <summary>Whether «Open the note» has a note to open: the summary or the translation done, or what was translated of one stopped.</summary>
    public static bool HasNote(DocumentProcessProgressDto progress) =>
        progress?.NoteId != null && (progress.Phase == EnumDocumentProcessPhase.Completed
            || (progress.Kind == EnumDocumentProcessKind.Translate && progress.Phase is EnumDocumentProcessPhase.Canceled or EnumDocumentProcessPhase.Failed));

    private static string Done(DocumentTranslationDto translation) =>
        translation.Paged
            ? (translation.NextPage ?? 1) > 1 ? $"pages 1–{translation.NextPage - 1} of {translation.PagesCount}" : $"part of the page 1 of {translation.PagesCount}"
            : $"{translation.NextPart} of {translation.Parts} parts";

    // The languages offered (any other can be written).
    public static IReadOnlyList<string> Languages { get; } = new[] { "English", "Spanish", "French", "German", "Italian", "Portuguese" };

    public static IReadOnlyList<EnumSummaryLength> Lengths { get; } = new[] { EnumSummaryLength.Short, EnumSummaryLength.Medium, EnumSummaryLength.Long };

    public static string LengthText(EnumSummaryLength length) => length switch
    {
        EnumSummaryLength.Short => $"Short (about {(int)length} words)",
        EnumSummaryLength.Long => $"Long (about {(int)length:N0} words)",
        _ => $"Medium (about {(int)length} words)"
    };

    /// <summary>What the estimate says, line by line.</summary>
    public static List<string> EstimateLines(DocumentProcessEstimateDto estimate, string providerName)
    {
        if (estimate.Kind == EnumDocumentProcessKind.PeriodSummary)
            return PeriodEstimateLines(estimate, providerName);
        if (estimate.Kind == EnumDocumentProcessKind.Extraction)
            return ExtractionEstimateLines(estimate, providerName);
        if (estimate.Kind == EnumDocumentProcessKind.KnowledgeCard)
            return CardEstimateLines(estimate, providerName);
        var lines = new List<string>
        {
            estimate.Paged
                ? $"{estimate.Pages} pages, {estimate.Characters:N0} characters: {Calls(estimate.Calls)} to the model."
                : $"{estimate.Characters:N0} characters: {Calls(estimate.Calls)} to the model.",
            estimate.Seconds is double seconds ? $"About {Duration(seconds)} with {estimate.Model}."
                : $"{estimate.Model}: no time yet, its first {(estimate.Kind == EnumDocumentProcessKind.Translate ? "translation" : "extended summary")} will say its pace."
        };
        if (estimate.FromPage is int fromPage)
            lines.Insert(0, $"It goes on from the page {fromPage}.");
        if (estimate.MissingPages?.Count > 0)
            lines.Add(MissingPages(estimate.MissingPages));
        if (estimate.IsPaid)
            lines.Add($"The whole document is sent to {providerName ?? "the provider"}, which charges for it.");
        if (estimate.JobsAhead > 0)
            lines.Add(JobsAhead(estimate.JobsAhead));
        return lines;
    }

    // A card of the knowledge base (5.4): the notes it reads (none: only the card as it is, one call), the calls, the time and, of a paid
    // model, that the notes are sent.
    private static List<string> CardEstimateLines(DocumentProcessEstimateDto estimate, string providerName)
    {
        var lines = new List<string>
        {
            estimate.Notes == 0 ? $"No note to read: {Calls(estimate.Calls)} to the model."
                : $"{(estimate.Notes == 1 ? "1 note" : $"{estimate.Notes:N0} notes")} to read, {estimate.Characters:N0} characters: {Calls(estimate.Calls)} to the model.",
            estimate.Seconds is double seconds ? $"About {Duration(seconds)} with {estimate.Model}." : $"{estimate.Model}: no time yet."
        };
        if (estimate.IsPaid)
            lines.Add($"The notes are sent to {providerName ?? "the provider"}, which charges for it.");
        if (estimate.JobsAhead > 0)
            lines.Add(JobsAhead(estimate.JobsAhead));
        return lines;
    }

    // A period summary: its notes, the doubtful ones asked first, the calls, the time and, of a paid model, that the notes are sent.
    private static List<string> PeriodEstimateLines(DocumentProcessEstimateDto estimate, string providerName)
    {
        var lines = new List<string>
        {
            $"{(estimate.Notes == 1 ? "1 note" : $"{estimate.Notes:N0} notes")}, {estimate.Characters:N0} characters, " +
                $"{(estimate.Sections == 1 ? "1 part" : $"{estimate.Sections} parts")} in «What happened»: {Calls(estimate.Calls)} to the model.",
            estimate.Seconds is double seconds ? $"About {Duration(seconds)} with {estimate.Model}."
                : $"{estimate.Model}: no time yet, its first period summary will say its pace."
        };
        if (estimate.DoubtfulToClassify > 0)
            lines.Insert(1, $"First, the AI is asked about {(estimate.DoubtfulToClassify == 1 ? "1 doubtful note" : $"{estimate.DoubtfulToClassify} doubtful notes")} (in those calls).");
        if (estimate.IsPaid)
            lines.Add($"The notes are sent to {providerName ?? "the provider"}, which charges for it.");
        if (estimate.JobsAhead > 0)
            lines.Add(JobsAhead(estimate.JobsAhead));
        return lines;
    }

    // An extraction (stage 5): its concepts, the notes it reads of the ones found, why not by meaning, the calls, the time and, of a
    // paid model, that the notes are sent.
    private static List<string> ExtractionEstimateLines(DocumentProcessEstimateDto estimate, string providerName)
    {
        var prepared = estimate.Extraction ?? new ExtractionPreparedDto();
        var lines = new List<string>();
        var concepts = prepared.Concepts ?? new List<ExtractionConceptDto>();
        if (concepts.Count > 0)
            lines.Add($"Concepts: {string.Join(", ", concepts.Select(c => $"«{c.Name}»"))}.");
        if (!string.IsNullOrWhiteSpace(prepared.MeaningNotUsed))
            lines.Add($"Searched only by words: {prepared.MeaningNotUsed.Trim()}");
        else if (prepared.IndexBeingUpdated)
            lines.Add("The search index is being updated: the newest changes may not be found yet.");
        if (estimate.Notes == 0)
        {
            lines.Add(ExtractionSourceRules.NoSources);
            return lines;
        }

        var found = prepared.Sources?.Count ?? 0;
        var read = $"{(estimate.Notes == 1 ? "1 note" : $"{estimate.Notes:N0} notes")} to read of {found:N0} found";
        if (prepared.OverTheLimit > 0)
            read += $" ({prepared.OverTheLimit:N0} left out by the limit of {ExtractionSourceRules.MaxSources})";
        lines.Add($"{read}, {estimate.Characters:N0} characters: {Calls(estimate.Calls)} to the model.");
        if (prepared.ConceptsWithoutSources?.Count > 0)
            lines.Add($"Searching for {string.Join(", ", prepared.ConceptsWithoutSources.Select(c => $"«{c}»"))} found no note.");
        lines.Add(estimate.Seconds is double seconds ? $"About {Duration(seconds)} with {estimate.Model}."
            : $"{estimate.Model}: no time yet, its first period summary or extraction will say its pace.");
        if (estimate.IsPaid)
            lines.Add($"The notes are sent to {providerName ?? "the provider"}, which charges for it.");
        if (estimate.JobsAhead > 0)
            lines.Add(JobsAhead(estimate.JobsAhead));
        return lines;
    }

    public static string MissingPages(IReadOnlyCollection<int> pages) =>
        $"Scanned pages without text are left out ({pages.Count}: {LongDocumentRules.Ranges(pages)}). Transcribe them first to include them too.";

    /// <summary>How the summary goes, in a line.</summary>
    public static string Progress(DocumentProcessProgressDto progress)
    {
        if (progress == null)
            return "";
        var what = progress.Phase switch
        {
            EnumDocumentProcessPhase.Queued => progress.QueuePosition > 0 ? $"Waiting in the queue ({progress.QueuePosition})" : "Waiting in the queue",
            EnumDocumentProcessPhase.Preparing => progress.Kind switch
            {
                EnumDocumentProcessKind.PeriodSummary => "Preparing the notes",
                EnumDocumentProcessKind.Extraction or EnumDocumentProcessKind.KnowledgeCard => "Preparing",
                _ => "Preparing the document"
            },
            EnumDocumentProcessPhase.FindingSources => progress.Kind == EnumDocumentProcessKind.KnowledgeCard
                ? "Finding the notes of the card" : "Finding the notes about the request",
            EnumDocumentProcessPhase.Classifying => $"Asking the AI about the doubtful notes: {progress.CallsDone} of {progress.CallsTotal}",
            EnumDocumentProcessPhase.Reading => progress.Kind is EnumDocumentProcessKind.PeriodSummary or EnumDocumentProcessKind.Extraction
                or EnumDocumentProcessKind.KnowledgeCard
                ? $"Reading the notes: {progress.CallsDone} of {progress.CallsTotal}"
                : $"Reading the document: {progress.CallsDone} of {progress.CallsTotal}",
            EnumDocumentProcessPhase.Joining => $"Joining its notes: {progress.CallsDone} of {progress.CallsTotal}",
            EnumDocumentProcessPhase.Writing => progress.Kind == EnumDocumentProcessKind.PeriodSummary
                ? $"Writing the summary: {progress.CallsDone} of {progress.CallsTotal}" : progress.Kind == EnumDocumentProcessKind.Extraction
                ? "Writing the extraction" : progress.Kind == EnumDocumentProcessKind.KnowledgeCard ? "Writing the card" : "Writing the extended summary",
            EnumDocumentProcessPhase.Saving => "Saving the note",
            EnumDocumentProcessPhase.Translating => progress.Page is int page
                ? $"Translating: page {page} of {progress.PagesCount}"
                : $"Translating: part {Math.Min(progress.CallsDone + 1, progress.CallsTotal)} of {progress.CallsTotal}",
            EnumDocumentProcessPhase.Completed => progress.NoteNumber is int number
                ? $"Done: the {What(progress)} is in the note #{number}." : "Done.",
            EnumDocumentProcessPhase.Canceled => progress.NoteNumber is int kept
                ? $"Canceled: what was translated is in the note #{kept}; «Continue» goes on with it." : "Canceled: nothing was kept.",
            EnumDocumentProcessPhase.Failed => progress.NoteNumber is int partial
                ? $"It failed: {progress.Message} What was translated is in the note #{partial}."
                : $"It failed: {progress.Message}",
            _ => progress.Phase.ToString()
        };
        if (!progress.IsFinished && progress.RemainingSeconds is double remaining && remaining >= 1)
            what += $" · about {Duration(remaining)} left";
        return what;
    }

    /// <summary>The share done (0 to 1) of a summary going on.</summary>
    public static double Share(DocumentProcessProgressDto progress) =>
        progress == null || progress.CallsTotal <= 0 ? 0 : Math.Min(1, (double)progress.CallsDone / progress.CallsTotal);

    public static string Duration(double seconds) =>
        seconds < 90 ? $"{Math.Max(1, Math.Round(seconds)):0} s"
        : seconds < 5400 ? $"{Math.Round(seconds / 60):0} min"
        : $"{seconds / 3600:0.#} h";

    private static string Calls(int calls) => calls == 1 ? "1 call" : $"{calls} calls";

    private static string What(DocumentProcessProgressDto progress) => progress.Kind switch
    {
        EnumDocumentProcessKind.Translate => "translation",
        EnumDocumentProcessKind.PeriodSummary => "summary",
        EnumDocumentProcessKind.Extraction => "extraction",
        EnumDocumentProcessKind.KnowledgeCard => "card",
        _ => "extended summary"
    };
}
