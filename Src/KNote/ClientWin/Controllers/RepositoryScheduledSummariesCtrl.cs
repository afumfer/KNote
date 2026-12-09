using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.ServicesCommands;
using Microsoft.Extensions.Logging;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// Section «Scheduled summaries» of the KNote Atlas window (AtlasCtrl; KNote Atlas, stage 3b, B20, CU-21), as the web's tab: the period
/// summaries that KNote makes by itself and emails (the job «Scheduled summaries», ScheduledSummariesJob, in this app with «Background work
/// on this computer»), with their next time, their last result and the error of their email. «New…» and «Edit…» (ScheduledSummaryEditorCtrl,
/// modal) and «Delete» save the whole list at once (nothing is left pending); «Run now» marks the last period of one and asks the job for
/// it (as the Server's endpoint: the command, then the engine), and says why it is not made here if it is not; «Open last summary», its
/// note in the note editor. The list is read again when the job of the repository changes state. Included in the KNote Atlas window (no
/// [KntAuthorize]: it decides, by the role of the commands, ProjectManager).
/// </summary>
public class RepositoryScheduledSummariesCtrl : CtrlViewEmbeddableBase<IViewScheduledSummaries>
{
    #region Private fields

    private readonly Dictionary<Guid, EnumJobState> _jobStates = new();
    private int _version;

    #endregion

    #region Constructor

    public RepositoryScheduledSummariesCtrl(Store store) : base(store)
    {
        ControllerName = ScheduledSummaryRules.Title;
        Store.Events.Subscribe<JobChanged>(OnJobChanged);
    }

    #endregion

    #region Properties

    public IKntService Service { get; private set; }

    // The schedules with their state and the model; null while it is read or if the read failed (LoadFailed).
    public ScheduledSummariesInfoDto Info { get; private set; }

    public List<ScheduledSummaryDto> Schedules => Info?.Schedules ?? new();

    public bool LoadFailed { get; private set; }

    public string StatusText => Info != null ? ScheduledSummaryRules.ModelText(Info.LlmModel)
        : LoadFailed ? ScheduledSummaryRules.LoadFailed : "Reading…";

    // The mark of the note citations of the repository, for the notes of the results.
    public string Mark => Service?.RepositoryRef?.CitationMark ?? NoteCitationLinker.DefaultMark;

    public bool MeaningAvailable { get; private set; }

    public List<PeriodConceptRules.Choice> ConceptChoices { get; private set; } = new();

    public bool CanSave => Service != null && Store.Security.IsAuthorized(typeof(KntSummarySaveScheduledSummariesAsyncCommand), Service);

    public bool IsBusy { get; private set; }

    // Runs the dialog of a schedule and gives the schedule accepted, or null (replaced by the tests).
    internal Func<ScheduledSummaryEditorCtrl, ScheduledSummaryDto> RunEditor { get; set; }

    // Opens a note in the note editor (replaced by the tests).
    internal Func<IKntService, Guid, Task<bool>> OpenNote { get; set; }

    #endregion

    #region Controller implementation

