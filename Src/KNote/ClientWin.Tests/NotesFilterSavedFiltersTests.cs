using System.Reflection;
using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.ClientWin.Views;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The saved filters of the filter panel: what NotesFilterParamCtrl keeps of them, and the panel (NotesFilterParamForm): choosing one fills
/// it and applies it, its changes are marked, and the buttons do what they say.
/// </summary>
[TestClass]
public class NotesFilterSavedFiltersTests
{
    private sealed class View : FakeBaseView, IViewEmbeddable
    {
        public Control PanelView() => new Panel();
        public void ConfigureEmbededMode() { }
        public void ConfigureWindowMode() { }
    }

    private static SavedNotesFilterDto Saved(string name, NotesFilterDto filter) => new() { NoteId = Guid.NewGuid(), Name = name, Filter = filter };

    #region The controller

    private static (NotesFilterParamCtrl Ctrl, FakeKntService Service, View View, List<string> Denied) CreateCtrl()
    {
        var views = new TestFactoryViews();
        var view = new View();
        views.Registry.Register<NotesFilterParamCtrl, IViewEmbeddable>(_ => view);
        var denied = new List<string>();
        var store = new Store(views) { AppUserName = "jdoe", AccessDeniedNotifier = denied.Add };
        var service = new FakeKntService();
        service.SavedFiltersFake.Filters.Add(Saved("B", new NotesFilterDto { Topic = "b" }));
        service.SavedFiltersFake.Filters.Add(Saved("A", new NotesFilterDto { Topic = "a" }));
        return (new NotesFilterParamCtrl(store), service, view, denied);
    }

    [TestMethod]
    public async Task Load_TheOneChosenStays_ButNotInAnotherRepository()
    {
        var (ctrl, service, _, _) = CreateCtrl();
        await ctrl.LoadSavedFiltersAsync(service);
        ctrl.ChooseSavedFilter(ctrl.SavedFilters[1]);

        await ctrl.LoadSavedFiltersAsync(service);
        CollectionAssert.AreEqual(new[] { "A", "B" }, ctrl.SavedFilters.Select(f => f.Name).ToArray());
        Assert.AreEqual("B", ctrl.SavedFilter!.Name);

        service.SavedFiltersFake.Filters.RemoveAll(f => f.Name == "B");
        await ctrl.LoadSavedFiltersAsync(service);
        Assert.IsNull(ctrl.SavedFilter, "Deleted in the web app.");

        ctrl.ChooseSavedFilter(ctrl.SavedFilters[0]);
        await ctrl.LoadSavedFiltersAsync(new FakeKntService());
        Assert.IsNull(ctrl.SavedFilter);
        Assert.IsEmpty(ctrl.SavedFilters);
    }

    [TestMethod]
    public async Task Load_ThatFails_LeavesThePanelWithoutFilters_AndOpensNothing()
    {
        var (ctrl, service, view, _) = CreateCtrl();
        service.SavedFiltersFake.GetAllAsyncImpl = () => throw new InvalidOperationException("The database is not there.");

        await ctrl.LoadSavedFiltersAsync(service);

        Assert.IsEmpty(ctrl.SavedFilters);
        Assert.IsNull(view.LastShownInfo);
    }

    [TestMethod]
    public async Task Load_OfARepositoryLeftMeanwhile_IsIgnored()
    {
        var (ctrl, slow, _, _) = CreateCtrl();
        var answer = new TaskCompletionSource<Result<List<SavedNotesFilterDto>>>();
        slow.SavedFiltersFake.GetAllAsyncImpl = () => answer.Task;
        var loading = ctrl.LoadSavedFiltersAsync(slow);
        await ctrl.LoadSavedFiltersAsync(new FakeKntService());

        answer.SetResult(new Result<List<SavedNotesFilterDto>>(new List<SavedNotesFilterDto> { Saved("Of the other", new NotesFilterDto()) }));
        await loading;

        Assert.IsEmpty(ctrl.SavedFilters);
    }

