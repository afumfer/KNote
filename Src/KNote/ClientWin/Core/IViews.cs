using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Reports;

namespace KNote.ClientWin.Core;

//TODO: refactor view hierarchy

#region  Base views

public interface IViewBase
{        
    void ShowView();
    Result<EControllerResult> ShowModalView();
    void RefreshView();
    void OnClosingView();        
    DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information);
}

public interface IViewEmbeddable : IViewBase
{
    Control PanelView();
    void ConfigureEmbededMode();
    void ConfigureWindowMode();   
}

#endregion

#region Generals views

public interface IViewEditor<T> : IViewBase
{
    void RefreshModel();
}

public interface IViewEditorEmbeddable<T> : IViewEmbeddable
{
    void CleanView();
    void RefreshModel();
    void RefreshViewOnlyRequiredCtrl();
}

// Small, standalone capability - not every editor shows a folder/repository (e.g.
// PostItPropertiesForm edits window styling, not note content), so this stays out of the generic
// IViewEditorEmbeddable<T>/IViewPostIt<T> contracts and is combined into the narrower view
// interfaces below, only for the Ctrls that actually need it.
public interface IFolderAndRepositoryDisplay
{
    // Re-renders only the folder path / repository alias display, without touching the rest of the
    // view (a full RefreshView() would reset scroll position, selected list item, active tab, etc.)
    // - used when a folder or repository gets renamed elsewhere while this note/post-it is open, see
    // NoteEditorCtrl/PostItEditorCtrl's Store.Events subscriptions.
    Task RefreshFolderAndRepositoryDisplayAsync();
}

// Same idea as IFolderAndRepositoryDisplay, for the "Trace notes" tab: re-renders only the trace
// notes lists (from the already updated Model), keeping any unsaved edits in the rest of the view -
// used when relations of this note are created elsewhere, see NoteEditorCtrl's Store.Events
// subscriptions.
public interface ITraceNotesDisplay
{
    Task RefreshTraceNotesDisplayAsync();
}

// NoteEditorCtrl's own view contract: IViewEditorEmbeddable<T> plus the folder/repository and trace
// notes display capabilities. Kept as its own interface (rather than widening IViewEditorEmbeddable<T>
// itself) so other, unrelated IViewEditorEmbeddable<T> implementers aren't forced to implement
// members they have no use for.
public interface IViewNoteEditorEmbeddable<T> : IViewEditorEmbeddable<T>, IFolderAndRepositoryDisplay, ITraceNotesDisplay
{
}

/// <summary>
/// View for a selector whose list is kept in sync in place (CtrlSyncableSelectorBase) - AddItem/
/// DeleteItem/RefreshItem/SelectItem exist for a list that keeps updating while the selector stays
/// open (e.g. FoldersSelectorForm/NotesSelectorForm). A "pick one from a fixed, load-once list"
/// selector (e.g. NoteTypesSelectorForm/NoteTypesSelectorCtrl : CtrlSelectorBase) has no use for any
/// of that and implements plain IViewEmbeddable instead, not this interface.
/// </summary>
public interface IViewSelector<TItem> : IViewEmbeddable
{
    void RefreshItem(TItem item);
    void DeleteItem(TItem item);
    void AddItem(TItem item);
    object SelectItem(TItem item);
    List<TItem> GetSelectedListItem();
}

// Small, standalone capability (same idea as IFolderAndRepositoryDisplay): the notes list exactly as the
// user is seeing it - visible columns, sort order and in-memory text filter only live in the view - for
// the print and CSV export use cases of the management window.
public interface INotesListSnapshotProvider
{
    NotesListSnapshot GetDisplayedNotes();
}

// NotesSelectorCtrl's own view contract: IViewSelector<NoteMinimalDto> plus the snapshot capability. Kept
// as its own interface so other IViewSelector<T> implementers (FoldersSelectorForm) aren't affected.
public interface IViewNotesSelector : IViewSelector<NoteMinimalDto>, INotesListSnapshotProvider
{
}

