using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;

namespace KNote.ClientWin.Tests;

/// <summary>
/// RepositoryScheduledSummariesCtrl and ScheduledSummaryEditorCtrl («Scheduled summaries» of the KNote Atlas window, stage 3b, B20): the
/// list read with its texts (next time, last result with the repository's mark, the error of the email), each change saved at once with
/// the whole list (new, edited, deleted after asking), «Run now» with the command's notice (or why this computer does not make it) and
/// the job asked for, the last summary opened, the list read again when the job changes state, and the dialog that checks a schedule.
/// </summary>
[TestClass]
public class RepositoryScheduledSummariesCtrlTests
{
    private static readonly Guid NoteId = Guid.NewGuid();

    private sealed class Fixture
    {
        public RepositoryScheduledSummariesCtrl Ctrl { get; init; } = null!;
        public FakeScheduledSummariesView View { get; init; } = null!;
        public FakeKntService Service { get; init; } = null!;
        public Store Store { get; init; } = null!;
        public List<ScheduledSummaryDto> Stored { get; set; } = new();
        public List<ScheduledSummaryStateDto> States { get; set; } = new();
        public List<ScheduledSummariesDto> Saved { get; } = new();
        public List<Guid> RunNow { get; } = new();
        public string Notice { get; set; }
        public int Reads { get; set; }
        // The schedule the dialog gives back (null: canceled).
        public Func<ScheduledSummaryEditorCtrl, ScheduledSummaryDto> Editor { get; set; } = _ => null;
        public List<Guid> Opened { get; } = new();
    }

    private static ScheduledSummaryDto Weekly(string name) => new()
    {
        ScheduleId = Guid.NewGuid(), Name = name, Frequency = EnumScheduleFrequency.Weekly, DayOfWeek = DayOfWeek.Monday, TimeOfDayMinutes = 360
    };

    private static Fixture Create(EnumRoles role = EnumRoles.ProjectManager)
    {
        var factoryViews = new TestFactoryViews();
        var view = new FakeScheduledSummariesView();
        factoryViews.Registry.Register<RepositoryScheduledSummariesCtrl, IViewScheduledSummaries>(_ => view);
        var store = new Store(factoryViews) { AppUserName = "armando" };
        var service = new FakeKntService();
        var serviceRef = TestServiceRefFactory.CreateWithFakeService(service);
        service.RepositoryRef = serviceRef.RepositoryRef;
        service.RepositoryRef.CitationMark = "KN#";
        store.AddServiceRef(serviceRef);
        store.Security.SetRepositoryRole(service, role);

        var fixture = new Fixture { View = view, Service = service, Store = store, Ctrl = new RepositoryScheduledSummariesCtrl(store) };
        fixture.Ctrl.RunEditor = editor => fixture.Editor(editor);
        fixture.Ctrl.OpenNote = (_, noteId) =>
        {
            fixture.Opened.Add(noteId);
            return Task.FromResult(true);
        };
        service.SummariesFake.GetScheduledSummariesAsyncImpl = () =>
        {
            fixture.Reads++;
            return Task.FromResult(new Result<ScheduledSummariesInfoDto>(new ScheduledSummariesInfoDto
            {
                Schedules = fixture.Stored.Select(ScheduledSummaryRules.Copy).ToList(),
                States = fixture.States.ToList(),
                LlmModel = "qwen3"
            }));
        };
        service.SummariesFake.SaveScheduledSummariesAsyncImpl = schedules =>
        {
            fixture.Saved.Add(schedules);
            fixture.Stored = schedules.Schedules.ToList();
            return Task.FromResult(new Result<ScheduledSummariesDto>(schedules));
        };
        service.SummariesFake.RunScheduledSummaryNowAsyncImpl = scheduleId =>
        {
            fixture.RunNow.Add(scheduleId);
            return Task.FromResult(new Result<string>(fixture.Notice));
        };
        return fixture;
    }

