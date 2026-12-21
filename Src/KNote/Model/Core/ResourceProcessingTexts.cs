using System.Collections.Generic;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// What the two apps say of «Process pending resources» (KNote Atlas, stage 4, D10) and of «Describe with AI» in a note: its
/// status, the question before a run and its progress, so that the Web and ClientWin show the same.
/// </summary>
public static class ResourceProcessingTexts
{
    public static string Title => KntTexts.Job_ProcessPendingResources;
    public static string DescribeWithAi => KntTexts.ResourceProcessing_DescribeWithAI;

    public static string Description => KntTexts.ResourceProcessing_TheAIDescribesThePhotosAnd;

    public static string PhotosOption => KntTexts.ResourceProcessing_PhotosDescribeThem;
    public static string DocumentsOption => KntTexts.ResourceProcessing_DocumentsReadTheirTextAndWrite;
    public static string ScannedPagesOption => KntTexts.ResourceProcessing_ScannedPagesTranscribeThemSlowSome;
    public static string OcrPagesOption => KntTexts.ResourceProcessing_AlsoThePagesWithTheText;

    // The choice for the descriptions written by people that are not locked (the same as «Describe with AI» in a note).
    public static string PersonChoiceSkip => KntTexts.ResourceProcessing_LeaveThemAsTheyAreNot;
    public static string PersonChoiceLock => KntTexts.ResourceProcessing_KeepThemAndLockThem;
    public static string PersonChoiceReplace => KntTexts.ResourceProcessing_ReplaceThemWithTheAIS;

    public static string Counts(ResourceProcessingStatusDto status) =>
        string.Format(KntTexts.ResourceProcessing_PhotosWithoutADescriptionOfTheir, status.PendingPhotos, status.PersonPhotos, status.PendingDocuments, status.PersonDocuments, status.DocumentsToRead, status.PendingPages) + (status.OcrPages > 0 ? string.Format(KntTexts.ResourceProcessing_WithAnOCRLayer, status.OcrPages) : "") +
        (status.ScannedDocuments > 0 ? string.Format(KntTexts.ResourceProcessing_In, Documents(status.ScannedDocuments)) : ".");

    // Null before the first run.
    public static string LastRun(ResourceProcessingStatusDto status)
    {
        if (status.LastRunDateTime == null)
            return null;
        var paces = new List<string>();
        if (status.SecondsPerPhoto is double photo)
            paces.Add(string.Format(KntTexts.ResourceProcessing_PerPhoto, SemanticIndexTexts.Duration(photo)));
        if (status.SecondsPerDocument is double document)
            paces.Add(string.Format(KntTexts.ResourceProcessing_PerDocument, SemanticIndexTexts.Duration(document)));
        if (status.SecondsPerPage is double page)
            paces.Add(string.Format(KntTexts.ResourceProcessing_PerPage, SemanticIndexTexts.Duration(page)));
        return string.Format(KntTexts.ResourceProcessing_LastRun, status.LastRunDateTime.Value) + (paces.Count > 0 ? " · " + string.Join(" · ", paces) : "");
    }

    /// <summary>The resources with a description a person wrote and didn't lock (the question of the choice), or null if none.</summary>
    public static string PersonDescriptions(int photos, int documents)
    {
        if (photos + documents == 0)
            return null;
        var what = photos > 0 && documents > 0 ? string.Format(KntTexts.ResourceProcessing_And, Photos(photos), Documents(documents))
            : photos > 0 ? Photos(photos) : Documents(documents);
        return photos + documents == 1
            ? string.Format(KntTexts.ResourceProcessing_HasADescriptionWrittenByA, what)
            : string.Format(KntTexts.ResourceProcessing_HaveADescriptionWrittenByA, what);
    }

    /// <summary>
    /// The photos, the documents and the scanned pages a run would describe, summarize and transcribe with these options (the
    /// pages of the documents not read yet are known once they are read).
    /// </summary>
    public static (int Photos, int Documents, int Pages) ToProcess(ResourceProcessingStatusDto status, ResourceProcessingOptionsDto options)
    {
        var replace = options.PersonDescriptions == EnumPersonDescriptions.Replace;
        return (options.Photos ? status.PendingPhotos + (replace ? status.PersonPhotos : 0) : 0,
            options.Documents ? status.PendingDocuments + (replace ? status.PersonDocuments : 0) : 0,
            options.ScannedPages ? status.PendingPages - (options.OcrPages ? 0 : status.OcrPages) : 0);
    }

