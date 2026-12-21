using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// The graph of a note (KNote Atlas, stage 3b, B15, CU-23), in a window of its own, not modal: the note in the centre and its relations
/// as saved, drawn with Mermaid (RelationGraphRules.ToMermaid, the web app's copy, in a web view). «Suggested» (on when it opens) and «One
/// more level» read it again; a note of the drawing clicked opens in its editor (openNote: NoteEditorCtrl.OpenNoteAsync). Included in the
/// note editor (no [KntAuthorize]): the command checks the role (Guest).
/// </summary>
public class NoteGraphCtrl : CtrlViewBase<IViewNoteGraph>
{
    #region Constructor

    public NoteGraphCtrl(Store store, IKntService service, Guid noteId, string noteTitle, Func<Guid, Task<bool>> openNote) : base(store)
    {
        ControllerName = WinTexts.NoteGraph_NoteGraph;
        Service = service;
        NoteId = noteId;
        NoteTitle = noteTitle;
        _openNote = openNote;
    }

    private readonly Func<Guid, Task<bool>> _openNote;

    #endregion

    #region Properties

    public IKntService Service { get; }
    public Guid NoteId { get; }
    public string NoteTitle { get; }

    public int Levels { get; private set; } = 1;
    public bool Suggested { get; private set; } = true;

    public RelationGraphDto Graph { get; private set; }
    public string Error { get; private set; }

    public string Title => string.IsNullOrEmpty(NoteTitle) ? WinTexts.NoteGraph_GraphOfTheNote : string.Format(WinTexts.NoteGraph_GraphOf, NoteTitle);

    /// <summary>The text of the graph for Mermaid, or null if it couldn't be read.</summary>
    public string MermaidText => Graph == null ? null : RelationGraphRules.ToMermaid(Graph);

    /// <summary>The text of «One more level» / «One level».</summary>
    public string LevelText => Levels == 1 ? WinTexts.NoteGraph_OneMoreLevel : WinTexts.NoteGraph_OneLevel;

    #endregion

    #region Controller implementation

    protected override IViewNoteGraph CreateView() =>
        Store.FactoryViews.Registry.Resolve<NoteGraphCtrl, IViewNoteGraph>(this);

    #endregion

    #region Public methods

    /// <summary>Reads the graph with the levels and the switch as they are; false (with its error in Error) if it can't be read.</summary>
    public async Task<bool> LoadAsync()
    {
        Error = null;
        Result<RelationGraphDto> result;
        try
        {
            result = await Service.Relations.GetGraphAsync(new RelationGraphRequest { NoteId = NoteId, Levels = Levels, Suggested = Suggested });
        }
        catch (Exception ex)
        {
            result = new Result<RelationGraphDto>();
            result.AddErrorMessage(ex.Message);
        }
        if (!result.IsValid)
        {
            Error = result.ErrorMessage;
            return false;
        }
        Graph = result.Entity;
        return true;
    }

    /// <summary>«One more level» (2) or «One level» (1), read again.</summary>
    public Task<bool> ToggleLevelAsync()
    {
        Levels = Levels == 1 ? RelationGraphRules.MaxLevels : 1;
        return LoadAsync();
    }

    /// <summary>«Suggested» on or off, read again.</summary>
    public Task<bool> SetSuggestedAsync(bool suggested)
    {
        Suggested = suggested;
        return LoadAsync();
    }

    /// <summary>A note of the drawing clicked (its key: n0, n1...): opened in its editor. False if it isn't a note of the graph.</summary>
    public async Task<bool> OpenNoteAsync(string key)
    {
        var node = Graph?.Nodes.FirstOrDefault(n => n.Key == key);
        return node != null && _openNote != null && await _openNote(node.NoteId);
    }

    #endregion
}
