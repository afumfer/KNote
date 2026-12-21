using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.Jobs;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Core;

/// <summary>
/// The run of the semantic index of ClientWin (KNote Atlas: create, update or rebuild the index of a repository), one
/// at a time in the app. It belongs to the Store, not to the window that starts it: the editor can be
/// closed and the app goes on being used; its progress is published on Store.Events (SemanticIndexProgressChanged, on
/// the UI thread, a few times a second at most) for the KNote Atlas window and the status bar. It runs in the thread pool
/// with the repository's service, so with the app's user and role (the run is an Admin command). Canceled when the app
/// closes (what is done is kept).
/// </summary>
public class SemanticIndexJob
{
    private static readonly TimeSpan PublishInterval = TimeSpan.FromMilliseconds(250);

    private readonly DomainEventBus _events;
    private readonly DesktopJobs _jobs;
    private readonly object _lock = new();
    private SynchronizationContext _uiContext;
    private CancellationTokenSource _cancellation;
    private SemanticIndexProgressDto _progress;
    private DateTime _lastPublished;
    // The progress to the panel «Background jobs» (the engine, T.2b) and why KNote started the run itself (null: a person did).
    private Action<AtlasJobProgress.Line> _toEngine;
    private string _cause;

    public SemanticIndexJob(DomainEventBus events, DesktopJobs jobs)
    {
        _events = events;
        _jobs = jobs;
    }

    public bool IsRunning { get; private set; }

    // The repository of the run (also when it has ended), and its name.
    public IKntService Service { get; private set; }

    public string RepositoryName { get; private set; }

    // The last progress of the run (also when it has ended), or null before the first one.
    public SemanticIndexProgressDto Progress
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
            return progress.Phase == EnumSemanticIndexPhase.Indexing
                ? string.Format(WinTexts.SemanticIndexJob_SemanticIndexOf, RepositoryName, progress.NotesDone, progress.NotesTotal)
                : string.Format(WinTexts.SemanticIndexJob_SemanticIndexOf2, RepositoryName, progress.Phase.ToString().ToLowerInvariant());
        }
    }

    // The task of the run (for the tests).
    internal Task Completion { get; private set; } = Task.CompletedTask;

    public bool IsOf(IKntService service) => Service != null && service != null && Service.IdServiceRef == service.IdServiceRef;

    /// <summary>
    /// Starts a run for the repository of the service: false if there is one running (of any repository). cause: KNote starts it itself,
    /// after a summary or the resources (AtlasJobProgress): the panel shows it as KNote's, with why it is there (T.2b).
    /// </summary>
    public bool Start(IKntService service, string repositoryName, bool rebuild, string cause = null)
    {
        if (IsRunning)
            return false;
        // Stage 3a, A8: started by KNote with the maintenance of the index active, a nudge of the maintenance if this app keeps it, and
        // nothing if another installation does.
        if (cause != null && service?.RepositoryRef?.RepositoryId is Guid repositoryId && _jobs.Engine is { } engine)
        {
            var (keeper, mine) = engine.Keeper(repositoryId, JobKinds.IndexMaintenance);
            if (keeper != null)
            {
                if (mine)
                    engine.Nudge(repositoryId, JobKinds.IndexMaintenance, TimeSpan.Zero);
                return false;
            }
        }
        _cause = cause;

        _uiContext = SynchronizationContext.Current;
        _cancellation = new CancellationTokenSource();
        Service = service;
        RepositoryName = repositoryName;
        IsRunning = true;
        // Queued while another job of the Ai lane runs (T.2b: the engine queues it); Preparing when it starts.
        lock (_lock)
            _progress = new SemanticIndexProgressDto
            {
                RepositoryName = repositoryName, Rebuild = rebuild,
                Phase = _jobs.AiLaneBusy ? EnumSemanticIndexPhase.Queued : EnumSemanticIndexPhase.Preparing
            };
        Publish(force: true);

        // A job of the Ai lane of the app's engine (T.2a): off the UI thread, as before, and in the panel.
        var cancellation = _cancellation;
        Completion = _jobs.RunOwnAsync(JobKinds.SemanticIndex, service, cancellation,
            toEngine => { _toEngine = toEngine; return RunAsync(service, rebuild, cancellation); },
            notRun: () => End(new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Canceled }, cancellation),
            automatic: cause != null);
        return true;
    }

    public void Cancel() => _cancellation?.Cancel();

    private async Task<KntJobOutcome> RunAsync(IKntService service, bool rebuild, CancellationTokenSource cancellation)
    {
        // Its turn in the Ai lane: no longer queued.
        lock (_lock)
            if (_progress.Phase == EnumSemanticIndexPhase.Queued)
                _progress.Phase = EnumSemanticIndexPhase.Preparing;
        Publish(force: true);
        _toEngine?.Invoke(AtlasJobProgress.Of(Progress, _cause));

        SemanticIndexProgressDto final;
        try
        {
            var result = await service.SemanticSearch.RunIndexAsync(new SemanticIndexRunRequest
            {
                Rebuild = rebuild,
                Progress = new Reporter(this),
                CancellationToken = cancellation.Token
            });
            final = result.Entity ?? new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Failed, Message = result.ErrorMessage };
            if (!result.IsValid && final.Phase != EnumSemanticIndexPhase.Failed)
            {
                final.Phase = EnumSemanticIndexPhase.Failed;
                final.Message = result.ErrorMessage;
            }
        }
        catch (Exception ex)
        {
            final = new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Failed, Message = ex.InnerException?.Message ?? ex.Message };
        }

        End(final, cancellation);
        return KntAtlasOutcomes.Of(final);
    }

    private void End(SemanticIndexProgressDto final, CancellationTokenSource cancellation)
    {
        final.RepositoryName = RepositoryName;
        lock (_lock)
            _progress = final;
        IsRunning = false;
        cancellation.Dispose();
        Publish(force: true);
    }

    private void Report(SemanticIndexProgressDto progress)
    {
        progress.RepositoryName = RepositoryName;
        lock (_lock)
            _progress = progress;
        Publish(force: false);
        _toEngine?.Invoke(AtlasJobProgress.Of(progress, _cause));
    }

    private void Publish(bool force)
    {
        if (!force && DateTime.UtcNow - _lastPublished < PublishInterval)
            return;
        _lastPublished = DateTime.UtcNow;

        if (_uiContext != null)
            _uiContext.Post(_ => _events.Publish(new SemanticIndexProgressChanged(this)), null);
        else
            _events.Publish(new SemanticIndexProgressChanged(this));
    }

    private sealed class Reporter : IProgress<SemanticIndexProgressDto>
    {
        private readonly SemanticIndexJob _job;
        public Reporter(SemanticIndexJob job) => _job = job;
        public void Report(SemanticIndexProgressDto value) => _job.Report(value);
    }
}
