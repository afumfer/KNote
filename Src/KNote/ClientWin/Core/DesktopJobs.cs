using KNote.Ai;
using KNote.Ai.Jobs;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Service.ServicesCommands;
using Microsoft.Extensions.Logging;
using KNote.ClientWin.Resources;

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
        // The quick update of the semantic index that a search asks for (J6, T5): the search does not wait for it.
        Engine.Register(new IndexRefreshJob());
        // KNote Atlas, stage 3a (A1): the maintenance of the semantic index, off by default; with Staff in the repository (DesktopJobHost.CannotRun).
        Engine.Register(new IndexMaintenanceJob());
        // KNote Atlas, stage 3b (B6): the suggested relations, off by default; with Staff in the repository (DesktopJobHost.CannotRun).
        Engine.Register(new RelationsMaintenanceJob());
        // And the maintenance of the photos and the documents, off by default; with the app's chat providers (the repository's recommended LLM
        // among them) and Staff; when it did something, the index as after «Process pending resources» (on the UI thread, as a click).
        Engine.Register(new ResourcesMaintenanceJob(() => _store.Settings?.Ai?.Providers ?? [], provider => AiChatClientFactory.Create(provider),
            service => PostToUi(() => _store.SemanticIndex.Start(service, service.RepositoryRef?.Name, rebuild: false, cause: AtlasJobProgress.AfterResources))));
        // KNote Atlas, stage 3b (B17-B19): the scheduled summaries, on by default (without schedules it does nothing), with the app's chat
        // providers (the repository's recommended LLM among them) and Staff, emailed with the account of Options › Email (read each time).
        Engine.Register(new ScheduledSummariesJob(() => _store.Settings?.Ai?.Providers ?? [], provider => AiChatClientFactory.Create(provider),
            EmailAccount, new SmtpEmailSender(), NoEmailAccount));
        // KNote Atlas, stage 5 (K14): the maintenance of the knowledge base, off by default; with the app's chat providers (the repository's
        // recommended LLM among them) and Staff.
        Engine.Register(new KnowledgeMaintenanceJob(() => _store.Settings?.Ai?.Providers ?? [], provider => AiChatClientFactory.Create(provider)));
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

    /// <summary>
    /// The last autosave of the notes and the last check of the alarms of the app (T32): their timers note them (MessagesManagementCtrl), and
    /// the tab Scheduled shows them as «This computer» (they are not jobs of the engine; the check of the alarms runs as one, DesktopAlarms).
    /// </summary>
    public DateTime? LastAutoSave { get; set; }

    public DateTime? LastAlarmsCheck { get; set; }

    /// <summary>
    /// A job runs in the Ai lane: a run of KNote Atlas started now waits in the queue (since T.2b the windows don't refuse it: the engine
    /// queues it, one job at a time in the lane), and its window says it is queued until it starts.
    /// </summary>
    public bool AiLaneBusy => Engine.Snapshot().Any(j => j.Lane == EnumJobLane.Ai && j.State == EnumJobState.Running);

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
    /// A run of a window of its own (the three of KNote Atlas) as a job: its own cancellation, which the engine also cancels (the job
    /// canceled, the app closing); run gets how to tell the engine its progress (T.2b: the column Progress and the state of the panel,
    /// AtlasJobProgress); notRun, on the UI thread, if the job ended without running it (canceled while queued). automatic: KNote asks for it
    /// itself, after another run (the index after a summary or the resources): the panel shows it as KNote's.
    /// </summary>
    public Task RunOwnAsync(string kind, IKntService service, CancellationTokenSource own, Func<Action<AtlasJobProgress.Line>, Task<KntJobOutcome>> run,
        Action notRun, bool automatic = false) =>
        RunOwn(kind, service, owner: null, own, run, notRun, automatic).Completion;

    /// <summary>
    /// As RunOwnAsync, with its owner (several of a kind in a repository, one per owner: the summaries and translations, T.3a, T24) and the
    /// job in the engine (its place in the queue).
    /// </summary>
    public (Guid JobId, Task Completion) RunOwn(string kind, IKntService service, string owner, CancellationTokenSource own,
        Func<Action<AtlasJobProgress.Line>, Task<KntJobOutcome>> run, Action notRun, bool automatic = false)
    {
        var ui = SynchronizationContext.Current;
        var ran = false;
        Func<KntJobContext, Task<KntJobOutcome>> work = async context =>
        {
            ran = true;
            using (context.Cancel.Register(() => TryCancel(own)))
                return await run(line => context.Report(line.Done, line.Total, line.Text)).ConfigureAwait(false);
        };
        var repositoryId = service?.RepositoryRef?.RepositoryId ?? Guid.Empty;
        var jobId = automatic
            ? Engine.EnqueueAutomatic(repositoryId, kind, request: work, owner: owner, userName: _store.AppUserName)
            : Engine.Enqueue(repositoryId, kind, request: work, owner: owner, userName: _store.AppUserName);
        var completion = Engine.CompletionAsync(jobId);
        return (jobId, completion.ContinueWith(_ =>
        {
            if (ran)
                return;
            if (ui != null)
                ui.Post(_ => notRun(), null);
            else
                notRun();
        }, TaskScheduler.Default));
    }

    /// <summary>The jobs of the Ai lane running or queued now (what a new run of KNote Atlas would wait for, T24).</summary>
    public int AiJobsAhead() =>
        Engine.Snapshot().Count(j => j.Lane == EnumJobLane.Ai && (j.State == EnumJobState.Running || j.QueuePosition != null));

    /// <summary>The place of a job in the queue of its lane (1 = the next one), or 0 if it is not queued.</summary>
    public int QueuePositionOf(Guid jobId) => jobId == Guid.Empty ? 0 : Engine.Get(jobId)?.QueuePosition ?? 0;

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

    // What a job of these kinds runs: a function of its token (RunAsync) or of its context (RunOwnAsync, which reports its progress and how it ended).
    private static async Task<KntJobOutcome> RunRequestAsync(KntJobContext context)
    {
        if (context.Request is Func<KntJobContext, Task<KntJobOutcome>> withContext)
            return await withContext(context).ConfigureAwait(false) ?? KntJobOutcome.Done();
        else
            await ((Func<CancellationToken, Task>)context.Request)(context.Cancel).ConfigureAwait(false);
        return KntJobOutcome.Done();
    }

    internal static string NoEmailAccount => WinTexts.DesktopJobs_TheEmailAccountOfThisComputer;

    // The account of Options › Email, if it has a server and a sender; null: the summary is kept in its note and not emailed.
    private SmtpSettings EmailAccount() =>
        _store.Settings?.Notifications?.Email is { } email && !string.IsNullOrWhiteSpace(email.Host) && !string.IsNullOrWhiteSpace(email.FromAddress)
            ? SmtpSettings.FromConfig(email) : null;

    private void PostToUi(Action action)
    {
        if (_uiContext != null)
            _uiContext.Post(_ => action(), null);
        else
            action();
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

    // «Background work on this computer» (T1, T36, Options: GeneralConfig.BackgroundWork, off by default): read each time.
    public bool AutomaticWork => _store.Settings?.General?.BackgroundWork ?? false;

    public IReadOnlyList<Guid> Repositories() =>
        _store.GetAllServiceRef().Select(s => s.RepositoryRef?.RepositoryId ?? Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();

    // The ServiceRef's service; null if the repository is no longer linked (a run of a window keeps its own).
    public IKntService CreateService(Guid repositoryId, string userName) => _store.GetServiceRefByRepositoryId(repositoryId)?.Service;

    // The app's services are its ServiceRef's: they are kept.
    public void ReleaseService(IKntService service)
    {
    }

    // Stage 3a, A5: the maintenance of the index and of the photos and documents runs (and the suggested relations and the scheduled summaries,
    // stage 3b) with the user of the app, Staff or higher in that repository (the role of its command).
    public string CannotRun(Guid? repositoryId, IKntJob job)
    {
        var command = job switch
        {
            IndexMaintenanceJob => typeof(KntSemanticSearchMaintainIndexAsyncCommand),
            RelationsMaintenanceJob => typeof(KntRelationsMaintainAsyncCommand),
            ResourcesMaintenanceJob => typeof(KntResourceContentPrepareMaintenanceAsyncCommand),
            ScheduledSummariesJob => typeof(KntSummaryTakeScheduledSummaryAsyncCommand),
            KnowledgeMaintenanceJob => typeof(KntKnowledgeNextCardToMaintainAsyncCommand),
            _ => null
        };
        if (command == null || repositoryId is not Guid id)
            return null;
        var service = _store.GetServiceRefByRepositoryId(id)?.Service;
        return service != null && _store.Security.IsAuthorized(command, service) ? null : JobTexts.NeedsStaff;
    }
}

/// <summary>
/// Who brings the semantic index up to date for the searches of the app (J6, T5, T14): the IndexRefreshJob of the repository of the
/// service in the app's engine, asked for by the user of the app (one at most for each repository, queued or running).
/// </summary>
public sealed class DesktopIndexRefresher : IKntIndexRefresher
{
    private readonly Store _store;

    public DesktopIndexRefresher(Store store)
    {
        _store = store;
    }

    public bool Request(IKntService service)
    {
        var repositoryId = service?.RepositoryRef?.RepositoryId ?? Guid.Empty;
        if (repositoryId == Guid.Empty || _store.GetServiceRefByRepositoryId(repositoryId) == null)
            return false;
        _store.Jobs.Engine.Enqueue(repositoryId, JobKinds.IndexRefresh, userName: _store.AppUserName);
        return true;
    }

    // Stage 3a, A3: a note changed; the maintenance of the index runs 5 minutes after the last change, and the suggested relations 6
    // (stage 3b, B24), if this app keeps them.
    public void Nudge(IKntService service)
    {
        var repositoryId = service?.RepositoryRef?.RepositoryId ?? Guid.Empty;
        if (repositoryId != Guid.Empty && _store.Jobs?.Engine != null)
        {
            _store.Jobs.Engine.Nudge(repositoryId, JobKinds.IndexMaintenance, IndexMaintenanceJob.NudgeDelay);
            // Stage 3b, B24: the suggested relations, after the index.
            _store.Jobs.Engine.Nudge(repositoryId, JobKinds.RelationsMaintenance, RelationsMaintenanceJob.NudgeDelay);
        }
    }
}
