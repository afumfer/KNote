using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Service.Core;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The catalog repository (RepositoriesConfig.Assistant) chosen in Options: what is offered, and that accepting applies it at once, with
/// its own copy of the configuration, only if the repository can be opened.
/// </summary>
[TestClass]
public class CatalogRepositoryOptionTests
{
    [TestMethod]
    public void NotConfigured_OffersNoneAndTheLinkedRepositories()
    {
        var home = Repository("Home");

        var options = CatalogRepositoryOption.All(new AppUserSettings(), [home]);

        CollectionAssert.AreEqual(new[] { CatalogRepositoryOption.NoneText, "Home" }, options.Select(o => o.ToString()).ToArray());
        Assert.IsNull(options[0].Repository);
        Assert.AreSame(home, options[1].Repository);
        Assert.IsNull(CatalogRepositoryOption.Of(new AppUserSettings()).Repository);
    }

    [TestMethod]
    public void ConfiguredAndLinked_IsOfferedOnce_WithTheOneOfTheSettings()
    {
        var linked = Repository("Templates");
        var settings = new AppUserSettings();
        settings.Repositories.Assistant = Repository("Templates", linked.RepositoryId, "Data Source=the same, written otherwise");

        var options = CatalogRepositoryOption.All(settings, [Repository("Home"), linked]);

        Assert.HasCount(3, options);
        Assert.AreEqual("Templates", options[2].Text);
        Assert.AreSame(settings.Repositories.Assistant, options[2].Repository);
    }

    [TestMethod]
    public void ConfiguredAndNotLinked_IsOfferedToo()
    {
        var settings = new AppUserSettings();
        settings.Repositories.Assistant = Repository("Templates");
        Assert.AreEqual("Templates (not linked)", CatalogRepositoryOption.All(settings, [Repository("Home")]).Last().Text);

        // Not opened when the app started: without id nor name.
        settings.Repositories.Assistant = new RepositoryRef { Provider = "Microsoft.Data.Sqlite", ConnectionString = @"Data Source=C:\x\templates.db" };
        Assert.AreEqual("templates (not available)", CatalogRepositoryOption.All(settings, [Repository("Home")]).Last().Text);
    }

    [TestMethod]
    public void TheModel_IsOnlyDirtyWhenAnotherOneIsChosen()
    {
        var settings = new AppUserSettings();
        settings.Repositories.Assistant = Repository("Templates");
        var model = OptionsModel.From(settings, new AppUserState());
        Assert.IsTrue(settings.Repositories.Assistant.IsDirty(), "just built: its own state is not the one of the options");

        model.CatalogRepository = CatalogRepositoryOption.All(settings, []).Last();
        Assert.IsFalse(model.IsDirty());

        model.CatalogRepository = new CatalogRepositoryOption(null);
        Assert.IsTrue(model.IsDirty());
    }

    [TestMethod]
    public async Task Accepting_AppliesTheChosenRepositoryAtOnce_WithItsOwnCopy()
    {
        var (ctrl, view, store) = CreateCtrl();
        var linked = TestServiceRefFactory.CreateInMemorySqlite("Templates");
        store.AddServiceRef(linked);
        ctrl.LoadModel(null, OptionsModel.From(store.Settings, store.State));
        view.RefreshModelImpl = () => ctrl.Model.CatalogRepository = ctrl.CatalogRepositories[1];

        Assert.IsTrue(await ctrl.SaveModel(), view.LastShownInfo);

        var catalog = store.GetAssistantServiceRef();
        Assert.AreEqual(linked.RepositoryId, catalog.RepositoryId);
        Assert.AreNotSame(linked.RepositoryRef, store.Settings.Repositories.Assistant);
        Assert.AreSame(catalog.RepositoryRef, store.Settings.Repositories.Assistant);
        Assert.AreEqual(linked.RepositoryRef.ConnectionString, store.Settings.Repositories.Assistant.ConnectionString);
        Assert.IsFalse(catalog.EnforceAuthorization, "it is read by users that are not registered there");
    }

