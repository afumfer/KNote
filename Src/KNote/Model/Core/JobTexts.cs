using System;
using System.Collections.Generic;
using System.Linq;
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

    /// <summary>
    /// Who keeps a job of the repository when another installation holds its lease and, for me (this installation), until when if it is
    /// not renewed (LeaseRules.FreeFor): a Server stopped without releasing it (Stop in Visual Studio) keeps it some minutes.
    /// </summary>
    public static string HeldBy(JobLeaseDto lease, LeaseRules.Holder me = null) =>
        lease == null ? "" :
        (lease.Host == EnumJobHosts.Server ? "The Server keeps this job"
            : $"Another computer keeps this job ({lease.Computer}{(string.IsNullOrEmpty(lease.UserName) ? "" : $", {lease.UserName}")})")
        + (me == null ? "" : $" until {Local(LeaseRules.FreeFor(lease, me)):t}");

    /// <summary>
    /// Who maintains a job of the repository, in a sentence (stage 3a, A8: the notice of the search): «the Server», «this computer» or
    /// «another computer (PC, user)». me: this installation (null: not known, never «this computer»).
    /// </summary>
    public static string Maintainer(JobLeaseDto lease, string myInstallationId) =>
        lease == null ? "" :
        !string.IsNullOrEmpty(myInstallationId) && string.Equals(lease.InstallationId, myInstallationId, StringComparison.OrdinalIgnoreCase)
            ? (lease.Host == EnumJobHosts.Server ? "this Server" : "this computer")
        : lease.Host == EnumJobHosts.Server ? "the Server"
        : $"another computer: {lease.Computer}{(string.IsNullOrEmpty(lease.UserName) ? "" : $", {lease.UserName}")}";

    // A periodic job asked for here («Run now») whose lease nobody holds yet: the engine takes it at its next look (30 s).
    public const string NotHeldHere = "This installation does not keep this job yet: it is tried again in a moment";

    // A job that needs a role of the user of the desktop app (stage 3a, A5): the maintenance of KNote Atlas, Staff and up.
    public const string NeedsStaff = "Needs the role Staff or higher in this repository";

    // The maintenance of the photos and the documents (stage 3a, A6) only uses the repository's recommended LLM: without one, it does not run.
    public const string NoRecommendedLlm = "The repository has no recommended LLM (KNote Atlas › Repository models)";

    // A6: a recommended LLM that does not see images: the maintenance does only the documents that have text.
    public static string NoImages(string model) => $"{model} can't see images: only the documents with text were processed";

    // A job whose model is not configured in this installation (stage 3a, A5): it does not take its lease, another one does it.
    public static string ModelNotHere(string model) =>
        string.IsNullOrWhiteSpace(model) ? "The repository has no embedding model (KNote Atlas › Repository models)"
        : $"The model {model} is not configured on this computer";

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
        JobKinds.IndexMaintenance => "Semantic index maintenance",
        JobKinds.Resources => "Process pending resources",
        JobKinds.ResourcesMaintenance => "Photos and documents",
        JobKinds.RelationsMaintenance => "Suggested relations",
        JobKinds.ScheduledSummaries => "Scheduled summaries",
        JobKinds.KnowledgeMaintenance => "Knowledge base",
        JobKinds.DocumentProcess => "Summaries, extractions and cards",
        JobKinds.AlarmNotices => "Alarm notices",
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

    #region The tab Scheduled (T.3b)

    public const string ScheduledTab = "Scheduled";

    public const string NothingScheduled = "This repository has no scheduled jobs.";

    public const string RunNow = "Run now";

    public const string RunNowHelp = "Runs the job now, without waiting for its schedule (Project manager and up).";

    public const string SettingsButton = "Settings ...";

    public const string SettingsHelp = "The schedule of the jobs of this repository (Admin).";

    public const string SettingsTitle = "Scheduled jobs settings";

    public const string SettingsSaved = "The settings of the scheduled jobs were saved.";

    public const string RunAsked = "Asked for: it is in the panel, tab Now.";

    public const string NotRunHere = "Another installation runs this job: it cannot be run or set from here.";

    public const string ThisComputer = "This computer";

    public const string ThisServer = "This Server";

    public const string TheServer = "The Server";

    public const string AnotherComputer = "Another computer";

    public const string AnotherInstallation = "Another installation";

    public const string NobodyNow = "Nobody now: the first installation that looks takes it";

    public const string ThisComputerTasks = "This computer";

    public const string AutoSave = "Autosave of the notes";

    public const string AlarmsCheck = "Alarms check";

    public const string ThisBrowser = "This browser";

    public const string ThisBrowserHelp =
        "The Web's own task: this browser checks the alarms of the app while KNote is open in it (Staff and up). It is not a job of the Server.";

    public const string Never = "Not yet";

    public const string Off = "Off";

    // «Background work on this computer» (T1, T36).
    public const string BackgroundWork = "Background work on this computer";

    public const string BackgroundWorkHelp =
        "The automatic work of KNote Atlas with the AI (keeping the index up to date...) runs on this computer. What a person asks for always runs.";

    // The help of the editor «Scheduled jobs settings», in labels beside the boxes: an hour suggested inside an empty box looks like data.
    public const string TimeHelp = "HH:mm, 24 hours (for example, 03:00).";

    public const string MinutesHelp = "From 1 to 10,080 minutes (7 days).";

    // The window: only with «every N minutes» (a time of the day says already when it runs).
    public const string WindowHelp = "HH:mm, both or none (for example, from 22:00 to 06:00). Empty: any time.";

    public const string WindowOnlyEveryMinutes = "Only with \"Every N minutes\".";

    /// <summary>A schedule in words: «Every day at 03:00», «Every 5 minutes, 22:00–06:00, Mon, Tue».</summary>
    public static string Schedule(JobSettingsDto settings)
    {
        if (settings == null)
            return "";
        if (!settings.Enabled)
            return Off;
        // A time of the day: without the window of settings saved before it went only with «every N minutes».
        var schedule = (settings.Schedule ?? new JobScheduleDto()).Effective();
        var when = schedule.At is TimeSpan at ? $"Every day at {Time(at)}"
            : schedule.EveryMinutes is int minutes ? Every(minutes)
            : "No schedule";
        var parts = new List<string> { when };
        if (schedule.HasWindow)
            parts.Add($"{Time(schedule.WindowFrom!.Value)}–{Time(schedule.WindowTo!.Value)}");
        var days = (schedule.Days ?? new List<DayOfWeek>()).Distinct().ToList();
        if (days.Count is > 0 and < 7)
            parts.Add(string.Join(", ", days.OrderBy(d => ((int)d + 6) % 7).Select(Day)));
        return string.Join(", ", parts);
    }

    /// <summary>«Every minute», «Every 5 minutes», «Every 2 hours».</summary>
    public static string Every(int minutes) =>
        minutes == 1 ? "Every minute"
        : minutes % 60 == 0 ? (minutes == 60 ? "Every hour" : $"Every {minutes / 60} hours")
        : $"Every {minutes} minutes";

    public static string Day(DayOfWeek day) => day.ToString()[..3];

    /// <summary>The last run, in local time: «04/12/2026 3:00 · Done: 12 copies emptied».</summary>
    public static string LastRun(JobRunDto run)
    {
        if (run == null)
            return Never;
        var message = string.IsNullOrWhiteSpace(run.Message) ? "" : $": {run.Message}";
        return $"{Local(run.Started):g} · {Result(run.Result)}{message}";
    }

    public static string Result(EnumJobRunResult result) => result switch
    {
        EnumJobRunResult.NothingToDo => "Nothing to do",
        EnumJobRunResult.Done => "Done",
        EnumJobRunResult.MoreWork => "Done, more left",
        EnumJobRunResult.Failed => "Failed",
        EnumJobRunResult.Canceled => "Canceled",
        _ => result.ToString()
    };

    /// <summary>The state of a row of Scheduled in this installation: running, queued, waiting (why) or its next run (local time).</summary>
    public static string ScheduledState(JobScheduledDto row)
    {
        if (row == null || !row.RunsHere)
            return "";
        return row.State switch
        {
            EnumJobState.Running => "Running",
            EnumJobState.Ready => "Queued",
            EnumJobState.Waiting => string.IsNullOrWhiteSpace(row.Reason) ? "Waiting" : $"Waiting · {row.Reason}",
            EnumJobState.Scheduled when row.NextDue is DateTime due => $"Next run {Local(due):g}",
            _ => ""
        };
    }

    /// <summary>The schedule of a task of the app (T32): «Every 60 seconds» (or off).</summary>
    public static string AppTaskSchedule(bool activated, int seconds) => !activated ? Off : seconds == 1 ? "Every second" : $"Every {seconds} seconds";

    /// <summary>The last time a task of the app ran (local time, today: only the time).</summary>
    public static string AppTaskLast(DateTime? last, DateTime now) =>
        last is not DateTime at ? Never : at.Date == now.Date ? $"{at:T}" : $"{at:g}";

    public static string Ago(TimeSpan elapsed) =>
        elapsed < TimeSpan.FromMinutes(1) ? "just now"
        : elapsed < TimeSpan.FromHours(1) ? $"{(int)elapsed.TotalMinutes} min ago"
        : $"{(int)elapsed.TotalHours} h ago";

    private static DateTime Local(DateTime utc) => (utc.Kind == DateTimeKind.Local ? utc : DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToLocalTime();

    #endregion

    #region The tab Log (T.3c, T49)

    public const string LogTab = "Log";

    /// <summary>The days the tab Log shows: those of «Repository changes» by default.</summary>
    public const int LogDays = Dto.RepositoryChangesQueryDto.DefaultDays;

    public const string NothingLogged = "No background job did anything in this repository in the last 7 days.";

    public const string LogHelp = "One row for the runs of a day of a job in an installation, by whom asked for them; a failure has its own row. " +
        "The runs with nothing to do are not noted.";

    /// <summary>The header of the tab: how many rows in the last days.</summary>
    public static string LogSummary(int total) => total == 1 ? $"1 row in the last {LogDays} days" : $"{total:N0} rows in the last {LogDays} days";

    /// <summary>Who asked for the runs of a row: a user, or KNote (its schedule, a nudge, the opening of a repository).</summary>
    public static string LogRequestedBy(Dto.KLogDto row) => string.IsNullOrEmpty(row?.UserName) ? ScheduledBy : row.UserName;

    /// <summary>The job of a row: its name as it was noted (EntityTitle), or the name of its kind.</summary>
    public static string LogJob(Dto.KLogDto row) => row == null ? "" : !string.IsNullOrWhiteSpace(row.EntityTitle) ? row.EntityTitle : "Background job";

    /// <summary>Whether the row is of a failure (its own row, T44).</summary>
    public static bool LogFailed(Dto.KLogDto row) => row?.ActionType == nameof(EnumHistoryAction.Failed);

    /// <summary>The message of a check of the Application info alarms that handed over some notices (T51).</summary>
    public static string AlarmNoticesDelivered(int count) => count == 1 ? "1 notice delivered" : $"{count:N0} notices delivered";

    #endregion

    private static string Time(TimeSpan time) => $"{(int)time.TotalHours:00}:{time.Minutes:00}";
}