    protected override IViewScheduledSummaries CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<RepositoryScheduledSummariesCtrl, IViewScheduledSummaries>(this);
    }

    #endregion

    #region Public methods

    // The repository of the window: what the dialog needs (whether it can search by meaning, the attributes «By concept») and the list.
    public async Task LoadAsync(IKntService service)
    {
        Service = service;
        Info = null;
        LoadFailed = false;
        View.RefreshView();
        MeaningAvailable = await OffUiThread.RunAsync(() => Store.CanSearchByMeaningAsync(service));
        var choices = await ConceptChoicesAsync(service);
        if (service != Service)
            return;
        ConceptChoices = choices;
        await ReadAsync();
    }

    // The list again (Refresh, after a change, when the job changes); a read that a newer one left behind is not shown.
    public async Task ReadAsync()
    {
        var service = Service;
        if (service == null)
            return;
        var version = ++_version;
        try
        {
            var result = await OffUiThread.RunAsync(() => service.Summaries.GetScheduledSummariesAsync());
            if (version != _version || service != Service)
                return;
            LoadFailed = !result.IsValid;
            if (result.IsValid)
                Info = result.Entity;
            else
                ShowResultError(result);
        }
        catch (Exception ex)
        {
            if (version != _version || service != Service)
                return;
            LoadFailed = true;
            View.ShowInfo(ex.Message, ControllerName);
        }
        View.RefreshView();
    }

    public ScheduledSummaryStateDto StateOf(ScheduledSummaryDto schedule) =>
        schedule == null ? null : Info?.States.FirstOrDefault(s => s.ScheduleId == schedule.ScheduleId);

    // The texts of the columns of a row.
    public string WhenText(ScheduledSummaryDto schedule) => ScheduledSummaryRules.FrequencyText(schedule);

    public string NextText(ScheduledSummaryDto schedule) => ScheduledSummaryRules.NextText(schedule, DateTime.Now);

    public string FolderText(ScheduledSummaryDto schedule) => schedule.FolderPath ?? ScheduledSummaryRules.AllFolders;

    public string ResultText(ScheduledSummaryDto schedule) => ScheduledSummaryRules.ResultText(StateOf(schedule), Mark);

    public string EmailText(ScheduledSummaryDto schedule) => ScheduledSummaryRules.EmailText(schedule, StateOf(schedule));

    public bool EmailFailed(ScheduledSummaryDto schedule) => !string.IsNullOrEmpty(StateOf(schedule)?.EmailError);

    // The note of its last summary done.
    public Guid? LastNote(ScheduledSummaryDto schedule) =>
        StateOf(schedule) is { Result: EnumScheduledSummaryResult.Done, NoteId: Guid noteId } ? noteId : null;

    public Task<bool> NewAsync() => EditAndSaveAsync(null);

    public Task<bool> EditAsync(ScheduledSummaryDto schedule) => schedule == null ? Task.FromResult(false) : EditAndSaveAsync(schedule);

    public async Task<bool> DeleteAsync(ScheduledSummaryDto schedule)
    {
        if (schedule == null || Info == null)
            return false;
        if (View.ShowInfo(ScheduledSummaryRules.DeleteQuestion(schedule), "Delete scheduled summary", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            return false;
        return await SaveAsync(Schedules.Where(s => s.ScheduleId != schedule.ScheduleId).ToList());
    }

    /// <summary>
    /// «Run now»: the last period of the schedule is marked, and the job asked for here (as the Server's endpoint). What the command says
    /// (the job off, no recommended LLM, kept by another installation) is shown; and, if nobody else makes it, that this computer does not
    /// do the automatic work.
    /// </summary>
    public async Task<bool> RunNowAsync(ScheduledSummaryDto schedule)
    {
        if (schedule == null || Service == null || IsBusy)
            return false;
        IsBusy = true;
        try
        {
            var result = await Service.Summaries.RunScheduledSummaryNowAsync(schedule.ScheduleId);
            if (!result.IsValid)
            {
                ShowResultError(result);
                return false;
            }
            if (Service.RepositoryRef?.RepositoryId is Guid repositoryId && repositoryId != Guid.Empty)
                Store.Jobs?.Engine.RunNow(repositoryId, JobKinds.ScheduledSummaries, Store.AppUserName);
            var notice = result.Entity ?? (Store.Jobs?.Host.AutomaticWork == false ? NotDoneHere : null);
            if (notice != null)
                View.ShowInfo(notice, schedule.Name);
            await ReadAsync();
            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message, ControllerName);
            return false;
        }
        finally
        {
            IsBusy = false;
            View.RefreshView();
        }
    }

    // «Background work on this computer» off and nobody else keeping the job: this app does not make it.
    public const string NotDoneHere = "«Background work on this computer» is off (Options › Global options): it is made by the installation "
        + "that keeps the job «Scheduled summaries» (Background jobs › Scheduled), or here when it is turned on.";

    public async Task<bool> OpenLastSummaryAsync(ScheduledSummaryDto schedule)
    {
        if (Service == null || LastNote(schedule) is not Guid noteId)
            return false;
        return await (OpenNote ?? OpenInEditorAsync)(Service, noteId);
    }

    public override void Dispose()
    {
        Store.Events.Unsubscribe<JobChanged>(OnJobChanged);
        base.Dispose();
    }

    #endregion

    #region Private methods

    private async Task<bool> EditAndSaveAsync(ScheduledSummaryDto schedule)
    {
        if (Service == null || Info == null || IsBusy)
            return false;
        var editor = new ScheduledSummaryEditorCtrl(Store, Service, schedule, Schedules.Where(s => !ReferenceEquals(s, schedule)), MeaningAvailable,
            ConceptChoices);
        var edited = (RunEditor ?? RunModal)(editor);
        if (edited == null)
            return false;
        var list = schedule == null
            ? Schedules.Append(edited).ToList()
            : Schedules.Select(s => s.ScheduleId == schedule.ScheduleId ? edited : s).ToList();
        return await SaveAsync(list);
    }

    private async Task<bool> SaveAsync(List<ScheduledSummaryDto> list)
    {
        IsBusy = true;
        View.RefreshView();
        try
        {
            var result = await Service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto { Schedules = list });
            if (!result.IsValid)
            {
                ShowResultError(result);
                return false;
            }
            await ReadAsync();
            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message, ControllerName);
            return false;
        }
        finally
        {
            IsBusy = false;
            View.RefreshView();
        }
    }

    private static ScheduledSummaryDto RunModal(ScheduledSummaryEditorCtrl editor)
    {
        var result = editor.RunModal();
        return result.Entity == EControllerResult.Executed ? editor.Result : null;
    }

    private async Task<bool> OpenInEditorAsync(IKntService service, Guid noteId)
    {
        var editor = new NoteEditorCtrl(Store);
        if (await editor.LoadModelById(service, noteId, false))
        {
            editor.Run();
            return true;
        }
        editor.Dispose();
        return false;
    }

    private async Task<List<PeriodConceptRules.Choice>> ConceptChoicesAsync(IKntService service)
    {
        try
        {
            var attributes = await OffUiThread.RunAsync(() => service.KAttributes.GetAllAsync());
            return attributes.IsValid ? PeriodConceptRules.Choices(attributes.Entity) : new();
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "KNote Atlas: the attributes of the repository could not be read.");
            return new();
        }
    }

    // The job of the repository changed state (asked, started, ended): its result is read again. Its progress is not (the same state).
    private async void OnJobChanged(JobChanged message)
    {
        var job = message.Job;
        if (job?.Kind != JobKinds.ScheduledSummaries || Service == null || Info == null
            || job.RepositoryId != Service.RepositoryRef?.RepositoryId)
            return;
        if (_jobStates.TryGetValue(job.JobId, out var state) && state == job.State)
            return;
        _jobStates[job.JobId] = job.State;
        await ReadAsync();
    }

    #endregion
}