    [TestMethod]
    public async Task Accepting_None_LeavesItNotConfigured()
    {
        var (ctrl, view, store) = CreateCtrl();
        var current = TestServiceRefFactory.CreateInMemorySqlite("Templates");
        store.Settings.Repositories.Assistant = current.RepositoryRef;
        store.SetAssistantServiceRef(current);
        ctrl.LoadModel(null, OptionsModel.From(store.Settings, store.State));
        view.RefreshModelImpl = () => ctrl.Model.CatalogRepository = ctrl.CatalogRepositories[0];

        Assert.IsTrue(await ctrl.SaveModel());

        Assert.IsNull(store.GetAssistantServiceRef());
        Assert.IsNotNull(store.Settings.Repositories.Assistant);
        Assert.IsNull(store.Settings.Repositories.Assistant.ConnectionString);
    }

    [TestMethod]
    public async Task ARepositoryThatCantBeOpened_IsSaid_AndNothingIsApplied()
    {
        var (ctrl, view, store) = CreateCtrl();
        var current = TestServiceRefFactory.CreateInMemorySqlite("Templates");
        store.Settings.Repositories.Assistant = current.RepositoryRef;
        store.SetAssistantServiceRef(current);
        ctrl.LoadModel(null, OptionsModel.From(store.Settings, store.State));
        var missing = Repository("Missing", connectionString: $@"Data Source={Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.db")}");
        view.RefreshModelImpl = () => { ctrl.Model.CatalogRepository = new(missing, "Missing"); ctrl.Model.AlarmSeconds = 77; };

        Assert.IsFalse(await ctrl.SaveModel());

        StringAssert.Contains(view.LastShownInfo, "'Missing' could not be opened");
        Assert.AreSame(current, store.GetAssistantServiceRef());
        Assert.AreSame(current.RepositoryRef, store.Settings.Repositories.Assistant);
        Assert.AreNotEqual(77, store.Settings.General.AlarmSeconds);
    }

    [TestMethod]
    public async Task AnotherOption_DoesNotOpenTheCatalogAgain()
    {
        var (ctrl, view, store) = CreateCtrl();
        // Configured and not available now: the rest of the options can be changed, and it is kept.
        var missing = new RepositoryRef { Provider = "Microsoft.Data.Sqlite", ConnectionString = @"Data Source=Z:\missing\templates.db" };
        store.Settings.Repositories.Assistant = missing;
        ctrl.LoadModel(null, OptionsModel.From(store.Settings, store.State));
        view.RefreshModelImpl = () => { ctrl.Model.CatalogRepository = ctrl.CatalogRepositories.Last(); ctrl.Model.AlarmSeconds = 77; };

        Assert.IsTrue(await ctrl.SaveModel(), view.LastShownInfo);

        Assert.AreEqual(77, store.Settings.General.AlarmSeconds);
        Assert.AreSame(missing, store.Settings.Repositories.Assistant);
    }

    private static (OptionsEditorCtrl ctrl, FakeEditorView<OptionsModel> view, Store store) CreateCtrl()
    {
        var factoryViews = new TestFactoryViews();
        var view = new FakeEditorView<OptionsModel>();
        factoryViews.Registry.Register<OptionsEditorCtrl, IViewEditor<OptionsModel>>(c => view);
        var store = new Store(factoryViews) { AppUserName = "jdoe" };
        store.Settings.General.AlarmSeconds = 60;
        store.Settings.General.AutoSaveSeconds = 60;
        return (new OptionsEditorCtrl(store), view, store);
    }

    private static RepositoryRef Repository(string name, Guid? id = null, string? connectionString = null) => new()
    {
        Name = name,
        RepositoryId = id ?? Guid.NewGuid(),
        Provider = "Microsoft.Data.Sqlite",
        Orm = "Dapper",
        ConnectionString = connectionString ?? $@"Data Source=C:\x\{name}.db"
    };
}
