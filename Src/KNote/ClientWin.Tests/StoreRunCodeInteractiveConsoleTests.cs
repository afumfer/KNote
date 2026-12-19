using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.ClientWin.Tests;

/// <summary>
/// Store.RunCode's cs/py/js dispatch (Phase 3 of the interactive-console work: scripts triggered
/// from a note/alarm/KNoteManagement, with runInNewTask=false - F5 in NoteEditor/KNoteManagement -
/// now open the same interactive KntScriptConsole already used by its own "Run" menu, instead of
/// shelling out to a bare, non-capturing process). This only tests that RunCode opens a
/// KntScriptConsoleCtrl correctly configured via ConfigureAutoRun - the console itself
/// (InteractiveScriptSession, the input box, the readline stdin-release shim) is already covered by
/// InteractiveScriptSessionTests and verified live against the running app; re-running a real
/// interpreter from here would just duplicate that coverage.
///
/// runInNewTask=true (Ctrl+F5) - the standalone OS console - is NOT covered here: it fires a real
/// process via an unobserved Task.Run(() => RunCSCode(...)) with no seam to intercept, so a test
/// would either need real process-launcher injection (real scope creep for what's a one-line
/// if/else) or actually spawn dotnet/python/node from a unit test. RunCSCode/RunPyCode/RunJsCode
/// themselves already have coverage (StoreRunPyCodeTests/StoreRunJsCodeTests); only the dispatch
/// branch that picks between them and the console is what's new here and worth a test.
/// </summary>
[TestClass]
public class StoreRunCodeInteractiveConsoleTests
{
    private static Store CreateStore() => TestStoreFactory.CreateEmpty().GrantAdmin();

    // GetIncludeCode (every engine runs through it) asks the repository of the note - a fake with no
    // "IncludeCode" TraceNoteType is enough to reach the dispatch under test without touching a real
    // database (it short-circuits before ever calling GetTraceNotesFromAsync).
    private static FakeKntService CreateServiceWithoutIncludes()
    {
        var fakeService = new FakeKntService();
        fakeService.TraceNoteTypesFake.GetAllAsyncImpl = () => Task.FromResult(new Result<List<TraceNoteTypeDto>>(new List<TraceNoteTypeDto>()));
        return fakeService;
    }

    private static NoteDto CreateNote(string script, string forScript)
    {
        var note = new NoteDto { Script = script };
        note.SetContentTypeExt(new ContentTypeExt { ForDescription = "markdown", ForScript = forScript });
        return note;
    }

    [DataTestMethod]
    [DataRow("py")]
    [DataRow("js")]
    [DataRow("cs")]
    public async Task RunCode_ScriptEngine_OpensConsoleConfiguredForAutoRun(string forScript)
    {
        var store = CreateStore();
        KntScriptConsoleCtrl capturedCtrl = null;
        var fakeView = new FakeKntScriptConsoleView();
        store.FactoryViews.Registry.Register<KntScriptConsoleCtrl, IViewBase>(c => { capturedCtrl = c; return fakeView; });

        var note = CreateNote("print('hi')", forScript);

        // F5 in NoteEditor/KNoteManagement (buttonExecuteKntScript/menuExecuteCode) -> the embedded
        // console. Ctrl+F5 (.../InNewTask) -> the standalone OS console instead, see class summary.
        await store.RunCode(note, CreateServiceWithoutIncludes(), runInNewTask: false);

        Assert.IsNotNull(capturedCtrl, "Store.RunCode did not open a KntScriptConsoleCtrl.");
        Assert.IsTrue(capturedCtrl.AutoRunMode);
        Assert.AreEqual(forScript, capturedCtrl.AutoRunForScript);
        Assert.AreEqual("print('hi')", capturedCtrl.AutoRunCode);
        Assert.AreEqual(1, fakeView.ShowViewCallCount);
    }

