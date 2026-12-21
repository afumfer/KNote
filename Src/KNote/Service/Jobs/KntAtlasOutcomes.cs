using System;
using System.Collections.Generic;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Resources;

namespace KNote.Service.Jobs;

/// <summary>
/// How a run of KNote Atlas ended, for the engine (T46): its result, its message, how many items and failures and the notes it touched,
/// from the progress of its run. The same in the Server (KntAtlasJobs) and the desktop app (DesktopJobs), so that their rows in the history
/// say the same. A canceled run keeps what it did (a translation canceled keeps its note).
/// </summary>
public static class KntAtlasOutcomes
{
    /// <summary>The index (create, update, rebuild): the notes brought up to date, without listing them (they would be noise).</summary>
    public static KntJobOutcome Of(SemanticIndexProgressDto progress)
    {
        if (progress == null)
            return KntJobOutcome.Done();
        if (progress.Phase == EnumSemanticIndexPhase.Failed)
            return KntJobOutcome.Failed(Error(progress.Message), progress.NotesDone);
        var message = (progress.Rebuild
                ? Count(progress.NotesDone, ServiceTexts.Outcome_OneNoteIndexedAgain, ServiceTexts.Outcome_NotesIndexedAgain)
                : Count(progress.NotesDone, ServiceTexts.Outcome_OneNoteIndexed, ServiceTexts.Outcome_NotesIndexed))
            + (progress.ErrorsCount > 0 ? " · " + string.Format(ServiceTexts.Outcome_Failed, progress.ErrorsCount) : "");
        return new KntJobOutcome(Result(progress.Phase == EnumSemanticIndexPhase.Canceled), message, progress.NotesDone, progress.ErrorsCount);
    }

    /// <summary>The resources (photos, documents, pages): what it did, and the notes of those resources.</summary>
    public static KntJobOutcome Of(ResourceProcessingProgressDto progress)
    {
        if (progress == null)
            return KntJobOutcome.Done();
        var items = progress.PhotosDescribed + progress.DocumentsRead + progress.PagesTranscribed + progress.DocumentsSummarized;
        if (progress.Phase == EnumResourceProcessingPhase.Failed)
            return new KntJobOutcome(EnumJobRunResult.Failed, Error(progress.Message), items, Math.Max(1, progress.ErrorsCount), Notes: progress.NoteIds);
        var parts = new List<string>();
        if (progress.PhotosDescribed > 0)
            parts.Add(Count(progress.PhotosDescribed, ServiceTexts.Outcome_OnePhotoDescribed, ServiceTexts.Outcome_PhotosDescribed));
        if (progress.DocumentsRead > 0)
            parts.Add(Count(progress.DocumentsRead, ServiceTexts.Outcome_OneDocumentRead, ServiceTexts.Outcome_DocumentsRead));
        if (progress.PagesTranscribed > 0)
            parts.Add(Count(progress.PagesTranscribed, ServiceTexts.Outcome_OnePageTranscribed, ServiceTexts.Outcome_PagesTranscribed));
        if (progress.DocumentsSummarized > 0)
            parts.Add(Count(progress.DocumentsSummarized, ServiceTexts.Outcome_OneDocumentSummarized, ServiceTexts.Outcome_DocumentsSummarized));
        if (progress.ErrorsCount > 0)
            parts.Add(string.Format(ServiceTexts.Outcome_Failed, progress.ErrorsCount));
        return new KntJobOutcome(Result(progress.Phase == EnumResourceProcessingPhase.Canceled), string.Join(" · ", parts), items,
            progress.ErrorsCount, Notes: progress.NoteIds);
    }

    /// <summary>An extended summary, a translation, the summary of a period or an extraction of knowledge: the note it wrote.</summary>
    public static KntJobOutcome Of(DocumentProcessProgressDto progress)
    {
        if (progress == null)
            return KntJobOutcome.Done();
        var notes = progress.NoteId is Guid noteId ? new[] { noteId } : Array.Empty<Guid>();
        var what = progress.Kind switch
        {
            EnumDocumentProcessKind.Translate => ServiceTexts.Outcome_Translation,
            EnumDocumentProcessKind.PeriodSummary => ServiceTexts.Outcome_PeriodSummary,
            EnumDocumentProcessKind.Extraction => ServiceTexts.Outcome_Extraction,
            EnumDocumentProcessKind.KnowledgeCard => ServiceTexts.Outcome_KnowledgeCard,
            _ => ServiceTexts.Outcome_ExtendedSummary
        };
        var of = string.IsNullOrWhiteSpace(progress.FileName) ? what
            : progress.Kind is EnumDocumentProcessKind.Extraction or EnumDocumentProcessKind.KnowledgeCard ? $"{what} «{progress.FileName}»" : string.Format(ServiceTexts.Outcome_WhatOfFile, what, progress.FileName);
        if (progress.Phase == EnumDocumentProcessPhase.Failed)
            return new KntJobOutcome(EnumJobRunResult.Failed, $"{of}: {Error(progress.Message)}", notes.Length, 1, Notes: notes);
        var canceled = progress.Phase == EnumDocumentProcessPhase.Canceled;
        var message = progress.NoteNumber is int number ? string.Format(canceled ? ServiceTexts.Outcome_WhatNoteCanceled : ServiceTexts.Outcome_WhatNote, of, number) : of;
        return new KntJobOutcome(Result(canceled), message, notes.Length, Notes: notes);
    }

    private static EnumJobRunResult Result(bool canceled) => canceled ? EnumJobRunResult.Canceled : EnumJobRunResult.Done;

    private static string Error(string message) => string.IsNullOrWhiteSpace(message) ? ServiceTexts.Outcome_FailedNoMessage : message.Trim();

    /// <summary>A count in its two forms: one ("1 photo described") and many ("{0} photos described").</summary>
    private static string Count(int count, string one, string many) => count == 1 ? one : string.Format(many, count);
}
