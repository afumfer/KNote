using System;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// What the two apps say of the semantic index (KNote Atlas): its status, the progress of a run and the question before
/// starting one, so that the Web and ClientWin show the same.
/// </summary>
public static class SemanticIndexTexts
{
    public static string Status(SemanticIndexStatusDto status) => status.Status switch
    {
        EnumSemanticIndexStatus.Ready when status.Rebuilding => KntTexts.SemanticIndex_BeingRebuiltTheOldVectorsAre,
        EnumSemanticIndexStatus.Ready => KntTexts.SemanticIndex_Ready,
        EnumSemanticIndexStatus.Building => KntTexts.SemanticIndex_BeingCreatedNotFinishedTheNext,
        _ => KntTexts.SemanticIndex_NotCreated
    };

    // Whether the search by meaning can be offered: an index with notes, and this installation with its model. Without
    // it, only the search by words (CU-04).
    public static bool CanSearch(SemanticIndexStatusDto status) =>
        status != null && status.IndexedNotes > 0 && status.EmbeddingModelAvailable;

    // The notice of a search by meaning that left notes not up to date (D8), with «Update index» beside it.
    public static string PendingInSearch(int pendingNotes) =>
        pendingNotes == 1
            ? KntTexts.SemanticIndex_1NoteIsNotUpTo
            : string.Format(KntTexts.SemanticIndex_NotesAreNotUpToDate, pendingNotes);

    /// <summary>
    /// Whether a search by meaning shows its notice (4.6b): notes not up to date that a full indexing can bring up to date. The ones
    /// whose documents have no file here can't be: they don't show it by themselves.
    /// </summary>
    public static bool ShowsPendingNotice(int pendingNotes, int notesWithoutFiles) => pendingNotes - notesWithoutFiles > 0;

    /// <summary>
    /// The notice (4.6b): the notes not up to date, how many wait for the full indexing, who can run it (an Admin, with «Update index»
    /// beside it) and, besides, the notes with documents whose file is not in this installation.
    /// </summary>
    public static string PendingInSearch(int pendingNotes, int notesForFullRun, int notesWithoutFiles, bool canRunIndex, bool beingUpdated = false,
        string maintainedBy = null)
    {
        var pending = Math.Max(0, pendingNotes - notesWithoutFiles);
        var forFullRun = Math.Min(Math.Max(0, notesForFullRun), pending);
        var text = PendingInSearch(pending);
        // Stage 3a, A8: with the maintenance of the index on, it brings them all up to date (also the long ones): nothing was asked.
        if (!string.IsNullOrEmpty(maintainedBy))
        {
            text += " " + Maintained(maintainedBy, pending);
            if (notesWithoutFiles > 0)
                text += WithoutFiles(notesWithoutFiles);
            return text;
        }
        if (beingUpdated)
            text += forFullRun > 0 ? string.Format(KntTexts.SemanticIndex_TheOthersAreBeingBroughtUp, SearchAgain)
                : pending == 1 ? string.Format(KntTexts.SemanticIndex_ItIsBeingBroughtUpTo, SearchAgain)
                : string.Format(KntTexts.SemanticIndex_TheyAreBeingBroughtUpTo, SearchAgain);
        if (forFullRun > 0)
            text += forFullRun == pending
                ? pending == 1 ? KntTexts.SemanticIndex_ItWaitsForTheFullIndexing
                    : KntTexts.SemanticIndex_TheyWaitForTheFullIndexing
                : forFullRun == 1 ? KntTexts.SemanticIndex_1OfThemWaitsForThe
                : string.Format(KntTexts.SemanticIndex_OfThemWaitForTheFull, forFullRun);
        if (!canRunIndex)
            text += KntTexts.SemanticIndex_AnAdminCanBringTheIndex;
        if (notesWithoutFiles > 0)
            text += WithoutFiles(notesWithoutFiles);
        return text;
    }

    /// <summary>
    /// Whether a search asks for the quick update of the index in the background (J6, T5, T14): only for the notes it can bring up to
    /// date (not the ones that wait for the full indexing, nor the ones with documents whose file is not here).
    /// </summary>
    private static string WithoutFiles(int notes) => notes == 1
        ? KntTexts.SemanticIndex_Besides1NoteHasDocumentsWhose
        : string.Format(KntTexts.SemanticIndex_BesidesNotesHaveDocumentsWhoseFile, notes);

    public static bool NeedsRefresh(int pendingNotes, int notesForFullRun, int notesWithoutFiles) =>
        pendingNotes - Math.Max(0, notesWithoutFiles) - Math.Max(0, notesForFullRun) > 0;

    public static string SearchAgain => KntTexts.SemanticIndex_SearchAgain;

    // The window of a long search by meaning (ClientWin): what it is waiting for (never the index: a background job brings it up to date).
    public static string FirstSearchSlower => KntTexts.SemanticIndex_TheFirstSearchAfterStartingKNote;

    // The update a search asked for ended: the notice offers to repeat it (the results are not changed under the user's eyes).
    public static string IndexUpdated => KntTexts.SemanticIndex_TheSemanticIndexHasBeenBrought;

    // The similar notes of a note that is not up to date in the index (T5): calculated with what there is.
    public static string NoteBeingUpdated => KntTexts.SemanticIndex_ThisNoteIsBeingBroughtUp;

    public static string NoteNotIndexedYet => KntTexts.SemanticIndex_ThisNoteIsNotInThe;

    public static string NoteNotIndexedBeingUpdated => KntTexts.SemanticIndex_ThisNoteIsNotInThe2;

    // «Talks about…» of a selection (T5).
    public static string SelectionBeingUpdated => KntTexts.SemanticIndex_SomeNotesAreBeingBroughtUp;