/// <summary>
/// View for the "manage list" family (CtrlManageListBase): an embeddable list of entities with
/// add/edit/delete actions that persist immediately, as opposed to IViewSelector (pick-and-return an
/// entity) or IViewEditor (edit a single entity already loaded elsewhere).
/// </summary>
public interface IViewManageList<TEntity> : IViewEmbeddable
{
    void AddItem(TEntity item);
    void UpdateItem(TEntity item);
    void RemoveItem(TEntity item);
}

#endregion

#region Specific views

// A use case that writes a file chosen by the user (e.g. NotesListCsvExportCtrl) and has no window of its own.
public interface IViewFileExport : IViewBase
{
    // Save file dialog. filter uses the WinForms "Description|*.ext" syntax. Returns the chosen path, or
    // null if the dialog was canceled.
    string PromptForSaveFile(string title, string filter, string initialDirectory, string fileName);
}

// The semantic index of the KNote Atlas window (RepositorySemanticIndexCtrl): RefreshView shows its status,
// RefreshProgress the progress of its run (Store.SemanticIndex).
public interface IViewSemanticIndex : IViewEmbeddable
{
    void RefreshProgress();
}

// «Process pending resources» of the repository editor (RepositoryResourcesCtrl): RefreshView shows what it would process,
// RefreshProgress the progress of its run (Store.ResourceProcessing).
public interface IViewResourceProcessing : IViewEmbeddable
{
    void RefreshProgress();
}

// «Noise policy» of the KNote Atlas window (RepositoryNoisePolicyCtrl): RefreshView shows the policy being edited, RefreshCount
// the recount of the notes it leaves out.
public interface IViewNoisePolicy : IViewEmbeddable
{
    void RefreshCount();
}

// «Period summary» of the KNote Atlas window (RepositoryPeriodSummaryCtrl, 2.3b): RefreshView shows the fields of the selection and
// its counts.
public interface IViewPeriodSummary : IViewEmbeddable
{
}

// «Scheduled summaries» of the KNote Atlas window (RepositoryScheduledSummariesCtrl, stage 3b, B20): RefreshView shows the list.
public interface IViewScheduledSummaries : IViewEmbeddable
{
}

// The KNote Atlas window (AtlasCtrl): RefreshView shows the section chosen and the AI personalization.
public interface IViewAtlas : IViewBase
{
    // «Edit…» of a proposed term (5.6b): what was written (it starts from previous), or null if it was cancelled.
    GlossaryTermInput AskGlossaryTerm(GlossaryProposalDto proposal, GlossaryTermInput previous);
}

// «Extract knowledge» of the KNote Atlas window (RepositoryExtractionCtrl, stage 5, 5.2): RefreshView shows the fields, the estimate and
// the progress.
public interface IViewExtraction : IViewEmbeddable
{
    // «Update» (5.2b): asks the question with OK and Cancel; true, OK. cancelByDefault: nothing changed, Cancel is the default button.
    bool Confirm(string question, string caption, bool cancelByDefault);
    // «Propose as knowledge card…» (5.5b): the name of the card (previousName, or the one proposed for the extraction), or null if it was
    // cancelled. cards: the ones there are, to warn of the one it looks like (5.5c).
    string AskCardName(SavedExtractionDto extraction, IReadOnlyList<KnowledgeCardInfoDto> cards, string previousName);
    // «Add to a card…» (5.5c): the card chosen, or null if it was cancelled.
    KnowledgeAddToCardChoice AskCardToAdd(KnowledgeAddToCardInput input);
}

