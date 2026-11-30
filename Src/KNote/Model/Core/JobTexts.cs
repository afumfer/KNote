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

    #region The panel «Background jobs» (T.2b: Now)

    public const string PanelTitle = "Background jobs";

    public const string PanelMenu = "Background jobs ...";

    public const string NowTab = "Now";

    public const string NothingNow = "Nothing runs or waits now.";

    public const string CancelJob = "Cancel";

    public const string ScheduledBy = "KNote";

    /// <summary>The indicator of the status bar (ClientWin) and of the header (the Web): nothing without jobs.</summary>
    public static string Indicator(int running) => running <= 0 ? "" : running == 1 ? "1 job running" : $"{running} jobs running";

    public const string IndicatorHelp = "KNote's background jobs: click to see them.";

    /// <summary>The name of a kind of job in the panel.</summary>
    public static string KindName(string kind) => kind switch
    {
        JobKinds.HistoryPurge => "History purge",
        JobKinds.EmailAlarms => "Email alarms",
        JobKinds.DesktopAlarms => "Alarms check",
        JobKinds.SemanticIndex => "Semantic index",
        JobKinds.IndexRefresh => "Semantic index, quick update",
        JobKinds.Resources => "Process pending resources",
        JobKinds.DocumentProcess => "Summary or translation",
        _ => kind
    };

    public static string Priority(EnumJobPriority priority) => priority switch
    {
        EnumJobPriority.Interactive => "Asked for",
        EnumJobPriority.Maintenance => "Maintenance",
        _ => "When idle"
    };

    /// <summary>The state of a job of the panel, with its reason: running (its progress text), queued (its place) or waiting (why).</summary>
    public static string State(JobSnapshotDto job) => job.State switch
    {
        EnumJobState.Running => string.IsNullOrWhiteSpace(job.Text) ? "Running" : $"Running · {job.Text}",
        EnumJobState.Ready => job.QueuePosition is int position ? Queued(position) : "Queued",
        EnumJobState.Waiting => string.IsNullOrWhiteSpace(job.Reason) ? "Waiting" : $"Waiting · {job.Reason}",
        _ => job.State.ToString()
    };

    public static string Progress(JobSnapshotDto job) => job.Total > 0 ? $"{job.Done:N0} of {job.Total:N0}" : job.Done > 0 ? $"{job.Done:N0}" : "";

    /// <summary>Who asked for it: a user, or KNote (its schedule, the opening of a repository).</summary>
    public static string RequestedBy(JobSnapshotDto job) => job.Automatic || string.IsNullOrEmpty(job.RequestedBy) ? ScheduledBy : job.RequestedBy;

    #endregion

    private static string Time(TimeSpan time) => $"{(int)time.TotalHours:00}:{time.Minutes:00}";
}
