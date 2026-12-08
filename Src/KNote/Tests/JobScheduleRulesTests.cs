using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Tests;

/// <summary>JobScheduleRules (KNote's job engine): when a periodic job is due, every N minutes, at a time, in a window, on some days.</summary>
[TestClass]
public class JobScheduleRulesTests
{
    // A Wednesday.
    private static readonly DateTime Wednesday = new(2026, 12, 2);

    private static JobScheduleDto Every(int minutes) => new() { EveryMinutes = minutes };

    private static JobScheduleDto At(int hour, params DayOfWeek[] days) => new() { At = TimeSpan.FromHours(hour), Days = days.ToList() };

    [TestMethod]
    public void EveryMinutes_NeverRun_IsDueNow_AndAfterARun_ItsMinutesLater()
    {
        var now = Wednesday.AddHours(10);

        Assert.AreEqual(now, JobScheduleRules.NextDue(Every(15), null, now));
        Assert.IsTrue(JobScheduleRules.IsDue(Every(15), null, now));

        var ran = now.AddMinutes(-5);
        Assert.AreEqual(ran.AddMinutes(15), JobScheduleRules.NextDue(Every(15), ran, now));
        Assert.IsFalse(JobScheduleRules.IsDue(Every(15), ran, now));
        Assert.IsTrue(JobScheduleRules.IsDue(Every(15), ran, now.AddMinutes(10)));
    }

    [TestMethod]
    public void AtATime_ARunMissed_IsMadeOnce_AsSoonAsItCan()
    {
        var purge = At(3);

        // The app was closed at 03:00: at 10:00 the run of today is due, once.
        Assert.IsTrue(JobScheduleRules.IsDue(purge, Wednesday.AddDays(-1).AddHours(3), Wednesday.AddHours(10)));
        Assert.IsTrue(JobScheduleRules.IsDue(purge, null, Wednesday.AddHours(10)), "never run: the last time that passed");
        // It ran at 10:00: the next one, tomorrow at 03:00.
        Assert.IsFalse(JobScheduleRules.IsDue(purge, Wednesday.AddHours(10), Wednesday.AddHours(11)));
        Assert.AreEqual(Wednesday.AddDays(1).AddHours(3), JobScheduleRules.NextDue(purge, Wednesday.AddHours(10), Wednesday.AddHours(11)));
        // Before 03:00, the run of yesterday counts.
        Assert.IsFalse(JobScheduleRules.IsDue(purge, Wednesday.AddDays(-1).AddHours(3), Wednesday.AddHours(2)));
    }

    [TestMethod]
    public void AtATime_OnSomeDays_OnlyThoseDays()
    {
        var mondays = At(7, DayOfWeek.Monday);
        var lastMonday = Wednesday.AddDays(-2).AddHours(7);

        Assert.IsFalse(JobScheduleRules.IsDue(mondays, lastMonday, Wednesday.AddHours(8)));
        Assert.AreEqual(Wednesday.AddDays(5).AddHours(7), JobScheduleRules.NextDue(mondays, lastMonday, Wednesday.AddHours(8)));
        Assert.IsTrue(JobScheduleRules.IsDue(mondays, lastMonday.AddDays(-7), Wednesday.AddHours(8)), "the last Monday was missed");
    }

    [TestMethod]
    public void EveryMinutes_OnSomeDays_WaitsForTheNextOne()
    {
        var weekdays = new JobScheduleDto { EveryMinutes = 60, Days = { DayOfWeek.Monday, DayOfWeek.Friday } };
        var now = Wednesday.AddHours(10);

        Assert.IsFalse(JobScheduleRules.IsDue(weekdays, null, now));
        Assert.AreEqual(Wednesday.AddDays(2), JobScheduleRules.NextDue(weekdays, null, now), "Friday, from its start");
        Assert.IsTrue(JobScheduleRules.IsDue(weekdays, null, Wednesday.AddDays(2).AddHours(9)));
    }

    [TestMethod]
    public void AWindow_ThatCrossesMidnight_BelongsToTheDayItStarts()
    {
        var night = new JobScheduleDto { EveryMinutes = 30, WindowFrom = TimeSpan.FromHours(22), WindowTo = TimeSpan.FromHours(6), Days = { DayOfWeek.Wednesday } };

        Assert.IsTrue(JobScheduleRules.InWindow(night, Wednesday.AddHours(23)));
        Assert.IsTrue(JobScheduleRules.InWindow(night, Wednesday.AddDays(1).AddHours(5)), "Thursday 05:00 is the window of Wednesday");
        Assert.IsFalse(JobScheduleRules.InWindow(night, Wednesday.AddHours(5)), "Wednesday 05:00 is the window of Tuesday");
        Assert.IsFalse(JobScheduleRules.InWindow(night, Wednesday.AddHours(12)));
    }

