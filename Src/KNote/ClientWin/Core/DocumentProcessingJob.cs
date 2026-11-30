using KNote.Ai;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.ClientWin.Core;

/// <summary>
/// The summary or the translation (2.1b) of a long document of ClientWin (KNote Atlas, stage 2, CU-43, D18), one at a time in the app, a job of the
/// Ai lane of the app's engine: with another one running (the index, the resources), it waits in the queue (T.2b; one Ollama). Like ResourceProcessingJob, it belongs to the Store, not to the window
/// that starts it; its progress is published on Store.Events (DocumentProcessingProgressChanged, on the UI thread, a few times a
/// second at most). It runs in the thread pool with the repository's service (the app's user and role). Canceled when the app
/// closes: nothing of a summary is kept (what was translated, is). When it keeps a note in a repository with a semantic index, it starts
/// the update of the index.
/// </summary>
public class DocumentProcessingJob
{
    private static readonly TimeSpan PublishInterval = TimeSpan.FromMilliseconds(250);

    private readonly DomainEventBus _events;
    private readonly SemanticIndexJob _semanticIndex;
    private readonly DesktopJobs _jobs;
    private readonly object _lock = new();
    private SynchronizationContext _uiContext;
    private CancellationTokenSource _cancellation;
    private DocumentProcessProgressDto _progress;
    private DateTime _lastPublished;
    // The progress to the panel «Background jobs» (the engine, T.2b).
    private Action<AtlasJobProgress.Line> _toEngine;

    public DocumentProcessingJob(DomainEventBus events, SemanticIndexJob semanticIndex, DesktopJobs jobs)
    {
        _events = events;
        _semanticIndex = semanticIndex;
        _jobs = jobs;
    }

    public bool IsRunning { get; private set; }

    // The repository of the run (also when it has ended), and its name.
    public IKntService Service { get; private set; }

    public string RepositoryName { get; private set; }

    // The last progress of the run (also when it has ended), or null before the first one.
    public DocumentProcessProgressDto Progress
    {
        get { lock (_lock) return _progress?.Copy(); }
    }

    // The run of the main window's status bar: null when there is none.
    public string StatusBarText
    {
        get
        {
            var progress = Progress;
            if (!IsRunning || progress == null)
                return null;
            if (progress.Phase == EnumDocumentProcessPhase.Translating)
                return progress.Page is int page
                    ? $"Translating {progress.FileName}: page {page}/{progress.PagesCount}"
                    : $"Translating {progress.FileName}: {progress.CallsDone}/{progress.CallsTotal}";
            var what = progress.Kind == EnumDocumentProcessKind.Translate ? "Translation" : "Extended summary";
            return progress.Phase is EnumDocumentProcessPhase.Reading or EnumDocumentProcessPhase.Joining or EnumDocumentProcessPhase.Writing
                ? $"Extended summary of {progress.FileName}: {progress.CallsDone}/{progress.CallsTotal}"
                : $"{what} of {progress.FileName ?? "a document"}: {progress.Phase.ToString().ToLowerInvariant()}";
        }
    }

    // The task of the run (for the tests).
    internal Task Completion { get; private set; } = Task.CompletedTask;

    // The run itself (the tests give their own; by default, AiDocumentProcessor with a client of the provider).
    internal Func<IKntService, AiProviderRef, DocumentProcessRequestDto, IProgress<DocumentProcessProgressDto>, CancellationToken,
        Task<Result<DocumentProcessProgressDto>>> Runner { get; set; } = (service, provider, request, progress, cancellationToken) =>
            AiDocumentProcessor.ProcessAsync(service, p => AiChatClientFactory.Create(p), provider, request, progress, service.Logger, cancellationToken);

    public bool IsOf(IKntService service) => Service != null && service != null && Service.IdServiceRef == service.IdServiceRef;