    // The code a note includes (its relations @IncludeCode) is in its own repository: without a catalog repository
    // it was ignored, and with one only the notes of the catalog included anything.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RunCode_IncludesTheCodeOfTheRepositoryOfTheNote_WhateverTheCatalogIs(bool withCatalog)
    {
        var store = CreateStore();
        if (withCatalog) // Not configured for any call: asking it would throw.
            store.SetAssistantServiceRef(TestServiceRefFactory.CreateWithFakeService(new FakeKntService()));
        KntScriptConsoleCtrl capturedCtrl = null;
        store.FactoryViews.Registry.Register<KntScriptConsoleCtrl, IViewBase>(c => { capturedCtrl = c; return new FakeKntScriptConsoleView(); });

        var note = CreateNote("main()", "py");
        note.NoteId = Guid.NewGuid();
        var included = new[] { CreateNote("def second(): pass", "py"), CreateNote("def first(): pass", "py"), CreateNote("var other = 1;", "js"), CreateNote("not included", "py") }
            .ToDictionary(n => n.NoteId = Guid.NewGuid());
        var ids = included.Keys.ToArray();
        var includeType = Guid.NewGuid();
        var service = new FakeKntService();
        service.TraceNoteTypesFake.GetAllAsyncImpl = () => Task.FromResult(new Result<List<TraceNoteTypeDto>>(
            [new() { TraceNoteTypeId = includeType, Name = KntConst.IncludeCode }]));
        service.NotesFake.GetTraceNotesFromAsyncImpl = id => Task.FromResult(new Result<List<TraceNoteDto>>(id != note.NoteId ? [] :
        [
            new() { FromId = ids[0], TraceNoteTypeId = includeType, Order = 2 },
            new() { FromId = ids[1], TraceNoteTypeId = includeType, Order = 1 },
            new() { FromId = ids[2], TraceNoteTypeId = includeType, Order = 3 },
            new() { FromId = ids[3], TraceNoteTypeId = Guid.NewGuid(), Order = 4 }
        ]));
        service.NotesFake.GetByIdAsyncImpl = id => Task.FromResult(new Result<NoteDto>(included[id]));

        await store.RunCode(note, service, runInNewTask: false);

        CollectionAssert.AreEqual(new[] { "main()", "def first(): pass", "def second(): pass" },
            capturedCtrl.AutoRunCode.Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
    }

    [TestMethod]
    public async Task GetIncludeCode_OfARealRepository_WithoutACatalog()
    {
        var store = CreateStore();
        var repositoryRef = new RepositoryRef
        {
            Name = "Scripts", Orm = "Dapper", Provider = "Microsoft.Data.Sqlite", ConnectionString = TestServiceRefFactory.NewInMemoryDatabase()
        };
        var service = new KNote.Service.Core.ServiceRef(repositoryRef, "jdoe", enforceAuthorization: false).Service;
        var home = (await service.Folders.GetHomeAsync()).Entity;
        async Task<NoteDto> SaveAsync(string topic, string script)
        {
            var note = CreateNote(script, "knt");
            note.Topic = topic;
            note.FolderId = home.FolderId;
            var saved = await service.Notes.SaveAsync(note);
            Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
            return saved.Entity;
        }
        var main = await SaveAsync("Main", "printline \"main\";");
        var library = await SaveAsync("Library", "printline \"library\";");
        var type = await service.TraceNoteTypes.SaveAsync(new TraceNoteTypeDto { Name = KntConst.IncludeCode });
        Assert.IsTrue(type.IsValid, type.ErrorMessage);
        var trace = await service.Notes.SaveTraceNoteAsync(new TraceNoteDto { FromId = library.NoteId, ToId = main.NoteId, TraceNoteTypeId = type.Entity.TraceNoteTypeId, Order = 1 });
        Assert.IsTrue(trace.IsValid, trace.ErrorMessage);

        Assert.AreEqual("printline \"library\";", (await store.GetIncludeCode(service, main.NoteId, "knt")).Trim());
        Assert.AreEqual("", await store.GetIncludeCode(service, library.NoteId, "knt"));
        Assert.AreEqual("", await store.GetIncludeCode(service, main.NoteId, "py"));
    }

    // Deliberately no "knt doesn't open the interactive console" test here: exercising Store.RunCode
    // for "knt" runs the real KntSEngine, which shows a real InOutDeviceForm window
    // (KntSEngine.Run() -> IInOutDevice.Show()) - not something to trigger from an automated test.
    // "knt" is untouched by this Phase 3 change anyway (still goes through the default branch,
    // unrelated to ShowInteractiveScriptConsole).

    // RunCodeInStdOutConsole's "unsupported engine" guard (SupportsStdOutConsole) short-circuits
    // before touching any process or view, so it's safe to test directly - unlike the "supported"
    // path (cs/py/js), which would launch a real dotnet/python/node process via an unobserved
    // Task.Run, same reason that path isn't covered above either.
    [DataTestMethod]
    [DataRow("knt")]
    [DataRow("ln")]
    public async Task RunCodeInStdOutConsole_UnsupportedEngine_ReturnsFalseWithoutRunningAnything(string forScript)
    {
        var store = CreateStore();
        var note = CreateNote("irrelevant", forScript);

        var executed = await store.RunCodeInStdOutConsole(note, CreateServiceWithoutIncludes());

        Assert.IsFalse(executed);
    }
}