    [TestMethod]
    public async Task Load_ShowsTheSchedules_WithTheirResult_AndTheErrorOfTheirEmail()
    {
        var fixture = Create();
        var weekly = Weekly("Weekly report");
        weekly.EmailAddresses = ["me@example.com"];
        fixture.Stored = [weekly];
        fixture.States = [new ScheduledSummaryStateDto
        {
            ScheduleId = weekly.ScheduleId, Result = EnumScheduledSummaryResult.Done, RunDateTime = DateTime.Now, NoteId = NoteId,
            NoteNumber = 123, EmailError = "No server"
        }];

        await fixture.Ctrl.LoadAsync(fixture.Service);

        var shown = fixture.Ctrl.Schedules.Single();
        Assert.AreEqual(ScheduledSummaryRules.ModelText("qwen3"), fixture.Ctrl.StatusText);
        StringAssert.Contains(fixture.Ctrl.ResultText(shown), "note KN#123");
        Assert.AreEqual("Not sent: No server", fixture.Ctrl.EmailText(shown));
        Assert.AreEqual(NoteId, fixture.Ctrl.LastNote(shown));
        Assert.AreEqual(ScheduledSummaryRules.AllFolders, fixture.Ctrl.FolderText(shown));
        Assert.AreEqual("Weekly, Monday at 06:00", fixture.Ctrl.WhenText(shown));
        Assert.IsTrue(fixture.Ctrl.CanSave);
    }

    [TestMethod]
    public async Task New_SavesTheListWithTheNewOne_AndACanceledDialogSavesNothing()
    {
        var fixture = Create();
        fixture.Stored = [Weekly("First")];
        await fixture.Ctrl.LoadAsync(fixture.Service);

        Assert.IsFalse(await fixture.Ctrl.NewAsync(), "the dialog canceled");
        Assert.AreEqual(0, fixture.Saved.Count);

        ScheduledSummaryEditorCtrl? asked = null;
        fixture.Editor = editor =>
        {
            asked = editor;
            return Weekly("Second");
        };
        Assert.IsTrue(await fixture.Ctrl.NewAsync());

        Assert.IsTrue(asked!.IsNew);
        Assert.AreEqual("First", asked.Others.Single().Name, "the name is checked against the others");
        CollectionAssert.AreEqual(new[] { "First", "Second" }, fixture.Saved.Single().Schedules.Select(s => s.Name).ToList());
        Assert.AreEqual(2, fixture.Ctrl.Schedules.Count, "read again after saving");
    }

    [TestMethod]
    public async Task Edit_ReplacesTheSchedule_AndTheDialogIsNotAskedAboutItself()
    {
        var fixture = Create();
        fixture.Stored = [Weekly("First"), Weekly("Second")];
        await fixture.Ctrl.LoadAsync(fixture.Service);
        var second = fixture.Ctrl.Schedules[1];
        fixture.Editor = editor =>
        {
            Assert.IsFalse(editor.IsNew);
            Assert.AreEqual("First", editor.Others.Single().Name);
            var edited = ScheduledSummaryRules.Copy(editor.Schedule);
            edited.Name = "Renamed";
            return edited;
        };

        Assert.IsTrue(await fixture.Ctrl.EditAsync(second));

        CollectionAssert.AreEqual(new[] { "First", "Renamed" }, fixture.Saved.Single().Schedules.Select(s => s.Name).ToList());
        Assert.AreEqual(second.ScheduleId, fixture.Saved.Single().Schedules[1].ScheduleId);
    }

    [TestMethod]
    public async Task Delete_IsAskedAbout_AndSavesTheListWithoutIt()
    {
        var fixture = Create();
        fixture.Stored = [Weekly("First"), Weekly("Second")];
        await fixture.Ctrl.LoadAsync(fixture.Service);
        fixture.View.ShowInfoImpl = (_, _) => DialogResult.No;

        Assert.IsFalse(await fixture.Ctrl.DeleteAsync(fixture.Ctrl.Schedules[0]));
        Assert.AreEqual(0, fixture.Saved.Count);

        fixture.View.ShowInfoImpl = (_, _) => DialogResult.Yes;
        Assert.IsTrue(await fixture.Ctrl.DeleteAsync(fixture.Ctrl.Schedules[0]));

        Assert.AreEqual("Second", fixture.Saved.Single().Schedules.Single().Name);
        StringAssert.Contains(fixture.View.ShownInfo[0], "First");
    }