    /// <summary>
    /// Stage 3a, A8: the pending notes are brought up to date by the maintenance of the index (maintainedBy: JobTexts.Maintainer, «the Server»,
    /// «this computer»...), within a few minutes; the search asked for nothing.
    /// </summary>
    public static string Maintained(string maintainedBy, int pendingNotes = 2) =>
        pendingNotes == 1
            ? string.Format(KntTexts.SemanticIndex_TheIndexMaintenanceBringsItUp, maintainedBy)
            : string.Format(KntTexts.SemanticIndex_TheIndexMaintenanceBringsThemUp, maintainedBy);

    public static string NoteMaintained(string maintainedBy) =>
        string.Format(KntTexts.SemanticIndex_ThisNoteIsNotUpTo, maintainedBy);

    public static string NoteNotIndexedMaintained(string maintainedBy) =>
        string.Format(KntTexts.SemanticIndex_ThisNoteIsNotInThe3, maintainedBy);

    public static string SelectionMaintained(string maintainedBy) =>
        string.Format(KntTexts.SemanticIndex_SomeNotesAreNotUpTo, maintainedBy);

    public static string UpdateIndex => KntTexts.SemanticIndex_UpdateIndex;

    public static string UpdateIndexHelp => KntTexts.SemanticIndex_BringsTheWholeSemanticIndexUp;

    public static string UpdateIndexQuestion => KntTexts.SemanticIndex_BringTheWholeSemanticIndexOf;

    public static string Counts(SemanticIndexStatusDto status) =>
        string.Format(KntTexts.SemanticIndex_OfNotesIndexedPendingFragments, status.IndexedNotes, status.TotalNotes, status.PendingNotes, status.Chunks);

    // Null before the first complete creation.
    public static string LastCreation(SemanticIndexStatusDto status) =>
        status.CompletedDateTime == null
            ? null
            : string.Format(KntTexts.SemanticIndex_LastCompleteCreation, status.CompletedDateTime.Value)
              + (status.LastBuildSeconds != null ? $" ({Duration(status.LastBuildSeconds.Value)})" : "");

    public static string Progress(SemanticIndexProgressDto progress) => progress.Phase switch
    {
        EnumSemanticIndexPhase.Queued => KntTexts.Job_Queued + (progress.QueuePosition > 0 ? string.Format(KntTexts.ResourceProcessing_Position, progress.QueuePosition) : "")
            + KntTexts.SemanticIndex_OneIndexIsCreatedAtA,
        EnumSemanticIndexPhase.Preparing => KntTexts.ResourceProcessing_Preparing,
        EnumSemanticIndexPhase.Indexing => (progress.Rebuild ? string.Format(KntTexts.SemanticIndex_RebuildingOfNotes, progress.NotesDone, progress.NotesTotal) : string.Format(KntTexts.SemanticIndex_IndexingOfNotes, progress.NotesDone, progress.NotesTotal))
            + (progress.RemainingSeconds is double left && left > 0 ? string.Format(KntTexts.Summary_AboutLeft, Duration(left)) : ""),
        EnumSemanticIndexPhase.Completed => string.Format(KntTexts.SemanticIndex_DoneNotesIn, progress.NotesDone, Duration(progress.ElapsedSeconds))
            + (progress.DocumentsNotAvailable > 0 ? string.Format(KntTexts.SemanticIndex_DocumentsNotAvailableHere, progress.DocumentsNotAvailable) : "") + ".",
        EnumSemanticIndexPhase.Canceled => string.Format(KntTexts.SemanticIndex_CanceledAfterNotesWhatIsDone, progress.NotesDone),
        _ => string.Format(KntTexts.ResourceProcessing_Failed, progress.Message)
    };

    public static string Errors(SemanticIndexProgressDto progress) =>
        progress.ErrorsCount == 0 ? null : string.Format(KntTexts.SemanticIndex_NotesFailedTheyAreTriedAgain, progress.ErrorsCount);

    public static string RunTitle(SemanticIndexStatusDto status, bool rebuild) =>
        rebuild ? KntTexts.SemanticIndex_RebuildTheSemanticIndex
        : status.Status == EnumSemanticIndexStatus.None ? KntTexts.SemanticIndex_CreateTheSemanticIndex
        : KntTexts.SemanticIndex_UpdateTheSemanticIndex;

    /// <summary>What a run is going to do, before it starts: how many notes, with which model, how long and, with a paid model, that their content is sent.</summary>
    public static string RunConfirmation(SemanticIndexStatusDto status, bool rebuild, bool paidModel)
    {
        var notes = rebuild ? status.TotalNotes : status.PendingNotes;
        var estimate = status.NotesPerMinute is double pace && pace > 0 ? string.Format(KntTexts.ResourceProcessing_ItShouldTakeAbout, Duration(notes / pace * 60)) : "";
        var paid = paidModel ? string.Format(KntTexts.SemanticIndex_IsAPaidModelTheContent, status.EmbeddingModel) : "";
        var what = rebuild ? string.Format(KntTexts.SemanticIndex_KNoteCalculatesAgainTheMeaningOf, notes, status.IndexKey)
            : string.Format(KntTexts.SemanticIndex_KNoteCalculatesTheMeaningOfNotes, notes, status.IndexKey);
        return string.Format(KntTexts.SemanticIndex_YouCanGoOnWorkingMeanwhile, what, estimate, paid);
    }

    public static string Duration(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        if (time.TotalHours >= 1)
            return $"{(int)time.TotalHours} h {time.Minutes:00} min";
        if (time.TotalMinutes >= 1)
            return $"{time.Minutes} min {time.Seconds:00} s";
        return $"{Math.Max(1, (int)Math.Round(time.TotalSeconds))} s";
    }
}