    [TestMethod]
    public async Task SaveAsNew_Save_Rename_AndDelete()
    {
        var (ctrl, service, _, _) = CreateCtrl();
        await ctrl.LoadSavedFiltersAsync(service);

        Assert.IsTrue(await ctrl.SaveAsNewFilterAsync("C", new NotesFilterDto { Topic = "c", OrderColumn = "Topic" }));
        Assert.AreEqual("C", ctrl.SavedFilter!.Name, "The new one is the one chosen.");
        Assert.IsNull(ctrl.SavedFilter.Filter.OrderColumn, "Only what the panel shows.");
        Assert.HasCount(3, ctrl.SavedFilters);

        Assert.IsTrue(await ctrl.SaveFilterAsync(new NotesFilterDto { Topic = "c2" }));
        Assert.IsTrue(await ctrl.RenameFilterAsync("C2"));
        Assert.AreEqual("C2", ctrl.SavedFilter.Name);
        Assert.AreEqual("c2", ctrl.SavedFilter.Filter.Topic);

        Assert.IsTrue(await ctrl.DeleteFilterAsync());
        Assert.IsNull(ctrl.SavedFilter);
        Assert.HasCount(2, ctrl.SavedFilters);
        Assert.IsFalse(await ctrl.SaveFilterAsync(new NotesFilterDto()), "None chosen.");
    }

    [TestMethod]
    public async Task ASaveThatFails_IsTold_AndWhatWasChosenStays()
    {
        var (ctrl, service, view, denied) = CreateCtrl();
        await ctrl.LoadSavedFiltersAsync(service);
        ctrl.ChooseSavedFilter(ctrl.SavedFilters[0]);
        service.SavedFiltersFake.SaveAsyncImpl = _ =>
        {
            var result = new Result<SavedNotesFilterDto>();
            result.AddErrorMessage("No room.");
            return Task.FromResult(result);
        };

        Assert.IsFalse(await ctrl.SaveFilterAsync(new NotesFilterDto { Topic = "new" }));

        StringAssert.Contains(view.LastShownInfo, "No room.");
        Assert.AreEqual("A", ctrl.SavedFilter!.Name);
        Assert.IsEmpty(denied);
    }

    [TestMethod]
    public async Task AGuest_IsToldBeforeTheNameIsAsked()
    {
        var (ctrl, service, _, denied) = CreateCtrl();
        service.EnforceAuthorization = true;
        await ctrl.LoadSavedFiltersAsync(service);
        Assert.IsTrue(await ctrl.CanSaveFiltersAsync());

        service.CurrentUser.RoleDefinition = "Guest";
        Assert.IsFalse(await ctrl.CanSaveFiltersAsync());
        StringAssert.Contains(denied.Single(), "Staff");
    }

    [TestMethod]
    public async Task NameErrors()
    {
        var (ctrl, service, _, _) = CreateCtrl();
        await ctrl.LoadSavedFiltersAsync(service);
        ctrl.ChooseSavedFilter(ctrl.SavedFilters[0]);

        Assert.AreEqual(SavedNotesFilterRules.NameRequired, ctrl.NewFilterNameError(" "));
        Assert.AreEqual(SavedNotesFilterRules.NameInUse("a"), ctrl.NewFilterNameError(" a "));
        Assert.IsNull(ctrl.RenameFilterNameError("a"), "The case of its own name can change.");
        Assert.AreEqual(SavedNotesFilterRules.NameInUse("b"), ctrl.RenameFilterNameError("b"));
        Assert.IsNull(ctrl.NewFilterNameError("c"));
    }

    #endregion

    #region The panel

    private sealed class PanelWindow : IDisposable
    {
        private readonly NotesFilterParamForm _form;