// «Knowledge base» of the KNote Atlas window (RepositoryKnowledgeCtrl, stage 5, 5.4a): RefreshView shows the job line, the cards, the
// run of a card and the settings. Confirm asks with OK and Cancel (cancelByDefault: Cancel is the default button); AskNewCard is «New card…»,
// a modal window with the fields as they were (previous) that gives what was written, or null if it was cancelled (cards: the ones there
// are, to warn of the one it looks like, 5.5c).
public interface IViewKnowledge : IViewEmbeddable
{
    bool Confirm(string question, string caption, bool cancelByDefault);
    KnowledgeNewCardInput AskNewCard(IReadOnlyList<string> profileClasses, IReadOnlyList<KnowledgeCardInfoDto> cards, KnowledgeNewCardInput previous);
    // «Mark as reviewed» (5.4b): the contradiction and why it was reviewed; what was written (empty: nothing), or null if it was cancelled.
    string AskReviewComment(KnowledgeReviewItemDto item);
    // «Accept…» of a candidate (5.5b): as AskNewCard, with its name and without the notes to start from (the ones of the candidate).
    KnowledgeNewCardInput AskAcceptCandidate(IReadOnlyList<string> profileClasses, IReadOnlyList<KnowledgeCardInfoDto> cards,
        KnowledgeCandidateDto candidate, KnowledgeNewCardInput previous);
    // «Add to a card…» of a candidate (5.5c): the card chosen, or null if it was cancelled.
    KnowledgeAddToCardChoice AskCardToAdd(KnowledgeAddToCardInput input);
}

// What «New card…» gives: as it was written (KnowledgeSectionRules.NewCard checks it).
public record KnowledgeNewCardInput(string Name, List<string> CheckedClasses, string OtherClasses, string StartNotes);

// «Add to a card…» (5.5c): what is added, in words, its name (to propose the card it looks like), its notes and the cards there are.
// OffersVariant (a candidate, 5.6b): its name can be proposed for the glossary.
public record KnowledgeAddToCardInput(string From, string Name, List<Guid> NoteIds, List<KnowledgeCardInfoDto> Cards, bool OffersVariant = false);

// What «Add to a card…» gives: the card, and whether the name is proposed for the glossary as another way of writing the name of the card.
public record KnowledgeAddToCardChoice(Guid CardNoteId, bool ProposeVariant = false);

// «Review sources…» (ReviewSourcesCtrl, 5.2): a modal window with the notes found by an extraction; it closes with Executed when the
// choice is accepted.
public interface IViewReviewSources : IViewBase
{
}

// A scheduled summary, new or edited (ScheduledSummaryEditorCtrl, stage 3b, B20): a modal window that closes with Executed when it is
// accepted (the controller says what is not valid).
public interface IViewScheduledSummaryEditor : IViewBase
{
}

// «Review selection» (ReviewSelectionCtrl, 2.3b): a modal window with the three lists of the selection; it closes with Executed when
// the changes are kept.
public interface IViewReviewSelection : IViewBase
{
}

// A version of a note (NoteVersionCtrl, the history, H.3): a window of its own, read only.
public interface IViewNoteVersion : IViewBase
{
}

public interface IViewNoteGraph : IViewBase
{
}

public interface IViewNoteCompare : IViewBase
{
}

public interface IViewDeletedNotes : IViewBase
{
}

public interface IViewRepositoryChanges : IViewBase, IViewJobNotesChooser
{
}

// «Open note ...» of a row of a background job with several notes (JobNotesOpener, T48): the note chosen, or null.
public interface IViewJobNotesChooser
{
    KNote.Model.Jobs.JobNoteDto ChooseJobNote(List<KNote.Model.Jobs.JobNoteDto> notes, string title);
}

// The panel «Background jobs» (BackgroundJobsCtrl, T.2b): not modal, shown again when it is already open.
public interface IViewBackgroundJobs : IViewBase, IViewJobNotesChooser
{
    void ActivateView();
}

// «Scheduled jobs settings» (JobSettingsCtrl, T.3b): modal.
public interface IViewJobSettings : IViewBase
{
}

public interface IViewKNoteManagement : IViewBase
{
    void HideView();
    void ActivateView();
    void ActivateWaitState();
    void DeactivateWaitState();
    void ReportProgressKNoteManagement(int porcentaje);
    void SetVisibleProgressBar(bool visible);

