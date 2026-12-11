using KNote.ClientWin.Core;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// «Review sources…» (KNote Atlas, stage 5, 5.2, K27), a modal window from the section «Extract knowledge»: the notes its estimate found,
/// each with a box (checked, it is read; at first as KNote would read them, or as they were chosen before), its number, topic, folder,
/// concept and why it was found (and, if it is not read, why not). KNote's own notes are only counted. «Accept» gives the choice to the
/// section (Chosen: null if every box is as KNote decides); it is only for this extraction: nothing is saved. A note opens in the note
/// editor. Included (no [KntAuthorize]): the commands of the extraction check the role (Staff).
/// </summary>
public class ReviewSourcesCtrl : CtrlViewBase<IViewReviewSources>
{
    #region Private fields

    private readonly Dictionary<Guid, bool> _checked = new();

    #endregion

    #region Constructor

    public ReviewSourcesCtrl(Store store, IKntService service, ExtractionPreparedDto prepared, IReadOnlyCollection<Guid> chosen) : base(store)
    {
        ControllerName = ExtractionSectionRules.ReviewTitle;
        Service = service;
        Prepared = prepared ?? new ExtractionPreparedDto();
        // A choice made before: its boxes.
        if (chosen != null)
            foreach (var source in Prepared.Sources)
                _checked[source.NoteId] = chosen.Contains(source.NoteId);
    }

    #endregion

    #region Properties

    public IKntService Service { get; }

    public ExtractionPreparedDto Prepared { get; }

    public List<ExtractionSourceDto> Sources => Prepared.Sources;

    // Whether «Accept» closed it, and the choice then.
    public bool Accepted { get; private set; }

    public List<Guid> Chosen => ExtractionSectionRules.Chosen(Sources, IsChecked);

    public string CountText => ExtractionSectionRules.ReviewCountText(Sources.Count(IsChecked), Sources.Count, Prepared.KNoteNotes);

    #endregion

    #region Controller implementation

    protected override IViewReviewSources CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<ReviewSourcesCtrl, IViewReviewSources>(this);
    }

    #endregion

    #region Public methods

    public bool IsChecked(ExtractionSourceDto source) => _checked.TryGetValue(source.NoteId, out var value) ? value : source.Included;

    public void SetChecked(Guid noteId, bool value) => _checked[noteId] = value;

    public string ReasonText(ExtractionSourceDto source) => ExtractionSectionRules.ReviewReason(source, Prepared.CitationMark);

    public void Accept() => Accepted = true;

    public async Task<bool> OpenNoteAsync(Guid noteId)
    {
        var noteEditorCtrl = new NoteEditorCtrl(Store);
        if (!await noteEditorCtrl.LoadModelById(Service, noteId, false))
        {
            noteEditorCtrl.Dispose();
            return false;
        }
        noteEditorCtrl.Run();
        return true;
    }

    #endregion
}
