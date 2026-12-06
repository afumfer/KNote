using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Jobs;
using Microsoft.Extensions.Logging;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// The panel «Background jobs» of the app (KNote's background jobs, T.2b, T16: the tab Now), Tools › «Background jobs ...» and the
/// indicator of the status bar: what runs and what is queued in the app's engine (Store.Jobs), read again at each change of a job
/// (JobChanged). «Cancel»: the jobs the user of the app asked for; an Admin of the repository of the job, any (of the installation, an
/// Admin of the app). T.3b, the tab Scheduled (LoadScheduledAsync, off the UI thread): «Run now» (ProjectManager in the repository of the
/// job) and «Settings ...» (JobSettingsCtrl, Admin). One window, not modal: KNoteManagementCtrl keeps it and shows it again. Any user.
/// </summary>
[KntAuthorize(EnumRoles.Guest, AuthorizationScope.Application)]
public class BackgroundJobsCtrl : CtrlViewBase<IViewBackgroundJobs>
{
    #region Constructor

    public BackgroundJobsCtrl(Store store) : base(store)
    {
        ControllerName = JobTexts.PanelTitle;
    }

    #endregion

    #region Properties

    /// <summary>The tab Now: what runs first, then the queue of each lane.</summary>
    public List<JobSnapshotDto> Jobs { get; private set; } = new();

    public bool IsShown { get; private set; }

    /// <summary>
    /// The tab Scheduled (T.3b): the periodic jobs of each linked repository (JobScheduledRules.Rows: the app's, with their settings, and,
    /// only seen, the ones another installation runs, T35), then the tasks of this computer (the autosave and the alarms check, T32).
    /// </summary>
    public List<ScheduledLine> Scheduled { get; private set; } = new();

    /// <summary>Why Scheduled could not be read (a repository that fails is left out and said here), or null.</summary>
    public string ScheduledError { get; private set; }

    /// <summary>A row of Scheduled with its texts; Row is null for a task of this computer.</summary>
    public sealed record ScheduledLine(Guid? RepositoryId, string Repository, string Job, string Schedule, string HandledBy, string LastRun,
        string State, JobScheduledDto Row)
    {
        public bool CanRunNow => Row?.RunsHere == true;
    }

    #endregion

    #region Controller implementation

    protected override IViewBackgroundJobs CreateView() =>
        Store.FactoryViews.Registry.Resolve<BackgroundJobsCtrl, IViewBackgroundJobs>(this);

    protected override Result<EControllerResult> OnInitialized()
    {
        var result = base.OnInitialized();
        Load();
        Store.Events.Subscribe<JobChanged>(OnJobChanged);
        IsShown = true;
        return result;
    }

    protected override Result<EControllerResult> OnFinalized()
    {
        Store.Events.Unsubscribe<JobChanged>(OnJobChanged);
        IsShown = false;
        return base.OnFinalized();
    }

    #endregion

    #region Public methods

    /// <summary>What runs and what is queued now in the app's engine.</summary>
    public void Load() => Jobs = JobPanelRules.Now(Store.Jobs.Engine.Snapshot());

    public string KindText(JobSnapshotDto job) => JobTexts.KindName(job.Kind);

    /// <summary>The name of the repository of a job; a job of the installation (the alarms), «This computer».</summary>
    public string RepositoryText(JobSnapshotDto job) =>
        job.RepositoryId is Guid id && id != Guid.Empty ? Store.GetServiceRefByRepositoryId(id)?.Name ?? "" : "This computer";

    public bool CanCancel(JobSnapshotDto job) => JobPanelRules.CanCancel(job, Store.AppUserName, IsAdminOf(job));

    /// <summary>«Cancel»: a queued job is taken out; a running one is asked to stop (what is done is kept). False if it can't.</summary>
    public bool Cancel(JobSnapshotDto job)
    {
        if (job == null || !CanCancel(job))
            return false;
        var canceled = Store.Jobs.Engine.Cancel(job.JobId);
        Load();
        View.RefreshView();
        return canceled;
    }