    // The run of KNote Atlas in the status bar (SemanticIndexJob or ResourceProcessingJob.StatusBarText): null hides it.
    void ShowSemanticIndexProgress(string text);

    // The indicator of the background jobs in the status bar (T.2b, T15: «2 jobs running»; empty hides it). A click opens the panel.
    void ShowJobsIndicator(string text);

    // A long work over this window (a search or a filter of the notes list, KNote Atlas 4.6b): what is being done, a moving bar and
    // «Cancel», which cancels the source given (WorkProgressForm). Disposing the result ends it.
    IDisposable ShowWorkInProgress(string title, string text, CancellationTokenSource cancellation);

    // Single-value input prompt (backed by ReadVarForm), used by KNoteManagementCtrl.ChangeTags so the
    // controller doesn't have to reference a concrete WinForms Form to ask the user for the tag text.
    // Returns the value the user typed, or null if the dialog was canceled.
    string PromptForValue(string label, string caption);

    // Raised once this view is actually visible under a running message loop. The app bootstrap
    // (Program.cs) needs this to defer KNoteManagementCtrl.Run() until Application.Run's loop is
    // truly pumping (some notes need it, e.g. WebView2 content), without knowing this view is a
    // WinForms Form or anything about its native Shown event.
    event EventHandler ViewShown;
}

public interface IViewPostIt<T> : IViewBase
{
    void RefreshModel();
    void HideView();
    void ActivateView();
}

// PostItEditorCtrl's own view contract: IViewPostIt<T> plus the folder/repository display
// capability (see IFolderAndRepositoryDisplay). Kept separate so other IViewPostIt<T> implementers
// with nothing to do with folders/repositories (e.g. PostItPropertiesForm, which edits window
// styling) aren't forced to implement a member they have no use for.
public interface IViewPostItEditor<T> : IViewPostIt<T>, IFolderAndRepositoryDisplay
{
}

public interface IViewChat : IViewBase
{
    void VisibleView(bool visible);
}

// LongDocumentSummaryCtrl's view (KNote Atlas, stage 2): RefreshView shows everything again; RefreshProgress, only the run.
public interface IViewLongDocumentSummary : IViewBase
{
    void RefreshProgress();
}

// KntChatCtrl's view: the chat room. RefreshView shows everything again; the others, only what changed.
public interface IViewChatRoom : IViewChat
{
    // The threads list (order, unread counts, followed ones).
    void RefreshThreads();

    // The thread shown (another one, or none), with its messages.
    void RefreshConversation();

    // A new message of the thread shown, added at the end of its conversation.
    void AppendMessage(ChatRoomMessageDto message);

    // Who is online in the thread shown.
    void RefreshOnlineUsers();

    // The state of the connection (and whether the user can write).
    void RefreshConnectionState();
}

public interface IViewServerCOM : IViewChat
{
    void RefreshStatus();
}

// AppInfoAlarmsCtrl's view: a single persistent window that accumulates rows over time (added from
// the alarms timer, see MessagesManagementCtrl.AppAlarm) rather than being loaded/replaced as a
// whole, so it gets its own AddOrUpdateRow instead of the pull-based IViewSelector<T>/
// IViewManageList<T> shapes.
public interface IViewAppInfoAlarms : IViewEmbeddable
{
    void AddOrUpdateRow(AppInfoAlarmRow row);
    void RemoveRow(Guid kMessageId);
    void HideView();
    void ActivateView();
}

public interface IViewHeavyProcess : IViewBase
{
    CancellationTokenSource CancellationToken { get; set; }
    public IProgress<KeyValuePair<int, string>> ReportProgress { get; set; }
    void UpdateProgress(int progress);
    void UpdateProcessName(string process);
    void UpdateProcessInfo(string info);
    void HideView();    
}


#endregion 

