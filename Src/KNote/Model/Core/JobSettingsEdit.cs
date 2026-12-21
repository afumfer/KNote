using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KNote.Model.Jobs;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The settings of a periodic job as the editor «Scheduled jobs settings» shows them (KNote's background jobs, T.3b), common to both
/// apps: the times as text (HH:mm), the schedule as «every day at» or «every N minutes», and the days (none or all: every day). ToSettings
/// gives the JobSettingsDto back with the error of what is not valid. The window only goes with «every N minutes» (with «every day at»
/// it is not saved), and the limit of each run (MaxItems) is not edited: it is kept as it comes, like the options of the kind.
/// </summary>
public sealed class JobSettingsEdit
{
    public string Kind { get; set; }

    public bool Enabled { get; set; } = true;

    /// <summary>Every day at a time (At); if not, every N minutes (Minutes).</summary>
    public bool Daily { get; set; }

    public string At { get; set; } = "";

    public int Minutes { get; set; } = 60;

    /// <summary>The window, both or none (empty); only with «every N minutes».</summary>
    public string WindowFrom { get; set; } = "";

    public string WindowTo { get; set; } = "";

    public List<DayOfWeek> Days { get; set; } = new();

    /// <summary>The limit of each run, kept as it comes (the editor does not show it).</summary>
    public int? MaxItems { get; set; }

    /// <summary>The options of the kind, kept as they come (the editor does not show them).</summary>
    public Dictionary<string, string> Options { get; set; } = new();

    /// <summary>The days of the week from Monday, for the checkboxes.</summary>
    public static IReadOnlyList<DayOfWeek> Week { get; } =
        new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };

    public static JobSettingsEdit From(JobSettingsDto settings)
    {
        settings ??= new JobSettingsDto();
        var schedule = settings.Schedule ?? new JobScheduleDto();
        // A time of the day has no window (JobScheduleDto.Effective): saved before, it is not shown.
        schedule = schedule.Effective();
        var days = (schedule.Days ?? new List<DayOfWeek>()).Distinct().ToList();
        return new JobSettingsEdit
        {
            Kind = settings.Kind,
            Enabled = settings.Enabled,
            Daily = schedule.At.HasValue || !schedule.EveryMinutes.HasValue,
            At = TimeText(schedule.At),
            Minutes = schedule.EveryMinutes ?? 60,
            WindowFrom = TimeText(schedule.WindowFrom),
            WindowTo = TimeText(schedule.WindowTo),
            Days = days.Count == 0 ? Week.ToList() : Week.Where(days.Contains).ToList(),
            MaxItems = settings.MaxItems,
            Options = new Dictionary<string, string>(settings.Options ?? new())
        };
    }

    /// <summary>The settings, or the error of what is not valid (in the job's name).</summary>
    public (JobSettingsDto Settings, string Error) ToSettings()
    {
        var name = JobTexts.KindName(Kind);
        var schedule = new JobScheduleDto();
        if (Daily)
        {
            if (ParseTime(At) is not TimeSpan at)
                return (null, string.Format(KntTexts.JobSettingsEdit_WriteTheTimeOfTheDay, name));
            schedule.At = at;
        }
        else
            schedule.EveryMinutes = Minutes;

        // The window, only with «every N minutes»: with «every day at» what is written in it is not saved.
        var hasFrom = !Daily && !string.IsNullOrWhiteSpace(WindowFrom);
        var hasTo = !Daily && !string.IsNullOrWhiteSpace(WindowTo);
        if (hasFrom || hasTo)
        {
            if (ParseTime(WindowFrom) is not TimeSpan from || ParseTime(WindowTo) is not TimeSpan to)
                return (null, string.Format(KntTexts.JobSettingsEdit_AWindowGoesFromATime, name));
            schedule.WindowFrom = from;
            schedule.WindowTo = to;
        }

        var days = (Days ?? new List<DayOfWeek>()).Distinct().ToList();
        if (Enabled && days.Count == 0)
            return (null, string.Format(KntTexts.JobSettingsEdit_ChooseAtLeastOneDay, name));
        schedule.Days = days.Count == Week.Count ? new List<DayOfWeek>() : Week.Where(days.Contains).ToList();

        var settings = new JobSettingsDto { Kind = Kind, Enabled = Enabled, Schedule = schedule, MaxItems = MaxItems, Options = new(Options ?? new()) };
        var error = settings.GetErrorMessage();
        return error == null ? (settings, null) : (null, error.Replace($"{Kind}:", $"{name}:"));
    }

    /// <summary>A time of the day written as H:mm or HH:mm; null if it is not one.</summary>
    public static TimeSpan? ParseTime(string text)
    {
        text = text?.Trim() ?? "";
        return TimeSpan.TryParseExact(text, new[] { @"h\:mm", @"hh\:mm" }, CultureInfo.InvariantCulture, out var time) && time < TimeSpan.FromDays(1)
            ? time
            : null;
    }

    public static string TimeText(TimeSpan? time) => time is TimeSpan t ? $"{(int)t.TotalHours:00}:{t.Minutes:00}" : "";
}
