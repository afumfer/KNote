using KNote.Ai;
using KNote.ClientWin.Controllers;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Core;

// ClientWin's side of KNoteAiTools.create_task: the new note goes to the assistant's repository (the one its tools
// search, KNoteAIAssistantCtrl.ServiceRef): to Store.DefaultFolderWithServiceRef if that folder is in it, else to
// its Home folder (as the Server's host does); without a repository given, to the default folder. Once saved, it is
// opened in the note editor. A rare Core -> Controllers reference, the opposite of this codebase's usual direction,
// justified by needing to launch a full Ctrl+View pair, not just call a service method.
public class KNoteAiToolsHost : IKNoteAiToolsHost
{
    private readonly Store _store;
    private readonly ServiceRef _repository;

    // Captured at construction time, which always happens on the UI thread (KNoteAIAssistantCtrl builds it
    // when a provider is applied, only ever reached from UI event handlers). OnNoteCreated uses it to marshal
    // NoteEditorCtrl/Form construction back onto the UI thread, since by the time a tool call runs - deep
    // inside the OpenAI/Anthropic/Ollama SDK's own async internals - the SynchronizationContext may already
    // have been lost to a ConfigureAwait(false) somewhere in that chain.
    private readonly SynchronizationContext _uiContext;

    public KNoteAiToolsHost(Store store, ServiceRef repository = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _repository = repository;
        _uiContext = SynchronizationContext.Current;
    }

    public async Task<AiNoteDestination> GetNewNoteDestinationAsync()
    {
        var defaultFolderWithServiceRef = _store.DefaultFolderWithServiceRef;
        var hasDefaultFolder = defaultFolderWithServiceRef?.ServiceRef != null && defaultFolderWithServiceRef.FolderInfo != null;

        if (hasDefaultFolder && (_repository == null || IsSameRepository(defaultFolderWithServiceRef.ServiceRef, _repository)))
            return new AiNoteDestination(defaultFolderWithServiceRef.ServiceRef.Service, defaultFolderWithServiceRef.FolderInfo);
        if (_repository == null)
            return null;

        var home = await _repository.Service.Folders.GetHomeAsync();
        return home.IsValid && home.Entity != null ? new AiNoteDestination(_repository.Service, home.Entity) : null;
    }

    private static bool IsSameRepository(ServiceRef a, ServiceRef b) =>
        ReferenceEquals(a, b) || (a.RepositoryId != Guid.Empty && a.RepositoryId == b.RepositoryId);

    // Fire-and-forget: the note is already saved by the time this runs, so the tool doesn't need to
    // wait for the user to close the editor - it only needs to trigger showing it.
    public void OnNoteCreated(IKntService service, NoteExtendedDto note, bool openEditor = true)
    {
        if (!openEditor)
        {
            OnNoteChanged(service, note.NoteId);
            return;
        }

        void Show() => _ = ShowNoteForEditingAsync(service, note.NoteId);

        // Marshal onto the UI thread before touching NoteEditorCtrl/Form - see the _uiContext comment
        // on the field for why this can't just call Show() directly.
        if (_uiContext != null)
            _uiContext.Post(_ => Show(), null);
        else
            Show();
    }

    public void OpenNoteEditor(IKntService service, NoteMinimalDto note)
    {
        void Show()
        {
            if (!_store.IsNoteBeingEdited(note.NoteId))
                _ = ShowNoteForEditingAsync(service, note.NoteId);
        }

        if (_uiContext != null)
            _uiContext.Post(_ => Show(), null);
        else
            Show();
    }

    public bool CanChangeNote(Guid noteId) => !_store.IsNoteBeingEdited(noteId);

    // As if it had been saved in its editor: the lists and the preview show it changed.
    public void OnNoteChanged(IKntService service, Guid noteId)
    {
        void Publish() => _ = PublishNoteSavedAsync(service, noteId);

        if (_uiContext != null)
            _uiContext.Post(_ => Publish(), null);
        else
            Publish();
    }

    private async Task PublishNoteSavedAsync(IKntService service, Guid noteId)
    {
        var note = await service.Notes.GetExtendedAsync(noteId);
        if (note.IsValid && note.Entity != null)
            _store.Events.Publish(new EntitySaved<NoteExtendedDto>(note.Entity));
    }

    // KNote Atlas 2.1b2b (process_document): the run of «Extended summary» / «Translate document» (Store.DocumentProcessing), in the
    // assistant's repository; the status bar of the main window shows it, and its window shows it when opened for the document.
    public bool CanProcessDocuments => _repository != null;

    // As LongDocumentSummaryCtrl: the repository's recommended LLM or the last one chosen, else the first chat provider.
    public async Task<AiProviderRef> GetDocumentModelAsync(IKntService service)
    {
        var (provider, _) = await _store.GetPhotoDescriberAsync(service);
        return provider ?? _store.Settings.Ai.Providers.FirstOrDefault(p => p.IsChat);
    }

    // What a new run would wait for in the queue of the app (T.3a, T24).
    public int AiJobsAhead() => _store.Jobs.AiJobsAhead();

    public async Task<Result<DocumentProcessProgressDto>> StartDocumentProcessAsync(IKntService service, AiProviderRef provider,
        DocumentProcessRequestDto request)
    {
        if (_repository == null)
        {
            var noRepository = new Result<DocumentProcessProgressDto>();
            noRepository.AddErrorMessage(WinTexts.AiToolsHost_TheAssistantHasNoRepository);
            return noRepository;
        }

        var index = await service.SemanticSearch.GetIndexStatusAsync();
        var hasIndex = index.IsValid && index.Entity?.Status != EnumSemanticIndexStatus.None;

        // On the UI thread, as a click in its window: the job publishes its progress there. Queued after the others (T.3a, T24).
        Result<DocumentProcessRun> Start() => _store.DocumentProcessing.Start(service, _repository.Name, provider, request, hasIndex);
        Result<DocumentProcessRun> started;
        if (_uiContext == null || SynchronizationContext.Current == _uiContext)
            started = Start();
        else
        {
            var done = new TaskCompletionSource<Result<DocumentProcessRun>>(TaskCreationOptions.RunContinuationsAsynchronously);
            _uiContext.Post(_ =>
            {
                try { done.SetResult(Start()); }
                catch (Exception ex) { done.SetException(ex); }
            }, null);
            started = await done.Task;
        }
        if (started.IsValid)
            return new Result<DocumentProcessProgressDto>(started.Entity.Progress);
        var failed = new Result<DocumentProcessProgressDto>();
        failed.AddErrorMessage(started.ErrorMessage);
        return failed;
    }

    private async Task ShowNoteForEditingAsync(IKntService service, Guid noteId)
    {
        // The same LoadModelById(service, id, false) + Run() the rest of the app uses to open an existing
        // note for editing (e.g. double-clicking a note in the tree) - NoteEditorCtrl/its view are
        // used exactly as designed, unmodified, with no direct access to view members from here.
        // Without refreshing the view on load: Run() already does it, and two refreshes at once
        // showed every relation of the note twice.
        var noteEditor = new NoteEditorCtrl(_store);
        var loaded = await noteEditor.LoadModelById(service, noteId, false);
        if (loaded)
            noteEditor.Run();
    }
}