    /// <summary>Whether a run has something to do with these options (to describe, to summarize, to transcribe, to read or to lock).</summary>
    public static bool HasWork(ResourceProcessingStatusDto status, ResourceProcessingOptionsDto options)
    {
        var (photos, documents, pages) = ToProcess(status, options);
        var toLock = options.PersonDescriptions == EnumPersonDescriptions.Lock
            && ((options.Photos ? status.PersonPhotos : 0) + (options.Documents ? status.PersonDocuments : 0)) > 0;
        return photos + documents + pages > 0 || toLock || (options.Documents || options.ScannedPages) && status.DocumentsToRead > 0;
    }

    /// <summary>
    /// What a run is going to do, before it starts: how many photos and documents, with which model, how long and, with a paid
    /// model, that they are sent.
    /// </summary>
    public static string RunConfirmation(ResourceProcessingStatusDto status, ResourceProcessingOptionsDto options, ResourceDescriberDto describer)
    {
        var (photos, documents, pages) = ToProcess(status, options);
        var parts = new List<string>();
        if (photos > 0)
            parts.Add(string.Format(KntTexts.ResourceProcessing_Describes, Photos(photos)));
        if (pages > 0)
            parts.Add(string.Format(KntTexts.ResourceProcessing_Transcribes, Pages(pages)));
        if (documents > 0)
            parts.Add(string.Format(KntTexts.ResourceProcessing_WritesTheShortSummaryOf, Documents(documents)));
        var ai = parts.Count > 0 ? string.Format(KntTexts.ResourceProcessing_TheAIWithTheModel, Join(parts), describer.Model) : "";
        var read = (options.Documents || options.ScannedPages) && status.DocumentsToRead > 0
            ? string.Format(KntTexts.ResourceProcessing_KNoteReadsTheTextOfFirst, Documents(status.DocumentsToRead))
                + (options.ScannedPages ? KntTexts.ResourceProcessing_AndTheirScannedPagesAreTranscribed : ".")
            : "";
        var estimate = parts.Count > 0
            && ResourceProcessingRules.EstimateSeconds(photos, status.SecondsPerPhoto, documents, status.SecondsPerDocument,
                pages, status.SecondsPerPage) is double seconds
            ? string.Format(KntTexts.ResourceProcessing_ItShouldTakeAbout, SemanticIndexTexts.Duration(seconds))
            : "";
        var toLock = (options.Photos ? status.PersonPhotos : 0) + (options.Documents ? status.PersonDocuments : 0);
        var locked = options.PersonDescriptions == EnumPersonDescriptions.Lock && toLock > 0
            ? string.Format(KntTexts.ResourceProcessing_DescriptionsWrittenByPeopleAreLocked, toLock)
            : "";
        var sent = new List<string>();
        if (photos > 0)
            sent.Add("photos");
        if (pages > 0)
            sent.Add("pages");
        if (documents > 0)
            sent.Add("documents");
        var paid = describer.IsPaid && parts.Count > 0
            ? string.Format(KntTexts.ResourceProcessing_IsAPaidModelTheseAre, describer.Model, Join(sent))
            : "";
        return string.Format(KntTexts.ResourceProcessing_YouCanGoOnWorkingMeanwhile, ai, read, estimate, locked, paid).Trim();
    }

    public static string Progress(ResourceProcessingProgressDto progress) => progress.Phase switch
    {
        EnumResourceProcessingPhase.Queued => KntTexts.Job_Queued + (progress.QueuePosition > 0 ? string.Format(KntTexts.ResourceProcessing_Position, progress.QueuePosition) : "")
            + KntTexts.ResourceProcessing_OneRunOfKNoteAtlasAt,
        EnumResourceProcessingPhase.Preparing => KntTexts.ResourceProcessing_Preparing,
        EnumResourceProcessingPhase.Processing => progress.Step switch
        {
            EnumResourceProcessingStep.ReadingDocuments => string.Format(KntTexts.ResourceProcessing_ReadingDocumentsOf, progress.DocumentsReadDone, progress.DocumentsToReadTotal),
            EnumResourceProcessingStep.Pages => string.Format(KntTexts.ResourceProcessing_TranscribingScannedPagesOf, progress.PagesDone, progress.PagesTotal),
            EnumResourceProcessingStep.Documents => string.Format(KntTexts.ResourceProcessing_ShortSummariesOfDocumentsOf, progress.DocumentsDone, progress.DocumentsTotal),
            _ => string.Format(KntTexts.ResourceProcessing_DescribingPhotosOf, progress.PhotosDone, progress.PhotosTotal)
        } + (progress.RemainingSeconds is double left && left > 0 ? string.Format(KntTexts.Summary_AboutLeft, SemanticIndexTexts.Duration(left)) : ""),
        EnumResourceProcessingPhase.Completed => string.Format(KntTexts.ResourceProcessing_DoneIn, Done(progress), SemanticIndexTexts.Duration(progress.ElapsedSeconds)) + Extra(progress) + ".",
        EnumResourceProcessingPhase.Canceled => string.Format(KntTexts.ResourceProcessing_CanceledAfterWhatIsDoneIs, Done(progress), Extra(progress)),
        _ => string.Format(KntTexts.ResourceProcessing_Failed, progress.Message)
    };

