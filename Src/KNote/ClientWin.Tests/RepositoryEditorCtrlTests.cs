using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Data.Sqlite;

namespace KNote.ClientWin.Tests;

/// <summary>
/// RepositoryEditorCtrl and the repository's name and id, which live in its database: the name is required
/// and can't be the one of another linked repository when creating or editing it, editing it renames the
/// repository in its database, and a database already linked (or a copy of one: same RepositoryId) can't be
/// linked again. Only the paths that end before Store.SaveConfig, which always writes the real
/// %LocalAppData%\KNote configuration (see ClientWin.Tests/CLAUDE.md).
/// </summary>
[TestClass]
public class RepositoryEditorCtrlTests
{
    private string _folder = null!;

    [TestInitialize]
    public void Initialize()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"knote-repository-editor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void Cleanup()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: the OS temp folder reclaims it eventually.
        }
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public async Task Create_WithoutName_IsRefusedBeforeCreatingTheDatabase(string? name)
    {
        var (ctrl, view, _) = CreateCtrl(EnumRepositoryEditorMode.Create);
        await ctrl.NewModel();
        FillModel(ctrl.Model, "new.db", name);

        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        StringAssert.Contains(view.LastShownInfo, "name is required");
        Assert.IsFalse(File.Exists(DatabaseFile("new.db")));
    }

    [TestMethod]
    public async Task Create_WithTheNameOfALinkedRepository_IsRefused()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.Create);
        Link(store, "Personal", "personal.db");
        await ctrl.NewModel();
        FillModel(ctrl.Model, "new.db", " PERSONAL ");

        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        StringAssert.Contains(view.LastShownInfo, "already a linked repository named 'Personal'");
        Assert.IsFalse(File.Exists(DatabaseFile("new.db")));
    }

    [TestMethod]
    public async Task Create_OnADatabaseThatIsAlreadyLinked_IsRefused()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.Create);
        Link(store, "Work", "work.db");
        await ctrl.NewModel();
        FillModel(ctrl.Model, "work.db", "Another name");

        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        StringAssert.Contains(view.LastShownInfo, "already linked as 'Work'");
        Assert.AreEqual(1, store.GetAllServiceRef().Count);
    }

    [TestMethod]
    public async Task AddLink_ADatabaseAlreadyLinked_IsRefused()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.AddLink);
        Link(store, "Work", "work.db");
        await ctrl.NewModel();
        FillModel(ctrl.Model, "work.db", name: null);

        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        StringAssert.Contains(view.LastShownInfo, "already linked as 'Work'");
        Assert.AreEqual(1, store.GetAllServiceRef().Count);
    }

    [TestMethod]
    public async Task AddLink_ACopyOfALinkedDatabase_IsRefused()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.AddLink);
        Link(store, "Work", "work.db");
        SqliteConnection.ClearAllPools();
        File.Copy(DatabaseFile("work.db"), DatabaseFile("copy.db"));
        await ctrl.NewModel();
        FillModel(ctrl.Model, "copy.db", name: null);

        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        StringAssert.Contains(view.LastShownInfo, "already linked as 'Work'");
        Assert.AreEqual(1, store.GetAllServiceRef().Count);
    }

    [TestMethod]
    public async Task Edit_WithTheNameOfAnotherLinkedRepository_IsRefused()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.Management);
        Link(store, "Work", "work.db");
        var (service, serviceRef) = LinkFake(store, "Home");
        var renamed = false;
        service.SystemValuesFake.SaveRepositoryNameAsyncImpl = name => { renamed = true; return Task.FromResult(new Result<RepositoryInfoDto>()); };
        await ctrl.LoadModelById(service, service.IdServiceRef, refreshView: false);
        ctrl.Model.Name = "work";

        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        StringAssert.Contains(view.LastShownInfo, "already a linked repository named 'Work'");
        Assert.IsFalse(renamed);
        Assert.AreEqual("Home", serviceRef.Name);
    }

    [TestMethod]
    [DataRow(EnumRepositoryEditorMode.Create)]
    [DataRow(EnumRepositoryEditorMode.AddLink)]
    public async Task WithoutTheRootUrlOfTheResources_ItIsTheOneOfTheirFolder(EnumRepositoryEditorMode mode)
    {
        var (ctrl, view, store) = CreateCtrl(mode);
        Link(store, "Home", "home.db");
        await ctrl.NewModel();
        FillModel(ctrl.Model, "home.db", "Other");
        ctrl.Model.ResourcesContainerRootUrl = " ";

        Assert.IsFalse(await ctrl.SaveModel(), "the database is already linked: it ends before saving the configuration");

        StringAssert.Contains(view.LastShownInfo, "already linked", "the URL is not asked for");
        Assert.AreEqual(ResourcesRootUrl.FromFolder(_folder), ctrl.Model.ResourcesContainerRootUrl);
        StringAssert.StartsWith(ctrl.Model.ResourcesContainerRootUrl, "file:///");
    }

    [TestMethod]
    public async Task Create_AsProposed_CreatesTheRepositoryAndItsFolders()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.Create);
        Link(store, "New repository", "home.db");
        await ctrl.NewModel();
        var databaseFile = Path.Combine(ctrl.Proposal.DataFolder, ctrl.Proposal.DatabaseFile);
        Assert.AreEqual("New repository 2", ctrl.Model.Name);
        Assert.AreEqual("New_repository_2.db", ctrl.Proposal.DatabaseFile);
        StringAssert.StartsWith(databaseFile, AppUserDataPath.Directory);
        Assert.IsFalse(Directory.Exists(ctrl.Proposal.ResourcesFolder), "nothing is created until it is accepted");

        ctrl.Model.Orm = "EntityFramework"; // As the form does.
        await ctrl.SaveModel();

        Assert.IsTrue(File.Exists(databaseFile), view.LastShownInfo);
        Assert.IsTrue(Directory.Exists(ctrl.Proposal.ResourcesFolder));
        Assert.AreEqual("KntCntResources", ctrl.Model.ResourcesContainer);
        Assert.AreEqual(ResourcesRootUrl.FromFolder(ctrl.Proposal.ResourcesFolder), ctrl.Model.ResourcesContainerRootUrl);

        ctrl.Propose(ctrl.Model.Name);
        Assert.AreEqual("New_repository_2_2.db", ctrl.Proposal.DatabaseFile, "the one just created is not proposed again");
    }

    [TestMethod]
    public async Task Create_InAFolderOfTheUserThatDoesNotExist_IsRefusedAndNotCreated()
    {
        var (ctrl, view, _) = CreateCtrl(EnumRepositoryEditorMode.Create);
        await ctrl.NewModel();
        FillModel(ctrl.Model, "new.db", "Other");
        var missing = Path.Combine(_folder, "missing");
        ctrl.Model.ResourcesContainerRootPath = missing;

        Assert.IsFalse(await ctrl.SaveModel());

        StringAssert.Contains(view.LastShownInfo, "directory does not exist");
        Assert.IsFalse(Directory.Exists(missing));
        Assert.IsFalse(Directory.Exists(ctrl.Proposal.ResourcesFolder));
        Assert.IsFalse(File.Exists(DatabaseFile("new.db")));
    }

    [TestMethod]
    public async Task AddLink_OnlyProposesTheContainer()
    {
        var (ctrl, _, _) = CreateCtrl(EnumRepositoryEditorMode.AddLink);

        await ctrl.NewModel();

        Assert.IsNull(ctrl.Proposal);
        Assert.AreEqual("KntCntResources", ctrl.Model.ResourcesContainer);
        Assert.IsNull(ctrl.Model.ConnectionString);
        Assert.IsNull(ctrl.Model.ResourcesContainerRootPath);
    }

    [TestMethod]
    public async Task Edit_WithoutName_IsRefused()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.Management);
        var (service, serviceRef) = LinkFake(store, "Home");
        await ctrl.LoadModelById(service, service.IdServiceRef, refreshView: false);
        ctrl.Model.Name = "";

        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        StringAssert.Contains(view.LastShownInfo, "name is required");
        Assert.AreEqual("Home", serviceRef.Name);
    }

    [TestMethod]
    public async Task Edit_NewName_IsSavedInTheRepository_AndNotAppliedWhenRefused()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.Management);
        var (service, serviceRef) = LinkFake(store, "Home");
        string? savedName = null;
        service.SystemValuesFake.SaveRepositoryNameAsyncImpl = name =>
        {
            savedName = name;
            var refused = new Result<RepositoryInfoDto>();
            refused.AddErrorMessage("Only an Admin can rename the repository.");
            return Task.FromResult(refused);
        };
        await ctrl.LoadModelById(service, service.IdServiceRef, refreshView: false);
        ctrl.Model.Name = "Home renamed";

        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        Assert.AreEqual("Home renamed", savedName);
        StringAssert.Contains(view.LastShownInfo, "Only an Admin can rename the repository.");
        Assert.AreEqual("Home", serviceRef.Name);
    }

    [TestMethod]
    public async Task Edit_NewCitationMark_IsSavedInTheRepository_AndTheViewersTakeIt()
    {
        var (ctrl, _, store) = CreateCtrl(EnumRepositoryEditorMode.Management);
        var (service, serviceRef) = LinkFake(store, "Home");
        service.SystemValuesFake.GetRepositoryInfoAsyncImpl = () => Task.FromResult(new Result<RepositoryInfoDto>(new RepositoryInfoDto { CitationMark = "#" }));
        string? savedMark = null;
        service.SystemValuesFake.SaveCitationMarkAsyncImpl = mark =>
        {
            savedMark = mark;
            return Task.FromResult(new Result<RepositoryInfoDto>(new RepositoryInfoDto { CitationMark = mark.Trim().ToUpperInvariant() }));
        };
        await ctrl.LoadModelById(service, service.IdServiceRef, refreshView: false);
        await ctrl.LoadCitationMarkAsync(service);
        Assert.AreEqual("#", ctrl.CitationMark);
        Assert.IsFalse(ctrl.CitationMarkChanged);

        ctrl.CitationMark = "kn#";
        var saved = await ctrl.SaveModel();

        Assert.IsTrue(saved);
        Assert.AreEqual("kn#", savedMark);
        Assert.AreEqual("KN#", ctrl.CitationMark);
        Assert.AreEqual("KN#", serviceRef.RepositoryRef.CitationMark);
        Assert.IsFalse(ctrl.CitationMarkChanged);
    }

    [TestMethod]
    public async Task Edit_CitationMarkRefused_IsNotApplied()
    {
        var (ctrl, view, store) = CreateCtrl(EnumRepositoryEditorMode.Management);
        var (service, serviceRef) = LinkFake(store, "Home");
        service.SystemValuesFake.GetRepositoryInfoAsyncImpl = () => Task.FromResult(new Result<RepositoryInfoDto>(new RepositoryInfoDto { CitationMark = "#" }));
        service.SystemValuesFake.SaveCitationMarkAsyncImpl = mark =>
        {
            var refused = new Result<RepositoryInfoDto>();
            refused.AddErrorMessage("The mark of the citations is \"#\" or 1 to 4 letters followed by \"#\", e.g. KN#.");
            return Task.FromResult(refused);
        };
        await ctrl.LoadModelById(service, service.IdServiceRef, refreshView: false);
        await ctrl.LoadCitationMarkAsync(service);

        ctrl.CitationMark = "KNOTE#";
        var saved = await ctrl.SaveModel();

        Assert.IsFalse(saved);
        StringAssert.Contains(view.LastShownInfo, "e.g. KN#");
        Assert.AreEqual("#", serviceRef.RepositoryRef.CitationMark);
    }

    [TestMethod]
    public async Task Edit_TheSameCitationMark_IsNotSavedAgain()
    {
        var (ctrl, _, store) = CreateCtrl(EnumRepositoryEditorMode.Management);
        var (service, _) = LinkFake(store, "Home");
        service.SystemValuesFake.GetRepositoryInfoAsyncImpl = () => Task.FromResult(new Result<RepositoryInfoDto>(new RepositoryInfoDto { CitationMark = "KN#" }));
        await ctrl.LoadModelById(service, service.IdServiceRef, refreshView: false);
        await ctrl.LoadCitationMarkAsync(service);

        ctrl.CitationMark = " kn# ";

        Assert.IsFalse(ctrl.CitationMarkChanged);
        Assert.IsTrue(await ctrl.SaveModel(), "SaveCitationMarkAsync is not configured: it is not called");
    }

    private (RepositoryEditorCtrl ctrl, FakeRepositoryEditorView view, Store store) CreateCtrl(EnumRepositoryEditorMode mode)
    {
        var factoryViews = new TestFactoryViews();
        var view = new FakeRepositoryEditorView();
        factoryViews.Registry.Register<RepositoryEditorCtrl, IViewEditor<RepositoryRef>>(c => view);

        var store = new Store(factoryViews) { AppUserName = "jdoe" };
        var ctrl = new RepositoryEditorCtrl(store) { EditorMode = mode };

        return (ctrl, view, store);
    }

    private string DatabaseFile(string file) => Path.Combine(_folder, file);

    // What the form would leave in the model: a valid repository on a Sqlite file of the test's own folder.
    private void FillModel(RepositoryRef model, string file, string? name)
    {
        model.Name = name;
        model.Provider = "Microsoft.Data.Sqlite";
        model.Orm = "EntityFramework";
        model.ConnectionString = $"Data Source={DatabaseFile(file)}";
        model.ResourcesContainer = "KntCntResources";
        model.ResourcesContainerRootPath = _folder;
        model.ResourcesContainerRootUrl = "file:///" + _folder.Replace('\\', '/');
    }

    // A real repository, linked in the store, on a Sqlite file of the test's folder (named after "name").
    private ServiceRef Link(Store store, string name, string file)
    {
        var repositoryRef = new RepositoryRef();
        FillModel(repositoryRef, file, name);
        var serviceRef = new ServiceRef(repositoryRef, "jdoe");
        store.AddServiceRef(serviceRef);
        return serviceRef;
    }

    // A linked repository whose service is a fake, to see what the editor asks it.
    private (FakeKntService service, ServiceRef serviceRef) LinkFake(Store store, string name)
    {
        var service = new FakeKntService();
        var serviceRef = TestServiceRefFactory.CreateWithFakeService(service);
        FillModel(serviceRef.RepositoryRef, "fake.db", name);
        serviceRef.RepositoryRef.RepositoryId = Guid.NewGuid();
        store.AddServiceRef(serviceRef);
        return (service, serviceRef);
    }
}
