using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The rules of the scheduled summaries (KNote Atlas, stage 3b, B16, B17): when a schedule is due and which period it summarizes (the
/// previous week, Monday to Sunday, or the previous month), a new one starting at its next time, a missed time made once with its last
/// period, three attempts for a period, «Run now», the words of the screen and the email, and what a valid list is.
/// </summary>
[TestClass]
public class ScheduledSummaryRulesTests
{
    // 2027-01-04 and 2027-01-11 are Mondays.
    private static ScheduledSummaryDto Weekly(DayOfWeek day = DayOfWeek.Monday, int minutes = 6 * 60, DateTime? since = null) => new()
    {
        ScheduleId = Guid.NewGuid(), Name = "Team week", Frequency = EnumScheduleFrequency.Weekly, DayOfWeek = day, TimeOfDayMinutes = minutes,
        Since = since ?? new DateTime(2026, 12, 1)
    };

    private static ScheduledSummaryDto Monthly(int day = 1, DateTime? since = null) => new()
    {
        ScheduleId = Guid.NewGuid(), Name = "Month", Frequency = EnumScheduleFrequency.Monthly, DayOfMonth = day, TimeOfDayMinutes = 6 * 60,
        Since = since ?? new DateTime(2026, 12, 1)
    };

    private static ScheduledSummaryStateDto State(ScheduledSummaryDto schedule, DateTime from, EnumScheduledSummaryResult result, int attempts = 1) =>
        new() { ScheduleId = schedule.ScheduleId, PeriodFrom = from, PeriodTo = from.AddDays(6), Result = result, Attempts = attempts };

    [TestMethod]
    public void Weekly_ItSummarizesThePreviousWeek_FromItsTime()
    {
        var schedule = Weekly();

        Assert.AreEqual(new DateTime(2027, 1, 4, 6, 0, 0), ScheduledSummaryRules.LastOccurrence(schedule, new DateTime(2027, 1, 11, 5, 59, 0)));
        var due = ScheduledSummaryRules.Due(schedule, null, new DateTime(2027, 1, 11, 6, 0, 0))!;
        Assert.AreEqual((new DateTime(2027, 1, 4), new DateTime(2027, 1, 10), false), (due.From, due.To, due.RunNow));
        Assert.AreEqual(new DateTime(2027, 1, 18, 6, 0, 0), ScheduledSummaryRules.NextOccurrence(schedule, new DateTime(2027, 1, 11, 6, 0, 0)));
    }

    [TestMethod]
    public void OnAnotherDayOfTheWeek_ItIsStillThePreviousWeek_MondayToSunday()
    {
        // Sunday at 23:00: not the week ending today.
        var due = ScheduledSummaryRules.Due(Weekly(DayOfWeek.Sunday, 23 * 60), null, new DateTime(2027, 1, 10, 23, 30, 0))!;
        Assert.AreEqual((new DateTime(2026, 12, 28), new DateTime(2027, 1, 3)), (due.From, due.To));

        due = ScheduledSummaryRules.Due(Weekly(DayOfWeek.Wednesday), null, new DateTime(2027, 1, 13, 9, 0, 0))!;
        Assert.AreEqual((new DateTime(2027, 1, 4), new DateTime(2027, 1, 10)), (due.From, due.To));
    }

    [TestMethod]
    public void Monthly_ItSummarizesThePreviousMonth()
    {
        var schedule = Monthly(day: 3);

        var due = ScheduledSummaryRules.Due(schedule, null, new DateTime(2027, 3, 3, 7, 0, 0))!;
        Assert.AreEqual((new DateTime(2027, 2, 1), new DateTime(2027, 2, 28)), (due.From, due.To));
        Assert.AreEqual(new DateTime(2027, 4, 3, 6, 0, 0), ScheduledSummaryRules.NextOccurrence(schedule, new DateTime(2027, 3, 3, 7, 0, 0)));
        Assert.AreEqual(new DateTime(2027, 3, 3, 6, 0, 0), ScheduledSummaryRules.NextOccurrence(schedule, new DateTime(2027, 3, 2, 7, 0, 0)));
        Assert.AreEqual((new DateTime(2026, 12, 1), new DateTime(2026, 12, 31)),
            ScheduledSummaryRules.Period(EnumScheduleFrequency.Monthly, new DateTime(2027, 1, 1, 6, 0, 0)));
    }

    [TestMethod]
    public void ANewSchedule_StartsAtItsNextTime_NotWithTheOneThatAlreadyPassed()
    {
        // Created on Wednesday: last Monday does not count.
        var schedule = Weekly(since: new DateTime(2027, 1, 6, 10, 0, 0));

        Assert.IsNull(ScheduledSummaryRules.Due(schedule, null, new DateTime(2027, 1, 8, 12, 0, 0)));
        Assert.AreEqual(new DateTime(2027, 1, 11, 6, 0, 0), ScheduledSummaryRules.NextOccurrence(schedule, new DateTime(2027, 1, 6, 10, 0, 0)));
        Assert.IsNotNull(ScheduledSummaryRules.Due(schedule, null, new DateTime(2027, 1, 11, 6, 0, 0)));
        // A start in the future (another clock): its next time is after it.
        Assert.AreEqual(new DateTime(2027, 1, 11, 6, 0, 0), ScheduledSummaryRules.NextOccurrence(schedule, new DateTime(2027, 1, 5, 6, 0, 0)));
    }

    [TestMethod]
    public void AMissedTime_IsMadeOnce_OnlyWithItsLastPeriod()
    {
        var schedule = Weekly();
        var state = State(schedule, new DateTime(2026, 12, 28), EnumScheduledSummaryResult.Done);

        // Three Mondays later: only the last week, no arrears.
        var due = ScheduledSummaryRules.Due(schedule, state, new DateTime(2027, 1, 20, 9, 0, 0))!;
        Assert.AreEqual((new DateTime(2027, 1, 11), new DateTime(2027, 1, 17)), (due.From, due.To));
        Assert.IsNull(ScheduledSummaryRules.Due(schedule, State(schedule, new DateTime(2027, 1, 11), EnumScheduledSummaryResult.Done),
            new DateTime(2027, 1, 20, 9, 0, 0)), "done: not again");
    }

    [TestMethod]
    public void APeriodThatFails_IsTriedThreeTimes_AndAnInterruptedOneAgain()
    {
        var schedule = Weekly();
        var now = new DateTime(2027, 1, 11, 9, 0, 0);
        var week = new DateTime(2027, 1, 4);

        Assert.IsNotNull(ScheduledSummaryRules.Due(schedule, State(schedule, week, EnumScheduledSummaryResult.Failed, attempts: 2), now));
        Assert.IsNull(ScheduledSummaryRules.Due(schedule, State(schedule, week, EnumScheduledSummaryResult.Failed, attempts: 3), now));
        Assert.IsNotNull(ScheduledSummaryRules.Due(schedule, State(schedule, week, EnumScheduledSummaryResult.Running, attempts: 1), now),
            "the installation stopped while it was being made");
        Assert.IsNotNull(ScheduledSummaryRules.Due(schedule, State(schedule, week.AddDays(-7), EnumScheduledSummaryResult.Failed, attempts: 3), now),
            "a new period starts again");
        schedule.Enabled = false;
        Assert.IsNull(ScheduledSummaryRules.Due(schedule, null, now), "off");
    }

    [TestMethod]
    public void RunNow_MakesItsLastPeriod_EvenOffOrDone_AndACancelDoesNotCount()
    {
        var schedule = Weekly(since: new DateTime(2027, 1, 13));
        schedule.Enabled = false;
        var now = new DateTime(2027, 1, 13, 12, 0, 0);
        var state = State(schedule, new DateTime(2027, 1, 4), EnumScheduledSummaryResult.Done, attempts: 1);
        state.RunNowRequested = true;

        var due = ScheduledSummaryRules.Due(schedule, state, now)!;
        Assert.AreEqual((new DateTime(2027, 1, 4), new DateTime(2027, 1, 10), true), (due.From, due.To, due.RunNow));

        var started = ScheduledSummaryRules.Started(state, due, now);
        Assert.AreEqual((1, EnumScheduledSummaryResult.Running, false, now), (started.Attempts, started.Result, started.RunNowRequested, started.RunDateTime));
        var canceled = ScheduledSummaryRules.Canceled(started, runNow: true);
        Assert.AreEqual((0, EnumScheduledSummaryResult.None, true), (canceled.Attempts, canceled.Result, canceled.RunNowRequested));

        // Not «Run now»: the same period, one attempt more; a new one, the first.
        var failed = State(schedule, new DateTime(2027, 1, 4), EnumScheduledSummaryResult.Failed, attempts: 2);
        Assert.AreEqual(3, ScheduledSummaryRules.Started(failed, due with { RunNow = false }, now).Attempts);
        Assert.AreEqual(1, ScheduledSummaryRules.Started(failed, due with { From = new DateTime(2027, 1, 11), RunNow = false }, now).Attempts);
    }

    [TestMethod]
    public void AllDue_InTheOrderOfTheList()
    {
        var first = Weekly();
        var second = Monthly();
        var off = Weekly();
        off.Enabled = false;
        var schedules = new ScheduledSummariesDto { Schedules = { first, off, second } };

        var due = ScheduledSummaryRules.AllDue(schedules, new ScheduledSummariesStateDto(), new DateTime(2027, 2, 1, 7, 0, 0));

        CollectionAssert.AreEqual(new[] { first.ScheduleId, second.ScheduleId }, due.Select(d => d.Schedule.ScheduleId).ToList());
    }

    [TestMethod]
    public void TheWords_OfTheScreenAndOfTheEmail()
    {
        var schedule = Weekly(DayOfWeek.Friday, 7 * 60 + 30);
        Assert.AreEqual("Weekly, Friday at 07:30", ScheduledSummaryRules.FrequencyText(schedule));
        Assert.AreEqual("Monthly, day 15 at 06:00", ScheduledSummaryRules.FrequencyText(Monthly(15)));
        Assert.AreEqual("Team week: 04/01/2027 - 10/01/2027", ScheduledSummaryRules.Subject(schedule, new DateTime(2027, 1, 4), new DateTime(2027, 1, 10)));
        schedule.Subject = "  Weekly report ";
        Assert.AreEqual("Weekly report", ScheduledSummaryRules.Subject(schedule, new DateTime(2027, 1, 4), new DateTime(2027, 1, 10)));

        var done = State(schedule, new DateTime(2027, 1, 4), EnumScheduledSummaryResult.Done);
        done.RunDateTime = new DateTime(2027, 1, 11, 6, 2, 0);
        done.NoteNumber = 123;
        done.EmailedTo = 2;
        Assert.AreEqual("Done 11/01/2027 06:02 (04/01/2027 - 10/01/2027), note KN#123, emailed to 2", ScheduledSummaryRules.ResultText(done, "kn#"));
        var failed = State(schedule, new DateTime(2027, 1, 4), EnumScheduledSummaryResult.Failed, attempts: 1);
        failed.RunDateTime = done.RunDateTime;
        failed.Error = "The model is not available.";
        Assert.AreEqual("Failed 11/01/2027 06:02 (04/01/2027 - 10/01/2027) (attempt 1 of 3): The model is not available.",
            ScheduledSummaryRules.ResultText(failed));
        Assert.AreEqual("", ScheduledSummaryRules.ResultText(null));
        Assert.AreEqual("Asked to run now", ScheduledSummaryRules.ResultText(new ScheduledSummaryStateDto { RunNowRequested = true }));

        var html = ScheduledSummaryRules.EmailHtml("A <b>", "Work & co", new DateTime(2027, 1, 4), new DateTime(2027, 1, 10), 123, "KN#", "<p>Summary</p>");
        StringAssert.Contains(html, "«A &lt;b&gt;» of the repository «Work &amp; co», 04/01/2027 - 10/01/2027, note <b>KN#123</b>.");
        StringAssert.Contains(html, "<p>Summary</p>");
    }

    [TestMethod]
    public void AValidList_NamesUniqueDaysAndAddresses()
    {
        var a = Weekly();
        var b = Weekly();
        b.Name = " TEAM WEEK ";
        Assert.AreEqual("There is already a schedule named «Team week».", ScheduledSummaryRules.Errors(new ScheduledSummariesDto { Schedules = { a, b } }).First());
        // Two new ones (no id yet) with the same name too.
        var n1 = new ScheduledSummaryDto { Name = "New" };
        var n2 = new ScheduledSummaryDto { Name = "new" };
        var twice = ScheduledSummaryRules.Errors(new ScheduledSummariesDto { Schedules = { n1, n2 } });
        Assert.IsTrue(twice.Count > 0 && twice.All(e => e.StartsWith("There is already a schedule named")));

        var wrong = Monthly(day: 29);
        wrong.Name = "";
        wrong.TimeOfDayMinutes = 24 * 60;
        wrong.EmailAddresses = ["ana@example.com", "not an address", "x@y"];
        var errors = ScheduledSummaryRules.Errors(wrong);
        CollectionAssert.AreEqual(new[]
        {
            "A schedule needs a name.", "The schedule: the day of the month goes from 1 to 28.", "The schedule: the time is not valid.",
            "The schedule: not valid email addresses: not an address, x@y."
        }, errors);

        var many = Weekly();
        many.EmailAddresses = Enumerable.Range(1, 21).Select(i => $"user{i}@example.com").ToList();
        Assert.AreEqual("«Team week»: 20 email addresses at most.", ScheduledSummaryRules.Errors(many).Single());
        var list = new ScheduledSummariesDto { Schedules = Enumerable.Range(1, 21).Select(i => new ScheduledSummaryDto { Name = $"S{i}" }).ToList() };
        Assert.AreEqual("20 schedules at most.", ScheduledSummaryRules.Errors(list).Single());
        Assert.AreEqual(0, ScheduledSummaryRules.Errors(new ScheduledSummariesDto { Schedules = { Weekly(), Monthly() } }).Count);
    }

    [TestMethod]
    public void TheAddresses_AndTheScheduleAsItIsKept()
    {
        CollectionAssert.AreEqual(new[] { "ana@example.com", "luis@example.com" },
            ScheduledSummaryRules.ParseAddresses(" ana@example.com; luis@example.com,\r\nANA@example.com "));
        Assert.AreEqual(0, ScheduledSummaryRules.ParseAddresses(null).Count);

        var schedule = Weekly();
        schedule.Name = "  Week  ";
        schedule.Keywords = " ";
        schedule.Words = 50;
        schedule.DayOfMonth = 40;
        schedule.EmailAddresses = [" a@b.com", "A@B.com", ""];
        var kept = ScheduledSummaryRules.Normalized(schedule);
        Assert.AreEqual(("Week", null, PeriodSummaryRules.MinWords, 28), (kept.Name, kept.Keywords, kept.Words, kept.DayOfMonth));
        CollectionAssert.AreEqual(new[] { "a@b.com" }, kept.EmailAddresses);
        Assert.AreEqual(" a@b.com", schedule.EmailAddresses[0], "a copy");
    }

    [TestMethod]
    public void ItsStartMoves_WhenItIsNew_OrItsDayOrTimeChanges()
    {
        var before = Weekly();
        Assert.IsTrue(ScheduledSummaryRules.TimingChanged(null, before));
        var after = ScheduledSummaryRules.Copy(before);
        after.Name = "Other";
        after.EmailAddresses = ["a@b.com"];
        after.DayOfMonth = 9;
        Assert.IsFalse(ScheduledSummaryRules.TimingChanged(before, after), "the day of the month does not count for a weekly one");
        after.TimeOfDayMinutes = 7 * 60;
        Assert.IsTrue(ScheduledSummaryRules.TimingChanged(before, after));
        after = ScheduledSummaryRules.Copy(before);
        after.Frequency = EnumScheduleFrequency.Monthly;
        Assert.IsTrue(ScheduledSummaryRules.TimingChanged(before, after));
    }

    [TestMethod]
    public void TheHistory_TellsEachScheduleWithItsValues()
    {
        var folder = Guid.NewGuid();
        var kept = Weekly();
        var gone = Monthly();
        var before = new ScheduledSummariesDto { Schedules = { kept, gone } };
        var changed = ScheduledSummaryRules.Copy(kept);
        changed.TimeOfDayMinutes = 7 * 60;
        changed.FolderId = folder;
        changed.EmailAddresses = ["ana@example.com"];
        var added = Weekly();
        added.Name = "New one";
        var after = new ScheduledSummariesDto { Schedules = { changed, added } };

        var details = StructureChangeDescriber.ScheduledSummaries(before, after, id => id == folder ? @"Home\Work" : null, _ => null);
        var fields = details.Fields!.ToDictionary(f => f.Field, f => (f.Before, f.After));

        Assert.AreEqual(("Weekly, Monday at 06:00", "Weekly, Monday at 07:00"), fields["Team week · When"]);
        Assert.AreEqual((null, @"Home\Work"), fields["Team week · Folder"]);
        Assert.AreEqual((null, "ana@example.com"), fields["Team week · Email addresses"]);
        Assert.AreEqual(("Month", null), fields["Month · Name"]);
        Assert.AreEqual((null, "New one"), fields["New one · Name"]);
        Assert.IsFalse(fields.ContainsKey("Team week · Name"));
    }
}
