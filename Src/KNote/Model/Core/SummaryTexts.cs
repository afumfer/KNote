using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The texts of the summary (2.1a2) and of the translation (2.1b2) of a long document in both apps (KNote Atlas, stage 2): the window or
/// dialog «Extended summary» / «Translate document», its estimate and its progress. In English, as KNote's interface.
/// </summary>
public static class SummaryTexts
{
    public static string Title => KntTexts.Summary_ExtendedSummary;
    public static string MenuItem => KntTexts.Summary_ExtendedSummaryOfTheDocument;
    public static string Estimate => KntTexts.Summary_Estimate;
    public static string Generate => KntTexts.Summary_Generate;
    public static string Cancel => KntTexts.Job_Cancel;
    public static string OpenNote => KntTexts.Summary_OpenTheNote;
    public static string TranscribeFirst => KntTexts.Summary_TranscribeThemFirst;
    public static string LanguageHelp => KntTexts.Summary_EmptyTheLanguageOfTheDocument;
    public static string Intro => KntTexts.Summary_TheAIReadsTheWholeDocument;
    public static string Running => KntTexts.Summary_AnExtendedSummaryIsBeingWritten;
    public static string IndexRunning => KntTexts.Summary_UpdatingTheSearchIndexWaitUntil;

    // Several queued, one after another (T.3a, T24): the most of a user (DocumentProcessRules.MaxPerUser).
    public static string TooMany => string.Format(KntTexts.Summary_YouAlreadyHaveExtendedSummariesTranslations, DocumentProcessRules.MaxPerUser);

    /// <summary>What a new run would wait for (the estimate, T24): nothing if the AI queue is empty.</summary>
    public static string JobsAhead(int jobs) => jobs switch
    {
        <= 0 => "",
        1 => KntTexts.Summary_ItWillStartAfter1Job,
        _ => string.Format(KntTexts.Summary_ItWillStartAfterJobsOf, jobs)
    };

    /// <summary>Of a run the assistant started (process_document, T24): where it waits, if it is queued; null if it started.</summary>
    public static string QueuedAs(DocumentProcessProgressDto run) =>
        run is { Phase: EnumDocumentProcessPhase.Queued }
            ? run.QueuePosition > 0 ? string.Format(KntTexts.Summary_QueuedNumberInTheAIQueue, run.QueuePosition) : KntTexts.Summary_QueuedInTheAIQueue
            : null;

    // The translation (2.1b2).
    public static string TranslateTitle => KntTexts.Summary_TranslateDocument;
    public static string TranslateMenuItem => KntTexts.Summary_TranslateTheWholeDocument;
    public static string Continue => KntTexts.Summary_Continue;
    public static string TranslateLanguageHelp => KntTexts.Summary_TheLanguageToTranslateItInto;
    public static string TranslateIntro => KntTexts.Summary_TheAITranslatesTheWholeDocument;
    public static string TranslateRunning => KntTexts.Summary_ATranslationIsBeingWrittenIt;

    // The summary of a period (2.5b): the section «Period summary» of KNote Atlas.
    public static string PeriodTitle => KntTexts.Summary_PeriodSummary;
    public static string PeriodRunning => KntTexts.Summary_ASummaryIsBeingWrittenIt;
    public static string SubjectHelp => KntTexts.Summary_EmptyThePeriodAndTheSubject;
    public static string PeriodLanguageHelp => KntTexts.Summary_EmptyTheLanguageOfTheNotes;
    public static string ConceptAttributesLabel => KntTexts.Summary_ConceptAttributes;
    public static string ConceptAttributesHelp => KntTexts.Summary_TheIndexByConceptGroupsThe;
    public static string WordsHelp => string.Format(KntTexts.Summary_FromTo, PeriodSummaryRules.MinWords, PeriodSummaryRules.MaxWords);

    // The extraction of knowledge (stage 5): the section «Extract knowledge» of KNote Atlas (5.2).
    public static string ExtractionTitle => KntTexts.Summary_ExtractKnowledge;
    public static string ExtractionRunning => KntTexts.Summary_AnExtractionIsBeingWrittenIt;

    // A card of the knowledge base (stage 5, «Write now»).
    public static string KnowledgeCardTitle => KntTexts.Summary_KnowledgeCard;
    public static string KnowledgeCardRunning => KntTexts.Summary_ACardIsBeingWrittenIt;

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
        string.Format(KntTexts.Summary_NotFinishedNote, translation.Language, Done(translation), translation.NoteNumber);

