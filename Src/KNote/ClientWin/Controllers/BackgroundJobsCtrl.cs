using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// The panel «Background jobs» of the app (KNote's background jobs, T.2b, T16: the tab Now), Tools › «Background jobs ...» and the
/// indicator of the status bar: what runs and what is queued in the app's engine (Store.Jobs), read again at each change of a job
/// (JobChanged). «Cancel»: the jobs the user of the app asked for; an Admin of the repository of the job, any (of the installation, an
/// Admin of the app). One window, not modal: KNoteManagementCtrl keeps it and shows it again. Any user.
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

    #endregion

    #region Private methods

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
    }

    #endregion
}
