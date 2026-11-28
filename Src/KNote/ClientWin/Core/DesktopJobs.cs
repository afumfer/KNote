using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using Microsoft.Extensions.Logging;

namespace KNote.ClientWin.Core;

/// <summary>
/// The job engine of the desktop app (KNote's background jobs, T.2a; Store.Jobs): the work of the app in the background goes through it,
/// off the UI thread. KNote's jobs (the purge of the history) are registered as classes; the runs that keep their own progress and windows
/// (the three of KNote Atlas, SemanticIndexJob, ResourceProcessingJob and DocumentProcessingJob, and the check of the alarms of
/// MessagesManagementCtrl) are a function that the engine runs as a job of its kind (RunAsync): the window works as before and the engine
/// decides when, in which lane, and shows it. The events of the engine reach Store.Events as JobChanged, on the UI thread.
/// </summary>
public sealed class DesktopJobs
{
    private readonly Store _store;
    private SynchronizationContext _uiContext;

    public DesktopJobs(Store store)
    {
        _store = store;
        Host = new DesktopJobHost(store);
        Engine = new KntJobEngine(Host, new KntJobEngineOptions { Logger = store.Logger });
        Engine.Register(new HistoryPurgeJob());
        // The runs of KNote Atlas: the Ai lane, asked for by a person.
        foreach (var kind in new[] { JobKinds.SemanticIndex, JobKinds.Resources, JobKinds.DocumentProcess })
            Engine.Register(new KntDelegateJob(kind,
                new KntJobTraits(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Interactive, NeedsLease: false, Periodic: false,
                    RunsOn: EnumJobHosts.Desktop),
                RunRequestAsync));
        // The check of the alarms of the app (T11): its timer asks for it; the light lane, of the installation.
        Engine.Register(new KntDelegateJob(JobKinds.DesktopAlarms,
            new KntJobTraits(EnumJobScope.Installation, EnumJobLane.Light, EnumJobPriority.Maintenance, NeedsLease: false, Periodic: false,
                RunsOn: EnumJobHosts.Desktop),
            RunRequestAsync));
        Engine.Changed += OnChanged;
    }

    public KntJobEngine Engine { get; }

    public DesktopJobHost Host { get; }

    /// <summary>Starts the tick of the engine (after linking the repositories, on the UI thread: its events come back to it).</summary>
    public void Start()
    {
        _uiContext = SynchronizationContext.Current;
        Engine.Start();
    }

    /// <summary>The app closes: the queue is canceled, what runs is asked to stop (what is done is kept) and waited for, for a while.</summary>
    public void Stop(TimeSpan wait)
    {
        try
        {
            Task.Run(() => Engine.StopAsync()).Wait(wait);
        }
        catch (Exception ex)
        {
            _store.Logger?.LogWarning(ex, "The job engine did not stop cleanly.");
        }
    }

    /// <summary>
    /// Runs work in the background as a job of its kind of the engine (a kind registered here), for the repository of the service (none:
    /// of the installation), asked for by the user of the app. Its token is the engine's (the job canceled, the app closing). The task ends
    /// when the work ends (or it is canceled while queued).
    /// </summary>
    public Task<KntJobOutcome> RunAsync(string kind, IKntService service, Func<CancellationToken, Task> work,
        EnumJobPriority priority = EnumJobPriority.Interactive)
    {
        var jobId = Engine.Enqueue(service?.RepositoryRef?.RepositoryId ?? Guid.Empty, kind, request: work, userName: _store.AppUserName,
            priority: priority);
        return Engine.CompletionAsync(jobId);
    }

    /// <summary>
    /// A run of a window of its own (the three of KNote Atlas) as a job: run gets the run's own cancellation, which the engine also
    /// cancels (the job canceled, the app closing); notRun, on the UI thread, if the job ended without running it (canceled while queued).
    /// </summary>
    public Task RunOwnAsync(string kind, IKntService service, CancellationTokenSource own, Func<Task> run, Action notRun)
    {
        var ui = SynchronizationContext.Current;
        var ran = false;
        var completion = RunAsync(kind, service, async token =>
        {
            ran = true;
            using (token.Register(() => TryCancel(own)))
                await run().ConfigureAwait(false);
        });
        return completion.ContinueWith(_ =>
        {
            if (ran)
                return;
            if (ui != null)
                ui.Post(_ => notRun(), null);
            else
                notRun();
        }, TaskScheduler.Default);
    }

    private static void TryCancel(CancellationTokenSource source)
    {
        try
        {
            source.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static async Task<KntJobOutcome> RunRequestAsync(KntJobContext context)
    {
        await ((Func<CancellationToken, Task>)context.Request)(context.Cancel).ConfigureAwait(false);
        return KntJobOutcome.Done();
    }

    private void OnChanged(JobSnapshotDto snapshot)
    {
        if (_uiContext != null)
            _uiContext.Post(_ => _store.Events.Publish(new JobChanged(snapshot)), null);
        else
            _store.Events.Publish(new JobChanged(snapshot));
    }
}

/// <summary>
/// What the desktop app gives its job engine: its linked repositories (Store.GetAllServiceRef, read at each tick), their services (the
/// ServiceRef's, with the user and the roles of the app: the same the windows use), and who it is (an id stable between runs: the
/// computer, the user and the folder of the app).
/// </summary>
public sealed class DesktopJobHost : IKntJobHost
{
    private readonly Store _store;

    public DesktopJobHost(Store store)
    {
        _store = store;
    }

    public string InstallationId => KntInstallationId.From("desktop", Computer, _store.AppUserName ?? "", AppUserDataPath.Directory);

    public string Computer => string.IsNullOrEmpty(_store.ComputerName) ? Environment.MachineName : _store.ComputerName;

    public EnumJobHosts Kind => EnumJobHosts.Desktop;

    public string UserName => _store.AppUserName;

    // «Background work on this computer» (T1) comes with the panel (T.3); nothing automatic of the Ai lane runs yet.
    public bool AutomaticWork => true;

    public IReadOnlyList<Guid> Repositories() =>
        _store.GetAllServiceRef().Select(s => s.RepositoryRef?.RepositoryId ?? Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();

    // The ServiceRef's service; null if the repository is no longer linked (a run of a window keeps its own).
    public IKntService CreateService(Guid repositoryId, string userName) => _store.GetServiceRefByRepositoryId(repositoryId)?.Service;

    // The app's services are its ServiceRef's: they are kept.
    public void ReleaseService(IKntService service)
    {
    }

    public string CannotRun(Guid? repositoryId, IKntJob job) => null;
}
