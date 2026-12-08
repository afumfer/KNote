using System;
using KNote.Model.Jobs;

namespace KNote.Model;

/// <summary>
/// When a periodic job is due (KNote's job engine), on the local hours of the installation:
/// - every N minutes since its last run (never run: now);
/// - once a day at a time (At): due from the last time of the day that has passed if it did not run after it, so a run missed while
///   the app was closed is made once, as soon as it can;
/// - every N minutes with a window, only inside it (it can cross midnight); at a time, the window is not used (JobScheduleDto.Effective);
/// - with days, only on them (the day the window or the time starts).
/// </summary>
public static class JobScheduleRules
{
    /// <summary>When the job is due: a time before or equal to now means now (if it is in its window). Null: never (no valid schedule).</summary>
    public static DateTime? NextDue(JobScheduleDto schedule, DateTime? lastStart, DateTime now)
    {
        schedule = schedule?.Effective();
        if (schedule == null || schedule.GetErrorMessage() != null)
            return null;

        DateTime due;
        if (schedule.At is TimeSpan at)
        {
            // The last time of the day that has passed (on an allowed day); if the job ran after it, the next one.
            var last = LastOccurrence(schedule, at, now);
            due = last != null && (lastStart == null || lastStart < last) ? last.Value : NextOccurrence(schedule, at, now);
        }
        else
            due = lastStart == null ? now : lastStart.Value.AddMinutes(schedule.EveryMinutes!.Value);

        var from = due > now ? due : now;
        if (schedule.HasWindow)
            return InWindow(schedule, from) ? due : NextWindowStart(schedule, from);
        // Every N minutes on some days: on another day, the start of the next one allowed.
        return schedule.At == null && !InWindow(schedule, from) ? NextAllowedDay(schedule, from) : due;
    }

    /// <summary>Whether it is due now: its time has come and it is inside its window and its days.</summary>
    public static bool IsDue(JobScheduleDto schedule, DateTime? lastStart, DateTime now) =>
        NextDue(schedule, lastStart, now) is DateTime due && due <= now && InWindow(schedule, now);

    /// <summary>Whether now is inside the window and the days of the schedule (with none, always).</summary>
    public static bool InWindow(JobScheduleDto schedule, DateTime now)
    {
        schedule = schedule?.Effective();
        if (schedule == null)
            return false;
        // At a time: its days are those of the time (NextDue), not those of now (a Monday run missed is made on Wednesday).
        if (!schedule.HasWindow)
            return schedule.At != null || DayAllowed(schedule, now.Date);

        var from = schedule.WindowFrom!.Value;
        var to = schedule.WindowTo!.Value;
        var time = now.TimeOfDay;
        if (from < to)
            return time >= from && time < to && DayAllowed(schedule, now.Date);
        // It crosses midnight: before the end, it is the window that started the day before.
        return time >= from ? DayAllowed(schedule, now.Date) : time < to && DayAllowed(schedule, now.Date.AddDays(-1));
    }

    private static bool DayAllowed(JobScheduleDto schedule, DateTime day) =>
        schedule.Days == null || schedule.Days.Count == 0 || schedule.Days.Contains(day.DayOfWeek);

    // The time «at» of the most recent allowed day, if it has passed (a week back at most).
    private static DateTime? LastOccurrence(JobScheduleDto schedule, TimeSpan at, DateTime now)
    {
        for (var day = 0; day <= 7; day++)
        {
            var candidate = now.Date.AddDays(-day) + at;
            if (candidate <= now && DayAllowed(schedule, candidate.Date))
                return candidate;
        }
        return null;
    }

    private static DateTime NextOccurrence(JobScheduleDto schedule, TimeSpan at, DateTime now)
    {
        for (var day = 0; day <= 7; day++)
        {
            var candidate = now.Date.AddDays(day) + at;
            if (candidate > now && DayAllowed(schedule, candidate.Date))
                return candidate;
        }
        return now.Date.AddDays(1) + at;
    }

    private static DateTime NextAllowedDay(JobScheduleDto schedule, DateTime after)
    {
        for (var day = 1; day <= 7; day++)
            if (DayAllowed(schedule, after.Date.AddDays(day)))
                return after.Date.AddDays(day);
        return after.Date.AddDays(1);
    }

    // The next start of the window after a time (on an allowed day).
    private static DateTime NextWindowStart(JobScheduleDto schedule, DateTime after)
    {
        for (var day = 0; day <= 8; day++)
        {
            var candidate = after.Date.AddDays(day) + schedule.WindowFrom!.Value;
            if (candidate >= after && DayAllowed(schedule, candidate.Date))
                return candidate;
        }
        return after.Date.AddDays(1) + schedule.WindowFrom!.Value;
    }
}