    /// <summary>The question before starting a translation into the language of one not finished.</summary>
    public static string ContinueInstead(DocumentTranslationDto translation) =>
        string.Format(KntTexts.Summary_ThereIsATranslationIntoNot, translation.Language, translation.NoteNumber, Done(translation));

    /// <summary>Whether «Open the note» has a note to open: the summary or the translation done, or what was translated of one stopped.</summary>
    public static bool HasNote(DocumentProcessProgressDto progress) =>
        progress?.NoteId != null && (progress.Phase == EnumDocumentProcessPhase.Completed
            || (progress.Kind == EnumDocumentProcessKind.Translate && progress.Phase is EnumDocumentProcessPhase.Canceled or EnumDocumentProcessPhase.Failed));

    private static string Done(DocumentTranslationDto translation) =>
        translation.Paged
            ? (translation.NextPage ?? 1) > 1 ? string.Format(KntTexts.Summary_Pages1Of, translation.NextPage - 1, translation.PagesCount) : string.Format(KntTexts.Summary_PartOfThePage1Of, translation.PagesCount)
            : string.Format(KntTexts.Summary_OfParts, translation.NextPart, translation.Parts);

    // The languages offered (any other can be written).
    public static IReadOnlyList<string> Languages { get; } = new[] { "English", "Spanish", "French", "German", "Italian", "Portuguese" };

    public static IReadOnlyList<EnumSummaryLength> Lengths { get; } = new[] { EnumSummaryLength.Short, EnumSummaryLength.Medium, EnumSummaryLength.Long };