    /// <summary>
    /// Reads Scheduled again: the settings and states of each linked repository, off the UI thread; the last answer wins (a slower one that
    /// arrives after is dropped).
    /// </summary>
    public async Task LoadScheduledAsync()
    {
        var version = ++_scheduledVersion;
        var repositories = Store.GetAllServiceRef().Where(s => s.RepositoryRef?.RepositoryId is Guid id && id != Guid.Empty).ToList();
        var engine = Store.Jobs.Engine;
        var (lines, errors) = await Task.Run(async () =>
        {
            var found = new List<ScheduledLine>();
            var failed = new List<string>();
            var snapshot = engine.Snapshot();
            var periodic = engine.PeriodicKinds();
            foreach (var serviceRef in repositories)
            {
                try
                {
                    var service = serviceRef.Service;
                    var settings = await service.Jobs.GetSettingsAsync().ConfigureAwait(false);
                    var states = await service.Jobs.GetStatesAsync().ConfigureAwait(false);
                    if (!settings.IsValid || !states.IsValid)
                    {
                        failed.Add($"{serviceRef.Name}: {(settings.IsValid ? states.ErrorMessage : settings.ErrorMessage)}");
                        continue;
                    }
                    var repositoryId = serviceRef.RepositoryRef.RepositoryId;
                    foreach (var row in JobScheduledRules.Rows(repositoryId, periodic, settings.Entity, states.Entity, snapshot, engine.Holder, DateTime.UtcNow))
                        found.Add(new ScheduledLine(repositoryId, serviceRef.Name, JobTexts.KindName(row.Kind), JobTexts.Schedule(row.Settings),
                            row.HandledBy, JobTexts.LastRun(row.LastRun), row.RunsHere ? JobTexts.ScheduledState(row) : row.Progress, row));
                }
                catch (Exception ex)
                {
                    failed.Add($"{serviceRef.Name}: {ex.Message}");
                }
            }
            return (found, failed);
        });
        if (version != _scheduledVersion)
            return;

        var general = Store.Settings.General;
        var now = DateTime.Now;
        lines.Add(new ScheduledLine(null, JobTexts.ThisComputerTasks, JobTexts.AutoSave, JobTexts.AppTaskSchedule(general.AutoSaveActivated, general.AutoSaveSeconds),
            JobTexts.ThisComputer, JobTexts.AppTaskLast(Store.Jobs.LastAutoSave, now), "", null));
        lines.Add(new ScheduledLine(null, JobTexts.ThisComputerTasks, JobTexts.AlarmsCheck, JobTexts.AppTaskSchedule(general.AlarmActivated, general.AlarmSeconds),
            JobTexts.ThisComputer, JobTexts.AppTaskLast(Store.Jobs.LastAlarmsCheck, now), "", null));
        Scheduled = lines;
        ScheduledError = errors.Count == 0 ? null : $"Some repositories could not be read: {string.Join(" · ", errors)}";
        if (IsShown)
            View.RefreshView();
    }

    /// <summary>«Run now» (ProjectManager and up in its repository): the job is asked for now (it goes to the tab Now). False if it can't.</summary>
    public bool RunNow(ScheduledLine line)
    {
        if (line?.CanRunNow != true || line.RepositoryId is not Guid repositoryId)
            return false;
        var service = Store.GetServiceRefByRepositoryId(repositoryId)?.Service;
        if (service == null)
            return false;
        if (!Store.Security.IsAuthorized(new KntAuthorizeAttribute(EnumRoles.ProjectManager), service))
        {
            Store.NotifyAccessDenied($"Running a scheduled job now needs the role {EnumRoles.ProjectManager} in the repository {service.RepositoryRef?.Name}.");
            return false;
        }
        Store.Jobs.Engine.RunNow(repositoryId, line.Row.Kind, Store.AppUserName);
        Load();
        View.RefreshView();
        return true;
    }

    /// <summary>
    /// «Settings ...»: the settings of the scheduled jobs of the repository of the line (or, without one, the active repository), Admin;
    /// saved, Scheduled is read again.
    /// </summary>
    public async Task OpenSettingsAsync(ScheduledLine line)
    {
        var serviceRef = line?.RepositoryId is Guid repositoryId ? Store.GetServiceRefByRepositoryId(repositoryId) : Store.GetActiveOrDefaultServiceRef();
        if (serviceRef == null)
        {
            View.ShowInfo("There is no repository linked.");
            return;
        }
        var settingsCtrl = new JobSettingsCtrl(Store, serviceRef.Service);
        if (!settingsCtrl.CheckAccess())
            return;
        if (!await settingsCtrl.LoadAsync())
        {
            View.ShowInfo(settingsCtrl.Error);
            settingsCtrl.Finalize();
            return;
        }
        settingsCtrl.RunModal();
        if (settingsCtrl.Saved)
            await LoadScheduledAsync();
    }

    #endregion

    #region Private methods

    private int _scheduledVersion;

    // A periodic job that starts or ends (not each progress): Scheduled is read again.
    private readonly Dictionary<Guid, EnumJobState> _lastStates = new();

    private async void ReloadScheduledOnChange(JobSnapshotDto job)
    {
        if (!Scheduled.Any(l => l.CanRunNow && string.Equals(l.Row.Kind, job.Kind, StringComparison.OrdinalIgnoreCase)))
            return;
        if (_lastStates.TryGetValue(job.JobId, out var state) && state == job.State)
            return;
        _lastStates[job.JobId] = job.State;
        try
        {
            await LoadScheduledAsync();
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "Reading the scheduled jobs failed.");
        }
    }

    private bool IsAdminOf(JobSnapshotDto job)
    {
        if (job.RepositoryId is not Guid id || id == Guid.Empty)
            return Store.Security.ApplicationRole >= EnumRoles.Admin;
        var service = Store.GetServiceRefByRepositoryId(id)?.Service;
        return service != null && Store.Security.GetRepositoryRole(service) >= EnumRoles.Admin;
    }

    private void OnJobChanged(JobChanged message)
    {
        if (!IsShown)
            return;
        Load();
        View.RefreshView();
        ReloadScheduledOnChange(message.Job);
    }

    #endregion
}