    [TestMethod]
    public async Task ASaveThatFails_SaysWhy_AndKeepsTheList()
    {
        var fixture = Create();
        fixture.Stored = [Weekly("First")];
        await fixture.Ctrl.LoadAsync(fixture.Service);
        fixture.Service.SummariesFake.SaveScheduledSummariesAsyncImpl = _ =>
        {
            var error = new Result<ScheduledSummariesDto>();
            error.AddErrorMessage("Its folder no longer exists.");
            return Task.FromResult(error);
        };
        fixture.Editor = _ => Weekly("Second");

        Assert.IsFalse(await fixture.Ctrl.NewAsync());

        CollectionAssert.Contains(fixture.View.ShownInfo, "Its folder no longer exists.");
        Assert.AreEqual("First", fixture.Ctrl.Schedules.Single().Name);
        Assert.IsFalse(fixture.Ctrl.IsBusy);
    }

    [TestMethod]
    public async Task RunNow_AsksTheJob_AndSaysTheNoticeOfTheCommand()
    {
        var fixture = Create();
        fixture.Stored = [Weekly("First")];
        await fixture.Ctrl.LoadAsync(fixture.Service);
        var schedule = fixture.Ctrl.Schedules[0];
        fixture.Notice = "It is made by the Server at its next run, within 15 minutes.";

        Assert.IsTrue(await fixture.Ctrl.RunNowAsync(schedule));

        Assert.AreEqual(schedule.ScheduleId, fixture.RunNow.Single());
        CollectionAssert.Contains(fixture.View.ShownInfo, fixture.Notice);
        Assert.IsTrue(fixture.Store.Jobs.Engine.Snapshot().Any(j => j.Kind == JobKinds.ScheduledSummaries
            && j.RepositoryId == fixture.Service.RepositoryRef.RepositoryId), "the job asked for in the app's engine");
    }

    [TestMethod]
    public async Task RunNow_WithoutANotice_SaysThatThisComputerDoesNotMakeIt_WhenItsBackgroundWorkIsOff()
    {
        var fixture = Create();
        fixture.Stored = [Weekly("First")];
        await fixture.Ctrl.LoadAsync(fixture.Service);
        fixture.Notice = null;

        Assert.IsTrue(await fixture.Ctrl.RunNowAsync(fixture.Ctrl.Schedules[0]));

        Assert.IsFalse(fixture.Store.Jobs.Host.AutomaticWork);
        CollectionAssert.Contains(fixture.View.ShownInfo, RepositoryScheduledSummariesCtrl.NotDoneHere);
    }

    [TestMethod]
    public async Task OpenLastSummary_OnlyWithASummaryDone()
    {
        var fixture = Create();
        var done = Weekly("Done");
        var failed = Weekly("Failed");
        fixture.Stored = [done, failed];
        fixture.States =
        [
            new ScheduledSummaryStateDto { ScheduleId = done.ScheduleId, Result = EnumScheduledSummaryResult.Done, NoteId = NoteId, NoteNumber = 1 },
            new ScheduledSummaryStateDto { ScheduleId = failed.ScheduleId, Result = EnumScheduledSummaryResult.Failed, Attempts = 1, Error = "Down" }
        ];
        await fixture.Ctrl.LoadAsync(fixture.Service);

        Assert.IsFalse(await fixture.Ctrl.OpenLastSummaryAsync(fixture.Ctrl.Schedules[1]));
        Assert.IsTrue(await fixture.Ctrl.OpenLastSummaryAsync(fixture.Ctrl.Schedules[0]));

        Assert.AreEqual(NoteId, fixture.Opened.Single());
    }