        public PanelWindow(params SavedNotesFilterDto[] filters)
        {
            Service = new FakeKntService();
            Service.SavedFiltersFake.Filters.AddRange(filters);
            Ctrl = new NotesFilterParamCtrl(new Store(new TestFactoryViews()));
            Ctrl.FilterApplied += (_, e) => Applied.Add(e.Entity.NotesFilter);
            _form = new NotesFilterParamForm(Ctrl) { StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), ShowInTaskbar = false };
            _form.Show();
            Application.DoEvents();
            Wait(Ctrl.LoadSavedFiltersAsync(Service));
            Call("ShowSavedFilters");
        }

        public FakeKntService Service { get; }
        public NotesFilterParamCtrl Ctrl { get; }
        public List<NotesFilterDto> Applied { get; } = new();
        public int Width
        {
            get => _form.Width;
            set
            {
                _form.Width = value;
                Application.DoEvents();
            }
        }
        public ComboBox Combo => Field<ComboBox>("comboSavedFilters");
        public Button More => Field<Button>("buttonMoreFilter");

        // The options of the menu of the saved filters that can be chosen now.
        public string[] Options
        {
            get
            {
                using var menu = Menu();
                return menu.Items.OfType<ToolStripMenuItem>().Where(i => i.Enabled).Select(i => i.Text!).ToArray();
            }
        }