    [TestMethod]
    public void AWindow_DueOutsideIt_WaitsForItsStart()
    {
        var window = new JobScheduleDto { EveryMinutes = 30, WindowFrom = TimeSpan.FromHours(1), WindowTo = TimeSpan.FromHours(6) };
        var now = Wednesday.AddHours(10);

        Assert.IsFalse(JobScheduleRules.IsDue(window, null, now));
        Assert.AreEqual(Wednesday.AddDays(1).AddHours(1), JobScheduleRules.NextDue(window, null, now));
        Assert.IsTrue(JobScheduleRules.IsDue(window, null, Wednesday.AddDays(1).AddHours(2)));
    }

    [TestMethod]
    public void AtATime_AWindow_IsRefused_AndOneSavedBefore_IsNotUsed()
    {
        var noon = new JobScheduleDto { At = TimeSpan.FromHours(12), WindowFrom = TimeSpan.FromHours(22), WindowTo = TimeSpan.FromHours(6) };
        StringAssert.Contains(noon.GetErrorMessage(), "only for \"every N minutes\"");

        // Saved before: it runs at its time, not when the window opens (it ran at 22:00), and it is not refused (it would never run).
        Assert.AreEqual(Wednesday.AddHours(12), JobScheduleRules.NextDue(noon, Wednesday.AddDays(-1).AddHours(12), Wednesday.AddHours(11)));
        Assert.IsTrue(JobScheduleRules.IsDue(noon, Wednesday.AddDays(-1).AddHours(12), Wednesday.AddHours(12)));
        Assert.IsNull(noon.Effective().GetErrorMessage());
        Assert.IsFalse(noon.Effective().HasWindow);
        Assert.IsTrue(noon.HasWindow, "Effective gives a copy");
    }

    [TestMethod]
    public void AtATime_ARunMissed_IsMadeOnlyOnce_AlsoWithAWindowSavedBefore()
    {
        // 03:00 with 01:00–07:00 saved before, the app closed at 03:00 on Tuesday: the window made the missed run wait to Wednesday
        // 01:00, and it ran again at 03:00. Now it is made on Tuesday, as soon as it can, and on Wednesday at 03:00.
        var purge = new JobScheduleDto { At = TimeSpan.FromHours(3), WindowFrom = TimeSpan.FromHours(1), WindowTo = TimeSpan.FromHours(7) };
        var lastRun = Wednesday.AddDays(-2).AddHours(3);

        Assert.IsTrue(JobScheduleRules.IsDue(purge, lastRun, Wednesday.AddDays(-1).AddHours(10)), "Tuesday, as soon as it can");
        var ranTuesday = Wednesday.AddDays(-1).AddHours(10);
        Assert.IsFalse(JobScheduleRules.IsDue(purge, ranTuesday, Wednesday.AddHours(1)));
        Assert.AreEqual(Wednesday.AddHours(3), JobScheduleRules.NextDue(purge, ranTuesday, Wednesday.AddHours(1)));
    }

    [TestMethod]
    public void ASchedule_NotValid_IsNeverDue_AndSaysWhy()
    {
        Assert.IsNull(JobScheduleRules.NextDue(new JobScheduleDto(), null, Wednesday));
        Assert.IsFalse(JobScheduleRules.IsDue(new JobScheduleDto(), null, Wednesday));
        Assert.IsNotNull(new JobScheduleDto().GetErrorMessage());
        Assert.IsNotNull(new JobScheduleDto { EveryMinutes = 0 }.GetErrorMessage());
        Assert.IsNotNull(new JobScheduleDto { EveryMinutes = 5, WindowFrom = TimeSpan.FromHours(1) }.GetErrorMessage(), "a window needs both ends");
        Assert.IsNotNull(new JobScheduleDto { At = TimeSpan.FromHours(25) }.GetErrorMessage());
        Assert.IsNull(new JobScheduleDto { At = TimeSpan.FromHours(3) }.GetErrorMessage());
    }
}
