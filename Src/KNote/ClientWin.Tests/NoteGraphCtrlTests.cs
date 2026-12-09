using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;
using KntWebView;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The graph of a note in ClientWin (KNote Atlas, stage 3b, B15): NoteGraphCtrl reads it with the levels and the switch chosen, gives its
/// text for Mermaid and opens the note clicked by its key; the note editor has no graph for a note not saved yet; the page of the web view
/// runs only the diagrams' scripts. The drawing itself is the web view's (not covered here).
/// </summary>
[TestClass]
public class NoteGraphCtrlTests
{
    private static readonly Guid Note = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static RelationGraphDto Graph(RelationGraphRequest request) => new()
    {
        NoteId = request.NoteId, Levels = request.Levels, Suggested = request.Suggested,
        Nodes =
        {
            new() { Key = "n0", NoteId = Note, NoteNumber = 12, Topic = "Spectrum repair" },
            new() { Key = "n1", NoteId = Other, NoteNumber = 7, Topic = "Keyboard", Level = 1 }
        },
        Edges = { new() { FromKey = "n0", ToKey = "n1", Kind = EnumRelationGraphEdgeKind.Person, Label = "Blocks" } }
    };

    private static (NoteGraphCtrl Ctrl, List<RelationGraphRequest> Asked, List<Guid> Opened) CreateCtrl(string? error = null)
    {
        var factoryViews = new TestFactoryViews();
        factoryViews.Registry.Register<NoteGraphCtrl, IViewNoteGraph>(c => new FakeNoteGraphView());
        var service = new FakeKntService();
        var store = new Store(factoryViews);
        store.GrantAdmin(service);
        var asked = new List<RelationGraphRequest>();
        service.RelationsFake.GetGraphAsyncImpl = request =>
        {
            asked.Add(request);
            if (error == null)
                return Task.FromResult(new Result<RelationGraphDto>(Graph(request)));
            var failed = new Result<RelationGraphDto>();
            failed.AddErrorMessage(error);
            return Task.FromResult(failed);
        };
        var opened = new List<Guid>();
        var ctrl = new NoteGraphCtrl(store, service, Note, "#12 · Spectrum repair", id =>
        {
            opened.Add(id);
            return Task.FromResult(true);
        });
        return (ctrl, asked, opened);
    }

    [TestMethod]
    public async Task Load_OneLevelWithTheSuggestions_AndItsTextForMermaid()
    {
        var (ctrl, asked, _) = CreateCtrl();

        Assert.IsTrue(await ctrl.LoadAsync());

        var request = asked.Single();
        Assert.AreEqual((Note, 1, true), (request.NoteId, request.Levels, request.Suggested));
        StringAssert.Contains(ctrl.MermaidText, "n0 -->|\"Blocks\"| n1");
        Assert.AreEqual("Graph of #12 · Spectrum repair", ctrl.Title);
        Assert.AreEqual("One more level", ctrl.LevelText);
    }

    [TestMethod]
    public async Task OneMoreLevel_AndTheSwitch_ReadItAgain()
    {
        var (ctrl, asked, _) = CreateCtrl();
        await ctrl.LoadAsync();

        await ctrl.ToggleLevelAsync();
        Assert.AreEqual((2, true), (asked[^1].Levels, asked[^1].Suggested));
        Assert.AreEqual("One level", ctrl.LevelText);

        await ctrl.SetSuggestedAsync(false);
        Assert.AreEqual((2, false), (asked[^1].Levels, asked[^1].Suggested));

        await ctrl.ToggleLevelAsync();
        Assert.AreEqual((1, false), (asked[^1].Levels, asked[^1].Suggested));
    }

    [TestMethod]
    public async Task ANoteClicked_OpensByItsKey_OnlyANoteOfTheGraph()
    {
        var (ctrl, _, opened) = CreateCtrl();
        await ctrl.LoadAsync();

        Assert.IsTrue(await ctrl.OpenNoteAsync("n1"));
        Assert.IsFalse(await ctrl.OpenNoteAsync("n9"));

        CollectionAssert.AreEqual(new[] { Other }, opened);
    }

    [TestMethod]
    public async Task Refused_GivesTheReason_AndNoText()
    {
        var (ctrl, _, _) = CreateCtrl(error: "The note does not exist, or it is a note of KNote's system.");

        Assert.IsFalse(await ctrl.LoadAsync());

        Assert.AreEqual("The note does not exist, or it is a note of KNote's system.", ctrl.Error);
        Assert.IsNull(ctrl.MermaidText);
    }

    [TestMethod]
    public async Task TheNoteEditor_HasNoGraph_ForANoteNotSavedYet()
    {
        var factoryViews = new TestFactoryViews();
        var view = new FakeNoteEditorView();
        factoryViews.Registry.Register<NoteEditorCtrl, IViewNoteEditorEmbeddable<NoteExtendedDto>>(c => view);
        var service = new FakeKntService { RepositoryRef = new RepositoryRef { Name = "Shared" } };
        var store = new Store(factoryViews);
        store.GrantAdmin(service);
        service.NotesFake.NewExtendedAsyncImpl = _ => Task.FromResult(new Result<NoteExtendedDto>(new NoteExtendedDto()));
        service.FoldersFake.GetByNumberAsyncImpl = _ => Task.FromResult(new Result<FolderDto>(new FolderDto { FolderId = Guid.NewGuid(), Name = "Home" }));
        var ctrl = new NoteEditorCtrl(store);
        Assert.IsTrue(await ctrl.NewModel(service));
        ctrl.Run();

        Assert.IsFalse(await ctrl.ShowGraphAsync());
        // GetGraphAsyncImpl not configured: asking for it would have thrown.
    }

    [TestMethod]
    public void ThePage_RunsOnlyTheDiagramsScripts_WithTheTextEncoded()
    {
        var page = KntDiagrams.GraphPage("flowchart LR\n    n0[\"#35;1 · A #lt;b#gt;\"]\n</pre><script>alert(1)</script>", "<style>body{}</style>");

        Assert.IsTrue(page.StartsWith("<meta http-equiv=\"Content-Security-Policy\" content=\"script-src https://knote.diagrams/;", StringComparison.Ordinal));
        StringAssert.Contains(page, "<pre class=\"mermaid\">flowchart LR\n    n0[&quot;#35;1 &#183; A #lt;b#gt;&quot;]\n&lt;/pre&gt;&lt;script&gt;alert(1)&lt;/script&gt;</pre>");
        var library = page.IndexOf("<script src=\"https://knote.diagrams/mermaid.min.js\"></script>", StringComparison.Ordinal);
        var helper = page.IndexOf("<script src=\"https://knote.diagrams/kntMermaid.js\"></script>", StringComparison.Ordinal);
        var graph = page.IndexOf("<script src=\"https://knote.diagrams/kntRelationGraph.js\" data-knt-graph></script>", StringComparison.Ordinal);
        Assert.IsTrue(page.IndexOf("<style>", StringComparison.Ordinal) > 0 && library > 0 && helper > library && graph > helper);
        Assert.IsTrue(page.EndsWith("</script>", StringComparison.Ordinal));
    }
}
