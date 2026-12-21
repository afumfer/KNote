using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// A scheduled summary, new or edited (KNote Atlas, stage 3b, B20), a modal window from the section «Scheduled summaries»
/// (RepositoryScheduledSummariesCtrl): the fields of the web's dialog, on a copy of the schedule. «Accept» checks it with
/// ScheduledSummaryRules (and with the other schedules of the list: the name is unique) and keeps it in Result; it saves nothing (the
/// section saves the list). Included (no [KntAuthorize]): the section decides, and the Service checks the role (ProjectManager).
/// </summary>
public class ScheduledSummaryEditorCtrl : CtrlViewBase<IViewScheduledSummaryEditor>
{
    #region Constructor

    public ScheduledSummaryEditorCtrl(Store store, IKntService service, ScheduledSummaryDto schedule, IEnumerable<ScheduledSummaryDto> others,
        bool meaningAvailable, List<PeriodConceptRules.Choice> conceptChoices) : base(store)
    {
        Service = service;
        IsNew = schedule == null;
        Schedule = ScheduledSummaryRules.Copy(schedule ?? new ScheduledSummaryDto());
        Others = (others ?? Enumerable.Empty<ScheduledSummaryDto>()).ToList();
        MeaningAvailable = meaningAvailable;
        ConceptChoices = conceptChoices ?? new();
        AddressesText = ScheduledSummaryRules.AddressesText(Schedule.EmailAddresses);
        ControllerName = IsNew ? WinTexts.ScheduledSummaryEditor_NewScheduledSummary : WinTexts.ScheduledSummaryEditor_EditScheduledSummary;
    }

    #endregion

    #region Properties

    public IKntService Service { get; }

    public bool IsNew { get; }

    // The copy being edited; the view writes its fields here.
    public ScheduledSummaryDto Schedule { get; }

    public List<ScheduledSummaryDto> Others { get; }

    public bool MeaningAvailable { get; }

    // A schedule that already had «Talks about…» keeps showing it, even if the repository cannot search by meaning here now.
    public bool ShowMeaning => MeaningAvailable || !string.IsNullOrWhiteSpace(Schedule.MeaningText);

    public List<PeriodConceptRules.Choice> ConceptChoices { get; }

    // The box of the addresses, as written.
    public string AddressesText { get; set; }

    public string FolderText => Schedule.FolderPath ?? ScheduledSummaryRules.AllFolders;

    public string SubjectPlaceholder => ScheduledSummaryRules.SubjectPlaceholder(Schedule, DateTime.Now);

    // Every quarter of an hour, and the time it has if it is another one.
    public List<int> Times => Enumerable.Range(0, 24 * 4).Select(i => i * 15).Append(Schedule.TimeOfDayMinutes).Distinct().Order().ToList();

    public static IReadOnlyList<DayOfWeek> Days { get; } =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    // What is not valid, after the last «Accept».
    public List<string> Errors { get; private set; } = new();

    // The schedule accepted (normalized and valid); null until then.
    public ScheduledSummaryDto Result { get; private set; }

    // Chooses a folder of the repository (the folder selector; replaced by the tests).
    internal Func<FolderInfoDto> ChooseFolder { get; set; }

    #endregion

    #region Controller implementation

    protected override IViewScheduledSummaryEditor CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<ScheduledSummaryEditorCtrl, IViewScheduledSummaryEditor>(this);
    }

    #endregion

    #region Public methods

    // «Change»: a folder chosen with the folder selector, with its path.
    public async Task<bool> ChooseFolderAsync()
    {
        var folder = (ChooseFolder ?? ChooseWithSelector)();
        if (folder == null)
            return false;
        var path = await OffUiThread.RunAsync(() => Service.Folders.GetPathAsync(folder.FolderId));
        Schedule.FolderId = folder.FolderId;
        Schedule.FolderPath = path.IsValid && !string.IsNullOrEmpty(path.Entity) ? path.Entity : folder.Name;
        View.RefreshView();
        return true;
    }

    // All folders again.
    public void ClearFolder()
    {
        Schedule.FolderId = null;
        Schedule.FolderPath = null;
        View.RefreshView();
    }

    public bool IsConceptChosen(Guid kattributeId) => Schedule.ConceptAttributeIds.Contains(kattributeId);

    public void SetConceptChosen(Guid kattributeId, bool chosen)
    {
        Schedule.ConceptAttributeIds.Remove(kattributeId);
        if (chosen)
            Schedule.ConceptAttributeIds.Add(kattributeId);
    }

    // «Accept»: true and Result if the schedule is valid; else Errors says why (the window stays).
    public bool Accept()
    {
        var edited = ScheduledSummaryRules.Copy(Schedule);
        // Only the attributes that can be chosen, as the web's dialog (without them read, the ones it has are kept).
        if (ConceptChoices.Count > 0)
            edited.ConceptAttributeIds = PeriodConceptRules.Chosen(edited.ConceptAttributeIds, ConceptChoices);
        edited.EmailAddresses = ScheduledSummaryRules.ParseAddresses(AddressesText);
        if (!ShowMeaning)
            edited.MeaningText = null;
        edited = ScheduledSummaryRules.Normalized(edited);
        Errors = ScheduledSummaryRules.Errors(edited, Others);
        Result = Errors.Count == 0 ? edited : null;
        return Result != null;
    }

    #endregion

    #region Private methods

    private FolderInfoDto ChooseWithSelector()
    {
        var folderSelector = new FoldersSelectorCtrl(Store);
        folderSelector.ServicesRef = new List<ServiceRef> { Store.GetServiceRef(Service.IdServiceRef) };
        var res = folderSelector.RunModal();
        return res.Entity == EControllerResult.Executed ? folderSelector.SelectedEntity?.FolderInfo : null;
    }

    #endregion
}