    /// <summary>The value and the maximum of the progress bar of the step being done.</summary>
    public static (int Value, int Max) Bar(ResourceProcessingProgressDto progress) => progress.Step switch
    {
        EnumResourceProcessingStep.ReadingDocuments => (progress.DocumentsReadDone, progress.DocumentsToReadTotal),
        EnumResourceProcessingStep.Pages => (progress.PagesDone, progress.PagesTotal),
        EnumResourceProcessingStep.Documents => (progress.DocumentsDone, progress.DocumentsTotal),
        _ => (progress.PhotosDone, progress.PhotosTotal)
    };

    public static string Errors(ResourceProcessingProgressDto progress) =>
        progress.ErrorsCount == 0 ? null : progress.ErrorsCount == 1 ? KntTexts.ResourceProcessing_1ResourceFailedTriedAgainIn
            : string.Format(KntTexts.ResourceProcessing_ResourcesFailedTriedAgainInThe, progress.ErrorsCount);

    private static string Done(ResourceProcessingProgressDto progress)
    {
        var parts = new List<string>();
        if (progress.PhotosTotal > 0 || progress.DocumentsTotal == 0 && progress.DocumentsToReadTotal == 0 && progress.PagesTotal == 0)
            parts.Add(string.Format(KntTexts.ResourceProcessing_Described, Photos(progress.PhotosDescribed)));
        if (progress.DocumentsTotal > 0)
            parts.Add(string.Format(KntTexts.ResourceProcessing_WithAShortSummary, Documents(progress.DocumentsSummarized)));
        if (progress.DocumentsToReadTotal > 0)
            parts.Add(string.Format(KntTexts.ResourceProcessing_Read, Documents(progress.DocumentsRead)));
        if (progress.PagesTotal > 0)
            parts.Add(string.Format(KntTexts.ResourceProcessing_Transcribed, Pages(progress.PagesTranscribed)));
        return string.Join(", ", parts);
    }

    // "a", "a and b", "a, b and c".
    private static string Join(List<string> parts) =>
        parts.Count <= 1 ? string.Join("", parts) : string.Join(", ", parts.GetRange(0, parts.Count - 1)) + KntTexts.ResourceProcessing_And2 + parts[^1];

    private static string Extra(ResourceProcessingProgressDto progress) =>
        (progress.PhotosLocked > 0 ? string.Format(KntTexts.ResourceProcessing_Locked, progress.PhotosLocked) : "")
        + (progress.DocumentsWaiting > 0 ? string.Format(KntTexts.ResourceProcessing_ScannedWaitingForTranscription, Documents(progress.DocumentsWaiting)) : "")
        + (progress.DocumentsUnreadable > 0 ? string.Format(KntTexts.ResourceProcessing_ThatCanTBeRead, Documents(progress.DocumentsUnreadable)) : "")
        + (progress.NotAvailable > 0 ? string.Format(KntTexts.ResourceProcessing_NotAvailableHere, progress.NotAvailable) : "");

    public static string Photos(int count) => count == 1 ? KntTexts.ResourceProcessing_1Photo : string.Format(KntTexts.ResourceProcessing_Photos, count);

    public static string Documents(int count) => count == 1 ? KntTexts.ResourceProcessing_1Document : string.Format(KntTexts.ResourceProcessing_Documents, count);

    public static string Pages(int count) => count == 1 ? KntTexts.ResourceProcessing_1ScannedPage : string.Format(KntTexts.ResourceProcessing_ScannedPages, count);
}
