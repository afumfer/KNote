using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// The panel «Background jobs» of the app (KNote's background jobs, T.2b, T16: the tab Now), Tools › «Background jobs ...» and the
/// indicator of the status bar: what runs and what is queued in the app's engine (Store.Jobs), read again at each change of a job
/// (JobChanged). «Cancel»: the jobs the user of the app asked for; an Admin of the repository of the job, any (of the installation, an
/// Admin of the app). T.3b, the tab Scheduled (LoadScheduledAsync, off the UI thread): «Run now» (ProjectManager in the repository of the
/// job) and «Settings ...» (JobSettingsCtrl, Admin). T.3c, the tab Log (T49): the rows of the background jobs of a linked repository (the
/// active one first) in the last days, read again when one of its jobs stops running, with «Open note ...» (T48). One window, not modal:
/// KNoteManagementCtrl keeps it and shows it again. Any user.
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
    /// The tab Scheduled (T.3b): the periodic jobs of its repository (JobScheduledRules.Rows: the app's, with their settings, and, only
    /// seen, the ones another installation runs, T35), then, whatever the repository, the tasks of this computer (the autosave and the
    /// alarms check, T32).
    /// </summary>
    public List<ScheduledLine> Scheduled { get; private set; } = new();

    /// <summary>The repository of the tab Scheduled: the one chosen or, once read, the first of Repositories (null until then).</summary>
    public Guid? ScheduledRepositoryId { get; set; }

    /// <summary>Why the jobs of the repository of Scheduled could not be read, or null.</summary>
    public string ScheduledError { get; private set; }

    /// <summary>A row of Scheduled with its texts; Row is null for a task of this computer.</summary>
    public sealed record ScheduledLine(Guid? RepositoryId, string Repository, string Job, string Schedule, string HandledBy, string LastRun,
        string State, JobScheduledDto Row)
    {
        public bool CanRunNow => Row?.RunsHere == true;
    }

    /// <summary>A linked repository, to choose the one of the tabs Scheduled and Log: its id and its name.</summary>
    public sealed record LinkedRepository(Guid RepositoryId, string Name)
    {
        public override string ToString() => Name;
    }

    /// <summary>The linked repositories the tabs Scheduled and Log (T49) choose from, the active one first.</summary>
    public List<LinkedRepository> Repositories
    {
        get
        {
            var active = Store.GetActiveOrDefaultServiceRef()?.RepositoryRef?.RepositoryId;
            return Store.GetAllServiceRef()
                .Where(s => s.RepositoryRef?.RepositoryId is Guid id && id != Guid.Empty)
                .Select(s => new LinkedRepository(s.RepositoryRef.RepositoryId, s.Name))
                .OrderBy(r => r.RepositoryId == active ? 0 : 1)
                .ToList();
        }
    }

    /// <summary>The repository of the tab Log (null: the first of Repositories).</summary>
    public Guid? LogRepositoryId { get; set; }

    /// <summary>The rows read of the tab Log, the newest first; null until it is read.</summary>
    public List<KLogDto> Log { get; private set; }

    public int LogTotal { get; private set; }

    public bool LogHasMore => Log != null && Log.Count < LogTotal;

    /// <summary>Why the tab Log could not be read, or null.</summary>
    public string LogError { get; private set; }

    /// <summary>The header of the tab Log: how many rows, or that there are none.</summary>
    public string LogSummary => Log == null ? "" : LogTotal == 0 ? JobTexts.NothingLogged : JobTexts.LogSummary(LogTotal);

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
        job.RepositoryId is Guid id && id != Guid.Empty ? Store.GetServiceRefByRepositoryId(id)?.Name ?? "" : WinTexts.BackgroundJobs_ThisComputer;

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
    /// Reads Scheduled again: the settings and states of its repository, off the UI thread; the last answer wins (a slower one that
    /// arrives after is dropped).
    /// </summary>
    public async Task LoadScheduledAsync()
    {
        var version = ++_scheduledVersion;
        var serviceRef = ServiceRefOf(ScheduledRepositoryId);
        // Kept: the tab stays in the repository it shows when another one becomes the active one.
        ScheduledRepositoryId = serviceRef?.RepositoryRef.RepositoryId;
        var engine = Store.Jobs.Engine;
        var (lines, error) = await Task.Run(async () =>
        {
            var found = new List<ScheduledLine>();
            if (serviceRef == null)
                return (found, (string)null);
            try
            {
                var service = serviceRef.Service;
                var settings = await service.Jobs.GetSettingsAsync().ConfigureAwait(false);
                var states = await service.Jobs.GetStatesAsync().ConfigureAwait(false);
                if (!settings.IsValid || !states.IsValid)
                    return (found, settings.IsValid ? states.ErrorMessage : settings.ErrorMessage);
                var repositoryId = serviceRef.RepositoryRef.RepositoryId;
                foreach (var row in JobScheduledRules.Rows(repositoryId, engine.PeriodicKinds(), settings.Entity, states.Entity, engine.Snapshot(),
                             engine.Holder, DateTime.UtcNow))
                    found.Add(new ScheduledLine(repositoryId, serviceRef.Name, JobTexts.KindName(row.Kind), JobTexts.Schedule(row.Settings),
                        row.HandledBy, JobTexts.LastRun(row.LastRun), row.RunsHere ? JobTexts.ScheduledState(row) : row.Progress, row));
                return (found, null);
            }
            catch (Exception ex)
            {
                return (found, ex.Message);
            }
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
        ScheduledError = error == null ? null : string.Format(WinTexts.BackgroundJobs_TheScheduledJobsOfCouldNot, serviceRef.Name, error);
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
            Store.NotifyAccessDenied(string.Format(WinTexts.BackgroundJobs_RunningAScheduledJobNowNeeds, EnumRoles.ProjectManager, service.RepositoryRef?.Name));
            return false;
        }
        Store.Jobs.Engine.RunNow(repositoryId, line.Row.Kind, Store.AppUserName);
        Load();
        View.RefreshView();
        return true;
    }

    /// <summary>
    /// «Settings ...»: the settings of the scheduled jobs of the repository of the line (or, without one, the repository of the tab),
    /// Admin; saved, Scheduled is read again.
    /// </summary>
    public async Task OpenSettingsAsync(ScheduledLine line)
    {
        var serviceRef = line?.RepositoryId is Guid repositoryId ? Store.GetServiceRefByRepositoryId(repositoryId) : ServiceRefOf(ScheduledRepositoryId);
        if (serviceRef == null)
        {
            View.ShowInfo(WinTexts.BackgroundJobs_ThereIsNoRepositoryLinked);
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

    /// <summary>
    /// Reads the tab Log again (T49): the first 100 rows of the background jobs of its repository in the last days, with the query of
    /// «Repository changes» (EntityName Job), off the UI thread; the last answer wins. False if it could not (LogError says why).
    /// </summary>
    public Task<bool> LoadLogAsync() => ReadLogAsync(more: false);

    /// <summary>«Show more»: the next 100 rows of the tab Log.</summary>
    public Task<bool> LoadMoreLogAsync() => LogHasMore ? ReadLogAsync(more: true) : Task.FromResult(true);

    public bool CanOpenLog(KLogDto row) => JobNotesOpener.CanOpen(row, _logNotes);

    public string LogOpenText(KLogDto row) => JobNotesOpener.OpenText(row, _logNotes);

    /// <summary>«Open note ...» of a row of the tab Log: its note or, with several, the one chosen (T48).</summary>
    public async Task OpenLogNoteAsync(KLogDto row)
    {
        if (CanOpenLog(row))
            await JobNotesOpener.OpenAsync(Store, LogService(), row, _logNotes, View);
    }

    #endregion

    #region Private methods

    private int _scheduledVersion;
    private int _logVersion;
    private readonly HashSet<Guid> _logNotes = new();
    // The last state seen of each job (the tab Log is read again when one stops running).
    private readonly Dictionary<Guid, EnumJobState> _seenStates = new();

    private IKntService LogService() => ServiceRefOf(LogRepositoryId)?.Service;

    // The repository chosen in a tab or, without one (or no longer linked), the first of Repositories.
    private ServiceRef ServiceRefOf(Guid? repositoryId)
    {
        var repositories = Repositories;
        var repository = repositories.FirstOrDefault(r => r.RepositoryId == repositoryId) ?? repositories.FirstOrDefault();
        return repository == null ? null : Store.GetServiceRefByRepositoryId(repository.RepositoryId);
    }

    private async Task<bool> ReadLogAsync(bool more)
    {
        var version = ++_logVersion;
        var service = LogService();
        if (service == null)
        {
            Log = new();
            LogTotal = 0;
            _logNotes.Clear();
            LogError = null;
            return true;
        }
        var query = new RepositoryChangesQueryDto { EntityName = HistoryEntities.Job, Skip = more ? Log?.Count ?? 0 : 0 };
        Result<RepositoryChangesPageDto> result;
        try
        {
            result = await Task.Run(() => service.History.GetRepositoryChangesAsync(query));
        }
        catch (Exception ex)
        {
            result = new Result<RepositoryChangesPageDto>(null);
            result.AddErrorMessage(ex.Message);
        }
        if (version != _logVersion)
            return false;
        if (!result.IsValid || result.Entity == null)
        {
            LogError = string.Format(WinTexts.BackgroundJobs_TheLogOfTheBackgroundJobs, result.ErrorMessage);
            return false;
        }
        LogError = null;
        var page = result.Entity;
        if (!more || Log == null)
        {
            Log = page.Rows.ToList();
            _logNotes.Clear();
        }
        else
            Log = Log.Concat(page.Rows.Where(r => Log.All(k => k.KLogId != r.KLogId))).ToList();
        _logNotes.UnionWith(page.ExistingNotes ?? new());
        LogTotal = page.Total;
        return true;
    }

    // A job of the repository of the tab Log that stops running (the engine notes its run before): the tab, if it was read, is read again.
    private async void ReloadLogOnChange(JobSnapshotDto job, EnumJobState? previous)
    {
        var stopped = job.State is EnumJobState.Completed or EnumJobState.Failed or EnumJobState.Canceled
            || (previous == EnumJobState.Running && job.State != EnumJobState.Running);
        if (Log == null || !stopped || job.RepositoryId is not Guid id)
            return;
        if (LogService() is not IKntService service || service.RepositoryRef?.RepositoryId != id)
            return;
        try
        {
            if (await LoadLogAsync() && IsShown)
                View.RefreshView();
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "Reading the log of the background jobs failed.");
        }
    }

    // A periodic job of the repository of the tab that starts or ends (not each progress): Scheduled is read again.
    private readonly Dictionary<Guid, EnumJobState> _lastStates = new();

    private async void ReloadScheduledOnChange(JobSnapshotDto job)
    {
        if (!Scheduled.Any(l => l.CanRunNow && l.RepositoryId == job.RepositoryId && string.Equals(l.Row.Kind, job.Kind, StringComparison.OrdinalIgnoreCase)))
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
        var job = message.Job;
        EnumJobState? previous = _seenStates.TryGetValue(job.JobId, out var state) ? state : null;
        _seenStates[job.JobId] = job.State;
        Load();
        View.RefreshView();
        ReloadScheduledOnChange(job);
        if (previous != job.State)
            ReloadLogOnChange(job, previous);
    }

    #endregion
}
