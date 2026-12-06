using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// «Scheduled jobs settings» (KNote's background jobs, T.3b, T34): the schedule of the periodic jobs of the app in a repository (the purge
/// of the history), from the panel «Background jobs», tab Scheduled. Admin of the repository. The editing rules are JobSettingsEdit
/// (Model), the same as the Web's; saving keeps only the jobs that are not as their defaults (JobScheduledRules.Merge), is noted in the
/// history by the Service and the app's engine reads them at once. Modal.
/// </summary>
[KntAuthorize(EnumRoles.Admin)]
public class JobSettingsCtrl : CtrlViewBase<IViewJobSettings>
{
    #region Constructor

    public JobSettingsCtrl(Store store, IKntService service) : base(store)
    {
        ControllerName = JobTexts.SettingsTitle;
        Service = service;
    }

    #endregion

    #region Properties

    public IKntService Service { get; }

    protected override IKntService AuthorizationResource => Service;

    public string Title => $"{JobTexts.SettingsTitle} [{Service?.RepositoryRef?.Name}]";

    /// <summary>The periodic jobs of the app in the repository, as the editor shows them.</summary>
    public List<JobSettingsEdit> Jobs { get; private set; } = new();

    public string Error { get; private set; }

    /// <summary>The settings were saved (the panel reads Scheduled again).</summary>
    public bool Saved { get; private set; }

    #endregion

    #region Controller implementation

    protected override IViewJobSettings CreateView() =>
        Store.FactoryViews.Registry.Resolve<JobSettingsCtrl, IViewJobSettings>(this);

    #endregion

    #region Public methods

    /// <summary>Reads the settings (saved, or their defaults); false (with its error in Error) if they can't be read.</summary>
    public async Task<bool> LoadAsync()
    {
        Error = null;
        var saved = await Service.Jobs.GetSettingsAsync();
        if (!saved.IsValid)
        {
            Error = saved.ErrorMessage;
            return false;
        }
        Jobs = Store.Jobs.Engine.PeriodicKinds().Select(p => JobSettingsEdit.From(saved.Entity.For(p.Kind, p.Defaults))).ToList();
        return true;
    }

    /// <summary>Saves the settings edited; false (with its error in Error) if one is not valid or they can't be saved.</summary>
    public async Task<bool> SaveAsync()
    {
        Error = null;
        var edited = new List<JobSettingsDto>();
        foreach (var job in Jobs)
        {
            var (settings, error) = job.ToSettings();
            if (error != null)
            {
                Error = error;
                return false;
            }
            edited.Add(settings);
        }

        var saved = await Service.Jobs.GetSettingsAsync();
        if (!saved.IsValid)
        {
            Error = saved.ErrorMessage;
            return false;
        }
        var periodic = Store.Jobs.Engine.PeriodicKinds();
        var result = await Service.Jobs.SaveSettingsAsync(JobScheduledRules.Merge(saved.Entity, edited, periodic));
        if (!result.IsValid)
        {
            Error = result.ErrorMessage;
            return false;
        }
        if (Service.RepositoryRef?.RepositoryId is Guid repositoryId && repositoryId != Guid.Empty)
            await Store.Jobs.Engine.RefreshAsync(repositoryId);
        Saved = true;
        return true;
    }

    #endregion
}