    [TestMethod]
    public async Task TheList_IsReadAgain_WhenTheJobOfItsRepositoryChangesState_NotAtEachProgress()
    {
        var fixture = Create();
        fixture.Stored = [Weekly("First")];
        await fixture.Ctrl.LoadAsync(fixture.Service);
        var reads = fixture.Reads;
        var jobId = Guid.NewGuid();
        JobSnapshotDto Job(EnumJobState state, Guid? repositoryId = null, string kind = JobKinds.ScheduledSummaries) =>
            new() { JobId = jobId, Kind = kind, RepositoryId = repositoryId ?? fixture.Service.RepositoryRef.RepositoryId, State = state };

        fixture.Store.Events.Publish(new JobChanged(Job(EnumJobState.Running)));
        fixture.Store.Events.Publish(new JobChanged(Job(EnumJobState.Running)));
        fixture.Store.Events.Publish(new JobChanged(Job(EnumJobState.Completed)));
        fixture.Store.Events.Publish(new JobChanged(Job(EnumJobState.Running, Guid.NewGuid())));
        fixture.Store.Events.Publish(new JobChanged(Job(EnumJobState.Ready, kind: JobKinds.RelationsMaintenance)));
        // Read off the UI thread (OffUiThread): waited for.
        for (var i = 0; i < 200 && fixture.Reads < reads + 2; i++)
            await Task.Delay(10);
        await Task.Delay(50);

        Assert.AreEqual(reads + 2, fixture.Reads, "started and ended; not its progress, another repository or another job");

        fixture.Ctrl.Dispose();
        fixture.Store.Events.Publish(new JobChanged(Job(EnumJobState.Failed)));
        Assert.AreEqual(reads + 2, fixture.Reads, "not after the section is closed");
    }

    [TestMethod]
    public void TheDialog_ChecksTheSchedule_AndGivesItNormalized()
    {
        var store = new Store(new TestFactoryViews());
        var service = new FakeKntService();
        var conceptId = Guid.NewGuid();
        var choices = new List<PeriodConceptRules.Choice> { new(conceptId, null, "Project") };
        var other = Weekly("First");
        var editor = new ScheduledSummaryEditorCtrl(store, service, null, [other], meaningAvailable: false, choices);

        editor.Schedule.Name = " first ";
        editor.AddressesText = "me@example.com; not an address";
        Assert.IsFalse(editor.Accept());
        Assert.IsNull(editor.Result);
        Assert.IsTrue(editor.Errors.Any(e => e.StartsWith("There is already a schedule named")), "the name is unique");
        Assert.IsTrue(editor.Errors.Any(e => e.Contains("not valid email address")), "the addresses are checked");

        editor.Schedule.Name = "  Second  ";
        editor.Schedule.MeaningText = "";
        editor.AddressesText = "me@example.com, you@example.com";
        editor.SetConceptChosen(conceptId, true);
        editor.SetConceptChosen(Guid.NewGuid(), true);
        Assert.IsTrue(editor.Accept(), string.Join(" | ", editor.Errors));

        Assert.AreEqual("Second", editor.Result!.Name);
        CollectionAssert.AreEqual(new[] { "me@example.com", "you@example.com" }, editor.Result.EmailAddresses);
        CollectionAssert.AreEqual(new[] { conceptId }, editor.Result.ConceptAttributeIds, "only the attributes that can be chosen");
        Assert.IsNull(editor.Result.MeaningText, "without search by meaning here, nothing of «Talks about…»");
    }

    [TestMethod]
    public async Task TheDialog_ChoosesAFolder_WithItsPath_AndGoesBackToAllFolders()
    {
        var factoryViews = new TestFactoryViews();
        var view = new FakeScheduledSummaryEditorView();
        factoryViews.Registry.Register<ScheduledSummaryEditorCtrl, IViewScheduledSummaryEditor>(_ => view);
        var store = new Store(factoryViews);
        var service = new FakeKntService();
        var rootId = Guid.NewGuid();
        var folderId = Guid.NewGuid();
        service.FoldersFake.GetByIdAsyncImpl = id => Task.FromResult(new Result<FolderDto>(id == folderId
            ? new FolderDto { FolderId = folderId, Name = "Projects", ParentId = rootId }
            : new FolderDto { FolderId = rootId, Name = "Home" }));
        var editor = new ScheduledSummaryEditorCtrl(store, service, Weekly("First"), [], meaningAvailable: true, []);
        editor.ChooseFolder = () => new FolderInfoDto { FolderId = folderId, Name = "Projects" };

        Assert.AreEqual(ScheduledSummaryRules.AllFolders, editor.FolderText);
        Assert.IsTrue(await editor.ChooseFolderAsync());
        Assert.AreEqual(folderId, editor.Schedule.FolderId);
        StringAssert.EndsWith(editor.FolderText, "Projects");

        editor.ClearFolder();
        Assert.IsNull(editor.Schedule.FolderId);
        Assert.AreEqual(ScheduledSummaryRules.AllFolders, editor.FolderText);
        Assert.IsTrue(editor.ShowMeaning);
    }
}
