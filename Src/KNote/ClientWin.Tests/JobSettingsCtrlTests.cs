using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The tab Scheduled of the panel «Background jobs» (BackgroundJobsCtrl, KNote's background jobs, T.3b) and «Scheduled jobs settings»
/// (JobSettingsCtrl, T34): the periodic jobs of the repository chosen with their settings, the ones another installation runs only seen
/// (T35) and the app's own tasks of this computer (T32); «Run now» for ProjectManagers and up; the settings for Admins, a job left as its
/// defaults not kept.
/// </summary>
[TestClass]
public class JobSettingsCtrlTests
{
    private static JobSettingsDto Daily(string kind, int hour) => new() { Kind = kind, Schedule = new JobScheduleDto { At = TimeSpan.FromHours(hour) } };

    private static (Store Store, FakeKntService Service, ServiceRef ServiceRef) NewRepository(EnumRoles role, JobsSettingsDto saved)
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "armando" };
        var service = new FakeKntService();
        var serviceRef = TestServiceRefFactory.CreateWithFakeService(service);
        service.RepositoryRef = serviceRef.RepositoryRef;
        service.JobsFake.GetSettingsAsyncImpl = () => Task.FromResult(new Result<JobsSettingsDto>(saved));
        service.JobsFake.GetStatesAsyncImpl = () => Task.FromResult(new Result<List<JobStateDto>>(new List<JobStateDto>
        {
            new() { Kind = JobKinds.EmailAlarms, LastRun = new JobRunDto { Started = DateTime.UtcNow.AddMinutes(-1), Result = EnumJobRunResult.Done,
                Computer = "SRV" } }
        }));
        store.AddServiceRef(serviceRef);
        store.Security.SetRepositoryRole(service, role);
        return (store, service, serviceRef);
    }

    [TestMethod]
    public async Task Scheduled_TheJobsOfTheRepository_TheOnesOfTheServerOnlySeen_AndTheTasksOfThisComputer()
    {
        var (store, _, serviceRef) = NewRepository(EnumRoles.Staff, new JobsSettingsDto { Jobs = { Daily(JobKinds.HistoryPurge, 5) } });
        store.Settings.General.AutoSaveActivated = true;
        store.Settings.General.AutoSaveSeconds = 60;
        store.Settings.General.AlarmActivated = false;
        var notified = new List<string>();
        store.AccessDeniedNotifier = notified.Add;
        var view = new FakeBackgroundJobsView();
        store.FactoryViews.Registry.Register<BackgroundJobsCtrl, IViewBackgroundJobs>(_ => view);
        var ctrl = new BackgroundJobsCtrl(store);
        ctrl.Run();

        await ctrl.LoadScheduledAsync();

        Assert.IsNull(ctrl.ScheduledError);
        var purge = ctrl.Scheduled.Single(l => l.Row?.Kind == JobKinds.HistoryPurge);
        Assert.AreEqual((serviceRef.RepositoryRef.RepositoryId, "Every day at 05:00", true), (purge.RepositoryId, purge.Schedule, purge.CanRunNow));
        var alarms = ctrl.Scheduled.Single(l => l.Row?.Kind == JobKinds.EmailAlarms);
        Assert.IsFalse(alarms.CanRunNow, "the Server's job is seen, not run here (T35)");
        StringAssert.Contains(alarms.HandledBy, "SRV");

        var thisComputer = ctrl.Scheduled.Where(l => l.Row == null).ToList();
        Assert.AreEqual(2, thisComputer.Count, "T32: the autosave and the alarms check");
        Assert.AreEqual((JobTexts.AutoSave, "Every 60 seconds", JobTexts.Never), (thisComputer[0].Job, thisComputer[0].Schedule, thisComputer[0].LastRun));
        Assert.AreEqual((JobTexts.AlarmsCheck, JobTexts.Off), (thisComputer[1].Job, thisComputer[1].Schedule));
        Assert.IsFalse(ctrl.RunNow(thisComputer[0]));

        Assert.IsFalse(ctrl.RunNow(purge), "Staff");
        Assert.AreEqual(1, notified.Count);
        Assert.IsTrue(view.RefreshViewCallCount > 0);

        ctrl.Finalize();
    }

    [TestMethod]
    public async Task Scheduled_ShowsOnlyTheRepositoryChosen_TheActiveOneAtFirst_AndItsSettings()
    {
        var (store, service, active) = NewRepository(EnumRoles.Admin, new JobsSettingsDto { Jobs = { Daily(JobKinds.HistoryPurge, 5) } });
        var otherService = new FakeKntService();
        var other = TestServiceRefFactory.CreateWithFakeService(otherService);
        otherService.RepositoryRef = other.RepositoryRef;
        otherService.JobsFake.GetSettingsAsyncImpl = () => throw new InvalidOperationException("The database is locked");
        store.AddServiceRef(other);
        store.Security.SetRepositoryRole(otherService, EnumRoles.Admin);
        void Activate(ServiceRef serviceRef) => store.ChangeActiveFolderWithServiceRef(
            new FolderWithServiceRef { ServiceRef = serviceRef, FolderInfo = new FolderInfoDto { FolderId = Guid.NewGuid() } });
        Activate(active);
        var settingsView = new FakeJobSettingsView { OnShowModal = () => new Result<EControllerResult>(EControllerResult.Executed) };
        IKntService? settingsOf = null;
        store.FactoryViews.Registry.Register<JobSettingsCtrl, IViewJobSettings>(c =>
        {
            settingsOf = c.Service;
            return settingsView;
        });
        store.FactoryViews.Registry.Register<BackgroundJobsCtrl, IViewBackgroundJobs>(_ => new FakeBackgroundJobsView());
        var ctrl = new BackgroundJobsCtrl(store);
        ctrl.Run();
        List<Guid?> Shown() => ctrl.Scheduled.Where(l => l.Row != null).Select(l => l.RepositoryId).Distinct().ToList();

        await ctrl.LoadScheduledAsync();

        Assert.AreEqual(active.RepositoryRef.RepositoryId, ctrl.ScheduledRepositoryId);
        CollectionAssert.AreEqual(new List<Guid?> { active.RepositoryRef.RepositoryId }, Shown());
        Assert.IsNull(ctrl.ScheduledError, "the other repository is not read");

        Activate(other);
        await ctrl.LoadScheduledAsync();
        CollectionAssert.AreEqual(new List<Guid?> { active.RepositoryRef.RepositoryId }, Shown(), "it stays in the repository it shows");
        await ctrl.OpenSettingsAsync(null);
        Assert.AreSame(service, settingsOf, "without a line, the settings of the repository of the tab, not of the active one");

        ctrl.ScheduledRepositoryId = other.RepositoryRef.RepositoryId;
        await ctrl.LoadScheduledAsync();
        Assert.IsEmpty(Shown());
        StringAssert.Contains(ctrl.ScheduledError, "The database is locked");
        Assert.AreEqual(2, ctrl.Scheduled.Count, "the tasks of this computer, whatever the repository");

        ctrl.Finalize();
    }

    [TestMethod]
    public async Task RunNow_IsForProjectManagersAndUp_AndTheJobGoesToTheTabNow()
    {
        var (store, _, _) = NewRepository(EnumRoles.ProjectManager, new JobsSettingsDto());
        store.FactoryViews.Registry.Register<BackgroundJobsCtrl, IViewBackgroundJobs>(_ => new FakeBackgroundJobsView());
        var ctrl = new BackgroundJobsCtrl(store);
        ctrl.Run();
        await ctrl.LoadScheduledAsync();

        Assert.IsTrue(ctrl.RunNow(ctrl.Scheduled.Single(l => l.Row?.Kind == JobKinds.HistoryPurge)));

        ctrl.Finalize();
    }

    [TestMethod]
    public async Task TheSettings_AreForAdmins_ReadSavedOrAsTheirDefaults_AndAJobLeftAsItsDefaultsIsNotKept()
    {
        var serverJob = Daily(JobKinds.EmailAlarms, 1);
        var (store, service, _) = NewRepository(EnumRoles.Admin, new JobsSettingsDto { Jobs = { Daily(JobKinds.HistoryPurge, 5), serverJob } });
        JobsSettingsDto? sent = null;
        service.JobsFake.SaveSettingsAsyncImpl = s =>
        {
            sent = s;
            return Task.FromResult(new Result<JobsSettingsDto>(s));
        };
        var ctrl = new JobSettingsCtrl(store, service);
        Assert.IsTrue(ctrl.CheckAccess());

        Assert.IsTrue(await ctrl.LoadAsync());
        var purge = ctrl.Jobs.Single(j => j.Kind == JobKinds.HistoryPurge);
        Assert.AreEqual("05:00", purge.At);
        Assert.IsFalse(ctrl.Jobs.Any(j => j.Kind == JobKinds.EmailAlarms), "only the app's periodic jobs");

        purge.At = "03:00";
        Assert.IsTrue(await ctrl.SaveAsync());

        Assert.IsTrue(ctrl.Saved);
        Assert.AreEqual(JobKinds.EmailAlarms, sent!.Jobs.Single().Kind, "the purge back to its defaults goes; the Server's job stays");
    }

    [TestMethod]
    public async Task TheSettings_NotValid_AreNotSaved_AndSayWhy()
    {
        var (store, service, _) = NewRepository(EnumRoles.Admin, new JobsSettingsDto());
        var ctrl = new JobSettingsCtrl(store, service);
        Assert.IsTrue(await ctrl.LoadAsync());

        ctrl.Jobs.Single(j => j.Kind == JobKinds.HistoryPurge).At = "25:00";

        Assert.IsFalse(await ctrl.SaveAsync(), "SaveSettingsAsync is not configured: it would throw");
        StringAssert.StartsWith(ctrl.Error, "History purge:");
        Assert.IsFalse(ctrl.Saved);
    }

    [TestMethod]
    public async Task OpenSettings_FromThePanel_RefusedToStaff_AndSavedByAnAdmin_ReadsScheduledAgain()
    {
        var saved = new JobsSettingsDto();
        var (store, service, _) = NewRepository(EnumRoles.Staff, saved);
        service.JobsFake.SaveSettingsAsyncImpl = s =>
        {
            saved = s;
            return Task.FromResult(new Result<JobsSettingsDto>(s));
        };
        service.JobsFake.GetSettingsAsyncImpl = () => Task.FromResult(new Result<JobsSettingsDto>(saved));
        var notified = new List<string>();
        store.AccessDeniedNotifier = notified.Add;
        var settingsView = new FakeJobSettingsView();
        JobSettingsCtrl? settingsCtrl = null;
        store.FactoryViews.Registry.Register<JobSettingsCtrl, IViewJobSettings>(c =>
        {
            settingsCtrl = c;
            return settingsView;
        });
        settingsView.OnShowModal = () =>
        {
            settingsCtrl!.Jobs.Single(j => j.Kind == JobKinds.HistoryPurge).At = "04:30";
            settingsCtrl.SaveAsync().GetAwaiter().GetResult();
            return new Result<EControllerResult>(EControllerResult.Executed);
        };
        store.FactoryViews.Registry.Register<BackgroundJobsCtrl, IViewBackgroundJobs>(_ => new FakeBackgroundJobsView());
        var ctrl = new BackgroundJobsCtrl(store);
        ctrl.Run();
        await ctrl.LoadScheduledAsync();
        var line = ctrl.Scheduled.Single(l => l.Row?.Kind == JobKinds.HistoryPurge);

        await ctrl.OpenSettingsAsync(line);
        Assert.AreEqual(1, notified.Count, "Staff");
        Assert.IsNull(settingsCtrl, "refused: the view is not even created");

        store.Security.SetRepositoryRole(service, EnumRoles.Admin);
        await ctrl.OpenSettingsAsync(line);

        Assert.AreEqual(new TimeSpan(4, 30, 0), saved.Jobs.Single().Schedule.At);
        Assert.AreEqual("Every day at 04:30", ctrl.Scheduled.Single(l => l.Row?.Kind == JobKinds.HistoryPurge).Schedule, "read again");

        ctrl.Finalize();
    }
}
