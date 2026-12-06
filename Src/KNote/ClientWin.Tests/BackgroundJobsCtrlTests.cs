using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The panel «Background jobs» of the app (BackgroundJobsCtrl, KNote's background jobs, T.2b): the tab Now shows what runs and what is
/// queued in the app's engine and is read again at each change of a job; «Cancel» is for whoever asked for the job. And the search asks
/// the app's engine for the update of the semantic index (DesktopIndexRefresher, J6, T14): an IndexRefresh job of its repository.
/// </summary>
[TestClass]
public class BackgroundJobsCtrlTests
{
    [TestMethod]
    public async Task ThePanel_ShowsWhatRuns_ReadsItAgainAtEachChange_AndCancelsWhatTheUserAskedFor()
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "armando" };
        var view = new FakeBackgroundJobsView();
        store.FactoryViews.Registry.Register<BackgroundJobsCtrl, IViewBackgroundJobs>(_ => view);
        var service = new FakeKntService();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = store.Jobs.RunAsync(JobKinds.Resources, service, async token =>
        {
            running.TrySetResult();
            await release.Task.WaitAsync(token);
        });
        await running.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var ctrl = new BackgroundJobsCtrl(store);
        ctrl.Run();

        var job = ctrl.Jobs.Single();
        Assert.AreEqual((JobKinds.Resources, EnumJobState.Running, "armando"), (job.Kind, job.State, job.RequestedBy));
        Assert.AreEqual("Process pending resources", ctrl.KindText(job));
        Assert.AreEqual(1, view.ShowViewCallCount);
        Assert.IsTrue(ctrl.CanCancel(job));
        store.AppUserName = "ana";
        Assert.IsFalse(ctrl.CanCancel(job), "another user, not an Admin");
        store.AppUserName = "armando";

        var refreshes = view.RefreshViewCallCount;
        Assert.IsTrue(ctrl.Cancel(job));
        var outcome = await run.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual(EnumJobRunResult.Canceled, outcome.Result);
        await WaitUntilAsync(() => ctrl.Jobs.Count == 0);
        Assert.IsTrue(view.RefreshViewCallCount > refreshes, "read again at each change of a job");

        ctrl.Finalize();
        Assert.IsFalse(ctrl.IsShown);
    }

    [TestMethod]
    public async Task TheSearch_AsksTheAppsEngine_ForTheUpdateOfTheIndexOfItsRepository()
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "armando" };
        var service = new FakeKntService();
        var serviceRef = TestServiceRefFactory.CreateWithFakeService(service);
        service.RepositoryRef = serviceRef.RepositoryRef;
        store.AddServiceRef(serviceRef);
        var refreshed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.SemanticSearchFake.RefreshPendingAsyncImpl = _ =>
        {
            refreshed.TrySetResult();
            return Task.FromResult(new Result<SemanticIndexProgressDto>(new SemanticIndexProgressDto { NotesDone = 2 }));
        };

        Assert.AreSame(store.IndexRefresher, service.IndexRefresher, "Store.AddServiceRef gives it to the service");
        Assert.IsTrue(service.IndexRefresher!.Request(service));
        await refreshed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsFalse(store.IndexRefresher.Request(new FakeKntService()), "a repository that is not linked");
        Assert.IsTrue(store.Jobs.Engine.Kinds.Single(k => k.Kind == JobKinds.IndexRefresh).Traits is { Lane: EnumJobLane.Ai });
    }

    [TestMethod]
    public async Task TheTabLog_ReadsTheJobsOfTheActiveRepositoryFirst_ShowsMore_AndOffersTheNotesThatExist()
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "armando" };
        var view = new FakeBackgroundJobsView();
        store.FactoryViews.Registry.Register<BackgroundJobsCtrl, IViewBackgroundJobs>(_ => view);
        var other = TestServiceRefFactory.CreateWithFakeService(new FakeKntService());
        var service = new FakeKntService();
        var active = TestServiceRefFactory.CreateWithFakeService(service);
        service.RepositoryRef = active.RepositoryRef;
        store.AddServiceRef(other);
        store.AddServiceRef(active);
        store.ChangeActiveFolderWithServiceRef(new FolderWithServiceRef { ServiceRef = active, FolderInfo = new FolderInfoDto { FolderId = Guid.NewGuid() } });

        var a = new JobNoteDto { NoteId = Guid.NewGuid(), NoteNumber = 12, Topic = "Holidays" };
        var b = new JobNoteDto { NoteId = Guid.NewGuid(), NoteNumber = 14, Topic = "Manual" };
        var gone = new JobNoteDto { NoteId = Guid.NewGuid(), NoteNumber = 13, Topic = "Deleted" };
        var several = JobRow(a, gone, b);
        var one = JobRow(a, gone);
        var none = JobRow(gone);
        var older = JobRow();
        var asked = new List<RepositoryChangesQueryDto>();
        service.HistoryFake.GetRepositoryChangesAsyncImpl = query =>
        {
            asked.Add(query);
            var page = query.Skip == 0
                ? new RepositoryChangesPageDto { Rows = { several, one, none }, Total = 4, ExistingNotes = { a.NoteId, b.NoteId } }
                : new RepositoryChangesPageDto { Rows = { older }, Total = 4 };
            return Task.FromResult(new Result<RepositoryChangesPageDto>(page));
        };
        var ctrl = new BackgroundJobsCtrl(store);

        CollectionAssert.AreEqual(new[] { active.RepositoryRef.RepositoryId, other.RepositoryRef.RepositoryId },
            ctrl.LogRepositories.Select(r => r.RepositoryId).ToList(), "the active one first");
        Assert.AreEqual("", ctrl.LogSummary, "not read yet");
        Assert.IsTrue(await ctrl.LoadLogAsync());

        Assert.AreEqual(HistoryEntities.Job, asked.Single().EntityName, "the query of «Repository changes», only the jobs");
        Assert.HasCount(3, ctrl.Log);
        Assert.AreEqual("4 rows in the last 7 days", ctrl.LogSummary);
        Assert.IsTrue(ctrl.LogHasMore);
        Assert.IsTrue(ctrl.CanOpenLog(several));
        Assert.AreEqual("Open note ...", ctrl.LogOpenText(several));
        Assert.AreEqual("Open note", ctrl.LogOpenText(one));
        Assert.IsFalse(ctrl.CanOpenLog(none), "its note no longer exists");

        Assert.IsTrue(await ctrl.LoadMoreLogAsync());
        Assert.AreEqual(3, asked.Last().Skip);
        Assert.HasCount(4, ctrl.Log);
        Assert.IsFalse(ctrl.LogHasMore);
        Assert.IsTrue(ctrl.CanOpenLog(several), "the notes of the first page are kept");

        // «Open note ...» with several notes asks which one (the view); canceled, nothing opens.
        view.Choice = _ => null;
        await ctrl.OpenLogNoteAsync(several);
        CollectionAssert.AreEqual(new[] { a.NoteId, b.NoteId }, view.OfferedNotes!.Select(n => n.NoteId).ToList());
    }

    [TestMethod]
    public async Task TheTabLog_SaysWhyItCouldNotBeRead()
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "armando" };
        var service = new FakeKntService();
        var serviceRef = TestServiceRefFactory.CreateWithFakeService(service);
        service.RepositoryRef = serviceRef.RepositoryRef;
        store.AddServiceRef(serviceRef);
        service.HistoryFake.GetRepositoryChangesAsyncImpl = _ => throw new InvalidOperationException("The database is locked");
        var ctrl = new BackgroundJobsCtrl(store);

        Assert.IsFalse(await ctrl.LoadLogAsync());

        StringAssert.Contains(ctrl.LogError, "The database is locked");
        Assert.IsNull(ctrl.Log);
    }

    private static KLogDto JobRow(params JobNoteDto[] notes)
    {
        var details = new JobRunDetailsDto { Runs = 1, Items = notes.Length };
        details.Notes.AddRange(notes);
        return new KLogDto
        {
            KLogId = Guid.NewGuid(), EntityName = HistoryEntities.Job, EntityId = KNote.Model.Core.JobLogRules.JobId(JobKinds.Resources),
            ActionType = nameof(EnumHistoryAction.Ran), EntityTitle = "Process pending resources", LastDateTime = DateTime.Now,
            RegistryDateTime = DateTime.Now, ChangeDetails = details.ToJson()
        };
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > until)
                Assert.Fail("It did not happen in time.");
            await Task.Delay(20);
        }
    }
}