    /// <summary>
    /// Starts the summary or the translation of a document of the repository of the service with this model: false if there is another one
    /// going on (of any repository; one at a time in the app). With another job of the Ai lane running, it waits in the queue (T.2b).
    /// hasSemanticIndex: whether to update the index when it ends.
    /// </summary>
    public bool Start(IKntService service, string repositoryName, AiProviderRef provider, DocumentProcessRequestDto request, bool hasSemanticIndex)
    {
        if (IsRunning)
            return false;

        _uiContext = SynchronizationContext.Current;
        _cancellation = new CancellationTokenSource();
        Service = service;
        RepositoryName = repositoryName;
        IsRunning = true;
        lock (_lock)
            _progress = new DocumentProcessProgressDto
            {
                Kind = request.Kind, RepositoryName = repositoryName, ResourceId = request.ResourceId, Model = provider?.Model,
                Phase = _jobs.AiLaneBusy ? EnumDocumentProcessPhase.Queued : EnumDocumentProcessPhase.Preparing
            };
        Publish(force: true);

        // A job of the Ai lane of the app's engine (T.2a): off the UI thread, as before, and in the panel.
        var cancellation = _cancellation;
        Completion = _jobs.RunOwnAsync(JobKinds.DocumentProcess, service, cancellation,
            toEngine => { _toEngine = toEngine; return RunAsync(service, provider, request, hasSemanticIndex, cancellation); },
            notRun: () =>
            {
                lock (_lock)
                    _progress.Phase = EnumDocumentProcessPhase.Canceled;
                IsRunning = false;
                cancellation.Dispose();
                Publish(force: true);
            });
        return true;
    }

    public void Cancel() => _cancellation?.Cancel();

    private async Task RunAsync(IKntService service, AiProviderRef provider, DocumentProcessRequestDto request, bool hasSemanticIndex,
        CancellationTokenSource cancellation)
    {
        // Its turn in the Ai lane: no longer queued.
        lock (_lock)
            if (_progress.Phase == EnumDocumentProcessPhase.Queued)
                _progress.Phase = EnumDocumentProcessPhase.Preparing;
        Publish(force: true);
        _toEngine?.Invoke(AtlasJobProgress.Of(Progress));

        DocumentProcessProgressDto final;
        // What it writes is KNote's work for the user, for the history (H11): the service is the app's, shared with the editors.
        using var origin = KntHistoryOrigin.Begin(EnumHistoryOrigin.KNote);
        try
        {
            var result = await Runner(service, provider, request, new Reporter(this), cancellation.Token);
            final = result.Entity ?? new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Failed, Message = result.ErrorMessage };
            if (!result.IsValid && final.Phase != EnumDocumentProcessPhase.Failed)
            {
                final.Phase = EnumDocumentProcessPhase.Failed;
                final.Message = result.ErrorMessage;
            }
        }
        catch (Exception ex)
        {
            final = new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Failed, Message = ex.InnerException?.Message ?? ex.Message };
        }

        final.Kind = request.Kind;
        final.RepositoryName = RepositoryName;
        final.ResourceId = request.ResourceId;
        lock (_lock)
            _progress = final;
        IsRunning = false;
        cancellation.Dispose();

        // The new note (also what was translated of a translation canceled), for the search by meaning (on the UI thread, as a click).
        if (final.NoteId != null && hasSemanticIndex)
            Post(() => _semanticIndex.Start(service, RepositoryName, rebuild: false, cause: AtlasJobProgress.AfterNote(final.NoteNumber)));
        Publish(force: true);
    }

    private void Report(DocumentProcessProgressDto progress)
    {
        progress.RepositoryName = RepositoryName;
        lock (_lock)
            _progress = progress;
        Publish(force: false);
        _toEngine?.Invoke(AtlasJobProgress.Of(progress));
    }

    private void Publish(bool force)
    {
        if (!force && DateTime.UtcNow - _lastPublished < PublishInterval)
            return;
        _lastPublished = DateTime.UtcNow;

        Post(() => _events.Publish(new DocumentProcessingProgressChanged(this)));
    }

    private void Post(Action action)
    {
        if (_uiContext != null)
            _uiContext.Post(_ => action(), null);
        else
            action();
    }

    private sealed class Reporter : IProgress<DocumentProcessProgressDto>
    {
        private readonly DocumentProcessingJob _job;
        public Reporter(DocumentProcessingJob job) => _job = job;
        public void Report(DocumentProcessProgressDto value) => _job.Report(value);
    }
}
