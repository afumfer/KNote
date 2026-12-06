using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Tests;

/// <summary>
/// The tab Scheduled of the panel «Background jobs» (KNote's background jobs, T.3b): its rows (JobScheduledRules.Rows, T35), who takes care
/// of each job, the settings an Admin saves (Merge, T34), the editor's rules (JobSettingsEdit) and the schedule in words (JobTexts).
/// </summary>
[TestClass]
public class JobScheduledRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Repository = Guid.NewGuid();
    private static readonly LeaseRules.Holder Me = new("desktop-1", "LAPTOP", EnumJobHosts.Desktop, "armando");
    private static readonly LeaseRules.Holder Server = new("server-1", "SRV", EnumJobHosts.Server, null);

    private static JobSettingsDto Daily(string kind, int hour) => new() { Kind = kind, Schedule = new JobScheduleDto { At = TimeSpan.FromHours(hour) } };

    private static readonly JobScheduledRules.Periodic Purge = new(JobKinds.HistoryPurge, true, Daily(null, 3));

    #region Rows

    [TestMethod]
    public void Rows_TheJobsOfThisInstallation_WithTheirSettings_ThenTheOnesOfAnotherOnlySeen()
    {
        var settings = new JobsSettingsDto { Jobs = { Daily(JobKinds.HistoryPurge, 4) } };
        var states = new List<JobStateDto>
        {
            new() { Kind = JobKinds.EmailAlarms, LastRun = new JobRunDto { Started = Now.AddMinutes(-1), Result = EnumJobRunResult.Done, Computer = "SRV" } }
        };

        var rows = JobScheduledRules.Rows(Repository, new[] { Purge }, settings, states, Array.Empty<JobSnapshotDto>(), Me, Now);

        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual((JobKinds.HistoryPurge, true, TimeSpan.FromHours(4)), (rows[0].Kind, rows[0].RunsHere, rows[0].Settings.Schedule.At.Value),
            "the saved settings rule over the defaults");
        Assert.AreEqual((JobKinds.EmailAlarms, false), (rows[1].Kind, rows[1].RunsHere), "the Server's alarms are seen, not run here (T35)");
        Assert.AreEqual($"{JobTexts.AnotherInstallation} (SRV)", rows[1].HandledBy);
        Assert.IsNull(rows[1].State);
    }

    [TestMethod]
    public void Rows_WithoutSavedSettings_GiveTheDefaults_AndTheStateOfTheEngine()
    {
        var running = new JobSnapshotDto { JobId = Guid.NewGuid(), Kind = JobKinds.HistoryPurge, RepositoryId = Repository, State = EnumJobState.Running };
        var slot = new JobSnapshotDto { JobId = Guid.NewGuid(), Kind = JobKinds.HistoryPurge, RepositoryId = Repository, State = EnumJobState.Scheduled,
            NextDue = Now.AddHours(5) };
        var otherRepository = new JobSnapshotDto { Kind = JobKinds.HistoryPurge, RepositoryId = Guid.NewGuid(), State = EnumJobState.Waiting };

        var row = JobScheduledRules.Rows(Repository, new[] { Purge }, null, null, new[] { slot, otherRepository, running }, Me, Now).Single();

        Assert.AreEqual(TimeSpan.FromHours(3), row.Settings.Schedule.At);
        Assert.AreEqual(EnumJobState.Running, row.State, "a live job tells more than its slot");
    }

    [TestMethod]
    public void Rows_TheLastRun_IsTheNewestOfTheRepositoryAndOfThisInstallation()
    {
        var saved = new JobRunDto { Started = Now.AddDays(-1), Result = EnumJobRunResult.Done };
        var slot = new JobSnapshotDto { Kind = JobKinds.HistoryPurge, RepositoryId = Repository, State = EnumJobState.Scheduled, Started = Now.AddHours(-1),
            Result = EnumJobRunResult.NothingToDo };

        var row = JobScheduledRules.Rows(Repository, new[] { Purge }, null, new[] { new JobStateDto { Kind = JobKinds.HistoryPurge, LastRun = saved } },
            new[] { slot }, Me, Now).Single();

        Assert.AreEqual((Now.AddHours(-1), EnumJobRunResult.NothingToDo), (row.LastRun.Started, row.LastRun.Result),
            "a run with nothing to do is only kept in memory (T12), but it is the last one");
    }

    #endregion

    #region Who takes care of it

    [TestMethod]
    public void HandledBy_IsTheHolderOfItsLease()
    {
        var mine = new JobStateDto { Lease = LeaseRules.Take(Me, Now) };
        var server = new JobStateDto { Lease = LeaseRules.Take(Server, Now) };
        var expired = new JobStateDto { Lease = LeaseRules.Take(Server, Now.AddHours(-1)) };

        Assert.AreEqual(JobTexts.ThisComputer, JobScheduledRules.HandledBy(true, true, mine, Me, Now));
        Assert.AreEqual($"{JobTexts.TheServer} (SRV)", JobScheduledRules.HandledBy(true, true, server, Me, Now));
        Assert.AreEqual(JobTexts.NobodyNow, JobScheduledRules.HandledBy(true, true, expired, Me, Now));
        Assert.AreEqual(JobTexts.NobodyNow, JobScheduledRules.HandledBy(true, true, null, Me, Now));
        Assert.AreEqual(JobTexts.ThisServer, JobScheduledRules.HandledBy(true, false, null, Server, Now), "without a lease, who runs it");
    }

    [TestMethod]
    public void OtherProgress_IsTheHeartbeatOfAnotherInstallation_NotMine()
    {
        var other = new JobStateDto { Progress = new JobProgressDto { Done = 1, Total = 2, Text = "Applying the retention", At = Now.AddMinutes(-3),
            InstallationId = "server-1", Computer = "SRV" } };
        var mine = new JobStateDto { Progress = new JobProgressDto { InstallationId = "desktop-1", At = Now } };

        Assert.AreEqual("Running in SRV: Applying the retention · 1 of 2 (3 min ago)", JobScheduledRules.OtherProgress(other, Me, Now));
        Assert.AreEqual("", JobScheduledRules.OtherProgress(mine, Me, Now));
        Assert.AreEqual("", JobScheduledRules.OtherProgress(null, Me, Now));
    }

    #endregion

    #region Settings saved (T34)

    [TestMethod]
    public void Merge_AJobLeftAsItsDefaults_IsNotKept_AndTheOthersStay()
    {
        var saved = new JobsSettingsDto { Jobs = { Daily(JobKinds.HistoryPurge, 5), Daily(JobKinds.EmailAlarms, 1) } };

        var merged = JobScheduledRules.Merge(saved, new[] { Daily(JobKinds.HistoryPurge, 3) }, new[] { Purge });

        Assert.AreEqual(JobKinds.EmailAlarms, merged.Jobs.Single().Kind, "the purge back to its defaults goes; the Server's job is not touched");

        merged = JobScheduledRules.Merge(saved, new[] { Daily(JobKinds.HistoryPurge, 2) }, new[] { Purge });
        Assert.AreEqual(TimeSpan.FromHours(2), merged.Jobs.Single(j => j.Kind == JobKinds.HistoryPurge).Schedule.At);
        Assert.AreEqual(TimeSpan.FromHours(5), saved.Jobs[0].Schedule.At, "the saved settings are not changed");
    }

    [TestMethod]
    public void SameSettings_TheOrderOfTheDaysDoesNotCount()
    {
        var a = Daily("A", 3);
        a.Schedule.Days = new() { DayOfWeek.Friday, DayOfWeek.Monday };
        var b = Daily("B", 3);
        b.Schedule.Days = new() { DayOfWeek.Monday, DayOfWeek.Friday, DayOfWeek.Monday };

        Assert.IsTrue(JobScheduledRules.SameSettings(a, b));
        b.MaxItems = 10;
        Assert.IsFalse(JobScheduledRules.SameSettings(a, b));
    }

    #endregion

    #region The editor (JobSettingsEdit)

    [TestMethod]
    public void TheEditor_GivesBackTheSameSettings()
    {
        var settings = new JobSettingsDto
        {
            Kind = JobKinds.HistoryPurge, MaxItems = 50,
            Schedule = new JobScheduleDto { EveryMinutes = 90, WindowFrom = TimeSpan.FromHours(22), WindowTo = TimeSpan.FromHours(6),
                Days = { DayOfWeek.Saturday, DayOfWeek.Sunday } },
            Options = { ["x"] = "1" }
        };

        var edit = JobSettingsEdit.From(settings);
        Assert.AreEqual((false, 90, "22:00", "06:00"), (edit.Daily, edit.Minutes, edit.WindowFrom, edit.WindowTo));

        var (back, error) = edit.ToSettings();
        Assert.IsNull(error);
        Assert.IsTrue(JobScheduledRules.SameSettings(settings, back));
    }

    [TestMethod]
    public void TheEditor_EveryDay_IsAllTheDaysOrNone()
    {
        var edit = JobSettingsEdit.From(Daily(JobKinds.HistoryPurge, 3));
        Assert.AreEqual(7, edit.Days.Count, "every day: all checked");

        var (settings, _) = edit.ToSettings();
        Assert.AreEqual(0, settings.Schedule.Days.Count, "all checked: every day, saved as none");

        edit.Days.Clear();
        Assert.IsNotNull(edit.ToSettings().Error, "an enabled job needs some day");
    }

    [TestMethod]
    public void TheEditor_SaysWhatIsNotValid_InTheJobsName()
    {
        var edit = JobSettingsEdit.From(Daily(JobKinds.HistoryPurge, 3));
        edit.At = "25:00";
        StringAssert.StartsWith(edit.ToSettings().Error, "History purge:");

        edit.At = "3:30";
        Assert.AreEqual(new TimeSpan(3, 30, 0), edit.ToSettings().Settings.Schedule.At);

        // The window, only with «every N minutes».
        edit.Daily = false;
        edit.WindowFrom = "22:00";
        StringAssert.Contains(edit.ToSettings().Error, "window", "both ends or none");

        edit.WindowTo = "22:00";
        StringAssert.StartsWith(edit.ToSettings().Error, "History purge:", "a window from one time to another (the DTO's rule)");
    }

    [TestMethod]
    public void TheEditor_EveryDayAt_HasNoWindow_AndTheLimitOfEachRunIsKeptAsItComes()
    {
        // Saved before the window went only with «every N minutes»: the editor does not show it.
        var saved = Daily(JobKinds.HistoryPurge, 3);
        saved.MaxItems = 50;
        saved.Schedule.WindowFrom = TimeSpan.FromHours(1);
        saved.Schedule.WindowTo = TimeSpan.FromHours(7);
        var edit = JobSettingsEdit.From(saved);
        Assert.AreEqual(("", ""), (edit.WindowFrom, edit.WindowTo));

        // Written with «every N minutes» and then «every day at»: not saved; back to «every N minutes», it is there.
        edit.Daily = false;
        edit.WindowFrom = "22:00";
        edit.WindowTo = "06:00";
        edit.Daily = true;
        var (settings, error) = edit.ToSettings();
        Assert.IsNull(error);
        Assert.IsFalse(settings.Schedule.HasWindow);
        Assert.AreEqual(50, settings.MaxItems, "the limit is not edited: kept as it comes");

        edit.Daily = false;
        Assert.AreEqual(TimeSpan.FromHours(22), edit.ToSettings().Settings.Schedule.WindowFrom);
    }

    [TestMethod]
    public void Merge_AJobKept_WithATimeAndAWindowSavedBefore_LosesTheWindow_SoTheSaveIsNotRefused()
    {
        var other = Daily("OtherKind", 4);
        other.Schedule.WindowFrom = TimeSpan.FromHours(1);
        other.Schedule.WindowTo = TimeSpan.FromHours(7);
        var saved = new JobsSettingsDto { Jobs = { other } };

        var merged = JobScheduledRules.Merge(saved, new[] { Daily(JobKinds.HistoryPurge, 2) }, Array.Empty<JobScheduledRules.Periodic>());

        Assert.IsNull(merged.GetErrorMessage());
        Assert.IsFalse(merged.Jobs.Single(j => j.Kind == "OtherKind").Schedule.HasWindow);
        Assert.IsTrue(saved.Jobs[0].Schedule.HasWindow, "the saved settings are not changed");
    }

    #endregion

    #region Texts

    [TestMethod]
    public void TheSchedule_InWords()
    {
        Assert.AreEqual("Every day at 03:00", JobTexts.Schedule(Daily("A", 3)));
        var every = new JobSettingsDto
        {
            MaxItems = 100,
            Schedule = new JobScheduleDto { EveryMinutes = 5, WindowFrom = TimeSpan.FromHours(22), WindowTo = TimeSpan.FromHours(6),
                Days = { DayOfWeek.Sunday, DayOfWeek.Monday } }
        };
        Assert.AreEqual("Every 5 minutes, 22:00–06:00, Mon, Sun", JobTexts.Schedule(every), "the limit of each run is not shown");
        var savedBefore = Daily("A", 3);
        savedBefore.Schedule.WindowFrom = TimeSpan.FromHours(1);
        savedBefore.Schedule.WindowTo = TimeSpan.FromHours(7);
        Assert.AreEqual("Every day at 03:00", JobTexts.Schedule(savedBefore), "a time of the day has no window");
        Assert.AreEqual("Every 2 hours", JobTexts.Every(120));
        Assert.AreEqual(JobTexts.Off, JobTexts.Schedule(new JobSettingsDto { Enabled = false }));
        Assert.AreEqual(JobTexts.Off, JobTexts.AppTaskSchedule(false, 60));
        Assert.AreEqual("Every 60 seconds", JobTexts.AppTaskSchedule(true, 60));
        Assert.AreEqual(JobTexts.Never, JobTexts.AppTaskLast(null, DateTime.Now));
    }

    #endregion
}
