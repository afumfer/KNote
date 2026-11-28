using System;
using KNote.Model.Jobs;

namespace KNote.Model;

/// <summary>
/// The words of KNote's background jobs, common to both apps: why a job waits (EnumJobState.Waiting always has its reason, the thing
/// that most helps to understand the engine) and when it is due.
/// </summary>
public static class JobTexts
{
    public const string TurnedOff = "Turned off in this repository";

    public const string OffOnThisComputer = "Off on this computer";

    public const string PersonUsingModel = "Someone is using the model: it goes on after";

    public const string NoSchedule = "It has no valid schedule";

    public static string OutsideWindow(JobScheduleDto schedule) =>
        schedule?.HasWindow == true ? $"Outside its window ({Time(schedule.WindowFrom!.Value)}–{Time(schedule.WindowTo!.Value)})" : "Outside its window";

    /// <summary>Who keeps a job of the repository when another installation holds its lease.</summary>
    public static string HeldBy(JobLeaseDto lease) =>
        lease == null ? "" :
        lease.Host == EnumJobHosts.Server ? "The Server keeps this job"
        : $"Another computer keeps this job ({lease.Computer}{(string.IsNullOrEmpty(lease.UserName) ? "" : $", {lease.UserName}")})";

    public static string Due(DateTime due) => $"Next run {due:g}";

    public static string Queued(int position) => position <= 1 ? "Next in its lane" : $"Queued ({position} in its lane)";

    public static string Lane(EnumJobLane lane) => lane == EnumJobLane.Ai ? "AI" : "Light";

    private static string Time(TimeSpan time) => $"{(int)time.TotalHours:00}:{time.Minutes:00}";
}