    public static string LengthText(EnumSummaryLength length) => length switch
    {
        EnumSummaryLength.Short => string.Format(KntTexts.Summary_ShortAboutWords, (int)length),
        EnumSummaryLength.Long => string.Format(KntTexts.Summary_LongAboutWords, (int)length),
        _ => string.Format(KntTexts.Summary_MediumAboutWords, (int)length)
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
                ? string.Format(KntTexts.Summary_PagesCharactersToTheModel, estimate.Pages, estimate.Characters, Calls(estimate.Calls))
                : string.Format(KntTexts.Summary_CharactersToTheModel, estimate.Characters, Calls(estimate.Calls)),
            estimate.Seconds is double seconds ? string.Format(KntTexts.Summary_AboutWith, Duration(seconds), estimate.Model)
                : estimate.Kind == EnumDocumentProcessKind.Translate ? string.Format(KntTexts.Summary_NoTimeYetItsFirstTranslation, estimate.Model) : string.Format(KntTexts.Summary_NoTimeYetItsFirstExtended, estimate.Model)
        };
        if (estimate.FromPage is int fromPage)
            lines.Insert(0, string.Format(KntTexts.Summary_ItGoesOnFromThePage, fromPage));
        if (estimate.MissingPages?.Count > 0)
            lines.Add(MissingPages(estimate.MissingPages));
        if (estimate.IsPaid)
            lines.Add(providerName == null ? KntTexts.Summary_TheWholeDocumentIsSentTo : string.Format(KntTexts.Summary_TheWholeDocumentIsSentTo2, providerName));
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
            estimate.Notes == 0 ? string.Format(KntTexts.Summary_NoNoteToReadToThe, Calls(estimate.Calls))
                : string.Format(KntTexts.Summary_ToReadCharactersToTheModel, Notes(estimate.Notes), estimate.Characters, Calls(estimate.Calls)),
            estimate.Seconds is double seconds ? string.Format(KntTexts.Summary_AboutWith, Duration(seconds), estimate.Model) : string.Format(KntTexts.Summary_NoTimeYet, estimate.Model)
        };
        if (estimate.IsPaid)
            lines.Add(NotesSent(providerName));
        if (estimate.JobsAhead > 0)
            lines.Add(JobsAhead(estimate.JobsAhead));
        return lines;
    }

    // A period summary: its notes, the doubtful ones asked first, the calls, the time and, of a paid model, that the notes are sent.
    private static List<string> PeriodEstimateLines(DocumentProcessEstimateDto estimate, string providerName)
    {
        var lines = new List<string>
        {
            string.Format(KntTexts.Summary_CharactersInWhatHappenedToThe, Notes(estimate.Notes), estimate.Characters, Parts(estimate.Sections), Calls(estimate.Calls)),
            estimate.Seconds is double seconds ? string.Format(KntTexts.Summary_AboutWith, Duration(seconds), estimate.Model)
                : string.Format(KntTexts.Summary_NoTimeYetItsFirstPeriod, estimate.Model)
        };
        if (estimate.DoubtfulToClassify > 0)
            lines.Insert(1, estimate.DoubtfulToClassify == 1 ? KntTexts.Summary_FirstTheAIIsAskedAbout : string.Format(KntTexts.Summary_FirstTheAIIsAskedAbout2, estimate.DoubtfulToClassify));
        if (estimate.IsPaid)
            lines.Add(NotesSent(providerName));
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
        {
            var names = string.Join(", ", concepts.Select(c => $"«{c.Name}»"));
            lines.Add(string.Format(KntTexts.Summary_Concepts, names));
        }
        if (!string.IsNullOrWhiteSpace(prepared.MeaningNotUsed))
            lines.Add(string.Format(KntTexts.Summary_SearchedOnlyByWords, prepared.MeaningNotUsed.Trim()));
        else if (prepared.IndexBeingUpdated)
            lines.Add(KntTexts.Summary_TheSearchIndexIsBeingUpdated);
        if (estimate.Notes == 0)
        {
            lines.Add(ExtractionSourceRules.NoSources);
            return lines;
        }

        var found = prepared.Sources?.Count ?? 0;
        var read = string.Format(KntTexts.Summary_ToReadOfFound, Notes(estimate.Notes), found);
        if (prepared.OverTheLimit > 0)
            read += string.Format(KntTexts.Summary_LeftOutByTheLimitOf, prepared.OverTheLimit, ExtractionSourceRules.MaxSources);
        lines.Add(string.Format(KntTexts.Summary_CharactersToTheModel2, read, estimate.Characters, Calls(estimate.Calls)));
        if (prepared.ConceptsWithoutSources?.Count > 0)
        {
            var names = string.Join(", ", prepared.ConceptsWithoutSources.Select(c => $"«{c}»"));
            lines.Add(string.Format(KntTexts.Summary_SearchingForFoundNoNote, names));
        }
        lines.Add(estimate.Seconds is double seconds ? string.Format(KntTexts.Summary_AboutWith, Duration(seconds), estimate.Model)
            : string.Format(KntTexts.Summary_NoTimeYetItsFirstPeriod2, estimate.Model));
        if (estimate.IsPaid)
            lines.Add(NotesSent(providerName));
        if (estimate.JobsAhead > 0)
            lines.Add(JobsAhead(estimate.JobsAhead));
        return lines;
    }

    public static string MissingPages(IReadOnlyCollection<int> pages) =>
        string.Format(KntTexts.Summary_ScannedPagesWithoutTextAreLeft, pages.Count, LongDocumentRules.Ranges(pages));

    /// <summary>How the summary goes, in a line.</summary>
    public static string Progress(DocumentProcessProgressDto progress)
    {
        if (progress == null)
            return "";
        var what = progress.Phase switch
        {
            EnumDocumentProcessPhase.Queued => progress.QueuePosition > 0 ? string.Format(KntTexts.Summary_WaitingInTheQueue, progress.QueuePosition) : KntTexts.Summary_WaitingInTheQueue2,
            EnumDocumentProcessPhase.Preparing => progress.Kind switch
            {
                EnumDocumentProcessKind.PeriodSummary => KntTexts.Summary_PreparingTheNotes,
                EnumDocumentProcessKind.Extraction or EnumDocumentProcessKind.KnowledgeCard => KntTexts.Summary_Preparing,
                _ => KntTexts.Summary_PreparingTheDocument
            },
            EnumDocumentProcessPhase.FindingSources => progress.Kind == EnumDocumentProcessKind.KnowledgeCard
                ? KntTexts.Summary_FindingTheNotesOfTheCard : KntTexts.Summary_FindingTheNotesAboutTheRequest,
            EnumDocumentProcessPhase.Classifying => string.Format(KntTexts.Summary_AskingTheAIAboutTheDoubtful, progress.CallsDone, progress.CallsTotal),
            EnumDocumentProcessPhase.Reading => progress.Kind is EnumDocumentProcessKind.PeriodSummary or EnumDocumentProcessKind.Extraction
                or EnumDocumentProcessKind.KnowledgeCard
                ? string.Format(KntTexts.Summary_ReadingTheNotesOf, progress.CallsDone, progress.CallsTotal)
                : string.Format(KntTexts.Summary_ReadingTheDocumentOf, progress.CallsDone, progress.CallsTotal),
            EnumDocumentProcessPhase.Joining => string.Format(KntTexts.Summary_JoiningItsNotesOf, progress.CallsDone, progress.CallsTotal),
            EnumDocumentProcessPhase.Writing => progress.Kind == EnumDocumentProcessKind.PeriodSummary
                ? string.Format(KntTexts.Summary_WritingTheSummaryOf, progress.CallsDone, progress.CallsTotal) : progress.Kind == EnumDocumentProcessKind.Extraction
                ? KntTexts.Summary_WritingTheExtraction : progress.Kind == EnumDocumentProcessKind.KnowledgeCard ? KntTexts.Summary_WritingTheCard : KntTexts.Summary_WritingTheExtendedSummary,
            EnumDocumentProcessPhase.Saving => KntTexts.Summary_SavingTheNote,
            EnumDocumentProcessPhase.Translating => progress.Page is int page
                ? string.Format(KntTexts.Summary_TranslatingPageOf, page, progress.PagesCount)
                : string.Format(KntTexts.Summary_TranslatingPartOf, Math.Min(progress.CallsDone + 1, progress.CallsTotal), progress.CallsTotal),
            EnumDocumentProcessPhase.Completed => progress.NoteNumber is int number
                ? DoneIn(progress, number) : "Done.",
            EnumDocumentProcessPhase.Canceled => progress.NoteNumber is int kept
                ? string.Format(KntTexts.Summary_CanceledWhatWasTranslatedIsIn, kept) : KntTexts.Summary_CanceledNothingWasKept,
            EnumDocumentProcessPhase.Failed => progress.NoteNumber is int partial
                ? string.Format(KntTexts.Summary_ItFailedWhatWasTranslatedIs, progress.Message, partial)
                : string.Format(KntTexts.Summary_ItFailed, progress.Message),
            _ => progress.Phase.ToString()
        };
        if (!progress.IsFinished && progress.RemainingSeconds is double remaining && remaining >= 1)
            what += string.Format(KntTexts.Summary_AboutLeft, Duration(remaining));
        return what;
    }

    /// <summary>The share done (0 to 1) of a summary going on.</summary>
    public static double Share(DocumentProcessProgressDto progress) =>
        progress == null || progress.CallsTotal <= 0 ? 0 : Math.Min(1, (double)progress.CallsDone / progress.CallsTotal);

    public static string Duration(double seconds) =>
        seconds < 90 ? $"{Math.Max(1, Math.Round(seconds)):0} s"
        : seconds < 5400 ? string.Format(KntTexts.Summary_Min, Math.Round(seconds / 60))
        : $"{seconds / 3600:0.#} h";

    private static string Calls(int calls) => calls == 1 ? KntTexts.Summary_1Call : string.Format(KntTexts.Summary_Calls, calls);

    private static string Notes(int notes) => notes == 1 ? KntTexts.Summary_1Note : string.Format(KntTexts.Summary_Notes, notes);

    private static string Parts(int parts) => parts == 1 ? KntTexts.Summary_1Part : string.Format(KntTexts.Summary_Parts, parts);

    private static string NotesSent(string providerName) =>
        providerName == null ? KntTexts.Summary_TheNotesAreSentToThe : string.Format(KntTexts.Summary_TheNotesAreSentToWhich, providerName);

    private static string DoneIn(DocumentProcessProgressDto progress, int number) => progress.Kind switch
    {
        EnumDocumentProcessKind.Translate => string.Format(KntTexts.Summary_DoneTheTranslationIsInThe, number),
        EnumDocumentProcessKind.PeriodSummary => string.Format(KntTexts.Summary_DoneTheSummaryIsInThe, number),
        EnumDocumentProcessKind.Extraction => string.Format(KntTexts.Summary_DoneTheExtractionIsInThe, number),
        EnumDocumentProcessKind.KnowledgeCard => string.Format(KntTexts.Summary_DoneTheCardIsInThe, number),
        _ => string.Format(KntTexts.Summary_DoneTheExtendedSummaryIsIn, number)
    };
}