        public void ClickOption(string text)
        {
            using var menu = Menu();
            menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == text).PerformClick();
            Application.DoEvents();
        }

        private ContextMenuStrip Menu() =>
            (ContextMenuStrip)typeof(NotesFilterParamForm).GetMethod("SavedFiltersMenu", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(_form, null)!;

        public T Field<T>(string name) => (T)typeof(NotesFilterParamForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(_form)!;

        public void Call(string name, params object[] args) =>
            typeof(NotesFilterParamForm).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(_form, args);

        // As the user: the list changes and then tells it.
        public void Choose(int index)
        {
            Combo.SelectedIndex = index;
            Call("comboSavedFilters_SelectionChangeCommitted", Combo, EventArgs.Empty);
            Application.DoEvents();
        }

        private static void Wait(Task task)
        {
            while (!task.IsCompleted)
                Application.DoEvents();
            task.GetAwaiter().GetResult();
        }

        public void Dispose() => _form.Dispose();
    }

    private static void OnStaThread(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null)
            throw new AssertFailedException($"The panel failed: {error}");
    }

    [TestMethod]
    public void WithoutFilters_TheListSaysSo_AndOnlyANewOneCanBeSaved() => OnStaThread(() =>
    {
        using var panel = new PanelWindow();

        Assert.IsFalse(panel.Combo.Enabled);
        Assert.AreEqual(SavedNotesFilterRules.NoFilters, panel.Combo.Text);
        Assert.IsTrue(panel.More.Enabled);
        CollectionAssert.AreEqual(new[] { SavedNotesFilterRules.SaveAsNew }, panel.Options);
    });

    [TestMethod]
    public void InANarrowPanel_TheSecondDateGoesToItsOwnLine_AndBackWhenItFits() => OnStaThread(() =>
    {
        using var panel = new PanelWindow();
        var from = panel.Field<TextBox>("textModifiedFrom");
        var to = panel.Field<TextBox>("textModifiedTo");
        var button = panel.Field<Button>("buttonModifiedTo");
        var attributes = panel.Field<ListView>("listViewAttributes");
        var addAttribute = panel.Field<Button>("buttonAddAttribute");
        var designed = (to.Bounds, button.Bounds, attributes.Bounds, addAttribute.Bounds);
        Assert.AreEqual(from.Top, to.Top);
        var width = panel.Width;

        panel.Width = width * 3 / 4;

        Assert.AreEqual(from.Left, to.Left);
        Assert.IsTrue(to.Top >= from.Bottom && addAttribute.Top >= to.Bottom && attributes.Top >= addAttribute.Bottom, "Something is covered.");
        Assert.IsTrue(button.Right <= button.Parent!.ClientSize.Width, "The button of the second date is cut.");
        Assert.AreEqual(designed.Item3.Bottom, attributes.Bottom);

        panel.Width = width;

        Assert.AreEqual(designed, (to.Bounds, button.Bounds, attributes.Bounds, addAttribute.Bounds));
    });

    [TestMethod]
    public void ChoosingOne_FillsThePanel_AndAppliesIt() => OnStaThread(() =>
    {
        var folderId = Guid.NewGuid();
        var saved = Saved("Mine", new NotesFilterDto
        {
            Topic = "a topic", Description = "text", SearchInResources = true, Tags = "tag", FolderId = folderId, IncludeChildFolders = true,
            ModifiedFrom = new DateTime(2026, 2, 3), AttributesFilter = { new AtrFilterDto { AtrId = Guid.NewGuid(), AtrName = "State", Value = "Open" } }
        });
        saved.FolderName = "Invoices";
        using var panel = new PanelWindow(saved, Saved("Other", new NotesFilterDto { Topic = "other" }));
        Assert.AreEqual(-1, panel.Combo.SelectedIndex);

        panel.Choose(0);

        Assert.AreEqual("a topic", panel.Field<TextBox>("textTopic").Text);
        Assert.AreEqual("Invoices", panel.Field<TextBox>("textFolder").Text);
        Assert.IsTrue(panel.Field<CheckBox>("checkIncludeChildFolders").Checked);
        Assert.HasCount(1, panel.Field<ListView>("listViewAttributes").Items);
        Assert.IsTrue(SavedNotesFilterRules.SameCriteria(saved.Filter, panel.Applied.Single()));
        Assert.AreEqual("Mine", panel.Combo.Text, "No changes.");
        CollectionAssert.AreEqual(new[] { SavedNotesFilterRules.SaveAsNew, SavedNotesFilterRules.Rename, SavedNotesFilterRules.Delete }, panel.Options);

        panel.Choose(1);

        Assert.AreEqual("", panel.Field<TextBox>("textFolder").Text, "Nothing of the one before stays.");
        Assert.HasCount(0, panel.Field<ListView>("listViewAttributes").Items);
        Assert.IsTrue(SavedNotesFilterRules.SameCriteria(new NotesFilterDto { Topic = "other" }, panel.Applied[1]));
    });

    [TestMethod]
    public void AChange_IsMarked_AndSaved_AndCleanLeavesNoneChosen() => OnStaThread(() =>
    {
        using var panel = new PanelWindow(Saved("Mine", new NotesFilterDto { Topic = "a" }));
        panel.Choose(0);
        var topic = panel.Field<TextBox>("textTopic");

        topic.Text = "b";
        Assert.AreEqual("Mine *", panel.Combo.Text);
        Assert.Contains(SavedNotesFilterRules.Save, panel.Options);
        topic.Text = "a";
        Assert.AreEqual("Mine", panel.Combo.Text, "As it was saved again.");
        Assert.DoesNotContain(SavedNotesFilterRules.Save, panel.Options);

        panel.Field<TextBox>("textModifiedFrom").Text = "not a date";
        Assert.Contains(SavedNotesFilterRules.Save, panel.Options, "Not what is saved.");
        panel.Field<TextBox>("textModifiedFrom").Text = "";

        topic.Text = "b";
        panel.ClickOption(SavedNotesFilterRules.Save);
        Assert.AreEqual("b", panel.Service.SavedFiltersFake.Filters.Single().Filter.Topic);
        Assert.AreEqual("Mine", panel.Combo.Text);
        Assert.DoesNotContain(SavedNotesFilterRules.Save, panel.Options);

        panel.Call("buttonClean_Click", panel.More, EventArgs.Empty);
        Assert.AreEqual(-1, panel.Combo.SelectedIndex);
        Assert.AreEqual("", topic.Text);
        CollectionAssert.AreEqual(new[] { SavedNotesFilterRules.SaveAsNew }, panel.Options);
        Assert.HasCount(1, panel.Service.SavedFiltersFake.Filters, "Nothing is deleted.");
        Assert.HasCount(1, panel.Applied, "Clean does not filter.");
    });

    #endregion
}
