using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Jobs;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The words of KNote's background jobs, common to both apps: why a job waits (EnumJobState.Waiting always has its reason, the thing
/// that most helps to understand the engine) and when it is due.
/// </summary>
public static class JobTexts
{
    public static string TurnedOff => KntTexts.Job_TurnedOffInThisRepository;

    public static string OffOnThisComputer => KntTexts.Job_OffOnThisComputer;

    public static string PersonUsingModel => KntTexts.Job_SomeoneIsUsingTheModelIt;

    public static string NoSchedule => KntTexts.Job_ItHasNoValidSchedule;

    public static string OutsideWindow(JobScheduleDto schedule) =>
        schedule?.HasWindow == true ? string.Format(KntTexts.Job_OutsideItsWindow, Time(schedule.WindowFrom!.Value), Time(schedule.WindowTo!.Value)) : KntTexts.Job_OutsideItsWindow2;

    /// <summary>
    /// Who keeps a job of the repository when another installation holds its lease and, for me (this installation), until when if it is
    /// not renewed (LeaseRules.FreeFor): a Server stopped without releasing it (Stop in Visual Studio) keeps it some minutes.
    /// </summary>
    public static string HeldBy(JobLeaseDto lease, LeaseRules.Holder me = null) =>
        lease == null ? "" :
        (lease.Host == EnumJobHosts.Server ? KntTexts.Job_TheServerKeepsThisJob
            : string.Format(KntTexts.Job_AnotherComputerKeepsThisJob, Who(lease)))
        + (me == null ? "" : string.Format(KntTexts.Job_Until, Local(LeaseRules.FreeFor(lease, me))));

    /// <summary>
    /// Who maintains a job of the repository, in a sentence (stage 3a, A8: the notice of the search): «the Server», «this computer» or
    /// «another computer (PC, user)». me: this installation (null: not known, never «this computer»).
    /// </summary>
    public static string Maintainer(JobLeaseDto lease, string myInstallationId) =>
        lease == null ? "" :
        !string.IsNullOrEmpty(myInstallationId) && string.Equals(lease.InstallationId, myInstallationId, StringComparison.OrdinalIgnoreCase)
            ? (lease.Host == EnumJobHosts.Server ? KntTexts.Job_ThisServer : KntTexts.Job_ThisComputer)
        : lease.Host == EnumJobHosts.Server ? KntTexts.Job_TheServer
        : string.Format(KntTexts.Job_AnotherComputer, Who(lease));

    // The computer of a lease and, if known, its user: «PC, user».
    private static string Who(JobLeaseDto lease) => string.IsNullOrEmpty(lease.UserName) ? lease.Computer : $"{lease.Computer}, {lease.UserName}";

    // A periodic job asked for here («Run now») whose lease nobody holds yet: the engine takes it at its next look (30 s).
    public static string NotHeldHere => KntTexts.Job_ThisInstallationDoesNotKeepThis;

    // A job that needs a role of the user of the desktop app (stage 3a, A5): the maintenance of KNote Atlas, Staff and up.
    public static string NeedsStaff => KntTexts.Job_NeedsTheRoleStaffOrHigher;

    // The maintenance of the photos and the documents (stage 3a, A6) only uses the repository's recommended LLM: without one, it does not run.
    public static string NoRecommendedLlm => KntTexts.Job_TheRepositoryHasNoRecommendedLLM;

    // A6: a recommended LLM that does not see images: the maintenance does only the documents that have text.
    public static string NoImages(string model) => string.Format(KntTexts.Job_CanTSeeImagesOnlyThe, model);

    // A job whose model is not configured in this installation (stage 3a, A5): it does not take its lease, another one does it.
    public static string ModelNotHere(string model) =>
        string.IsNullOrWhiteSpace(model) ? KntTexts.Job_TheRepositoryHasNoEmbeddingModel
        : string.Format(KntTexts.Job_TheModelIsNotConfiguredOn, model);

    public static string Due(DateTime due) => string.Format(KntTexts.Job_NextRun, due);

    public static string Queued(int position) => position <= 1 ? KntTexts.Job_NextInItsLane : string.Format(KntTexts.Job_QueuedInItsLane, position);

    public static string Lane(EnumJobLane lane) => lane == EnumJobLane.Ai ? "AI" : KntTexts.Job_Light;

    #region The panel «Background jobs» (T.2b: Now)

    public static string PanelTitle => KntTexts.Job_BackgroundJobs;

    public static string PanelMenu => KntTexts.Job_BackgroundJobs2;

    public static string NowTab => KntTexts.Job_Now;

    public static string NothingNow => KntTexts.Job_NothingRunsOrWaitsNow;

    public static string CancelJob => KntTexts.Job_Cancel;

    public const string ScheduledBy = "KNote";

    /// <summary>The indicator of the status bar (ClientWin) and of the header (the Web): nothing without jobs.</summary>
    public static string Indicator(int running) => running <= 0 ? "" : running == 1 ? KntTexts.Job_1JobRunning : string.Format(KntTexts.Job_JobsRunning, running);

    public static string IndicatorHelp => KntTexts.Job_KNoteSBackgroundJobsClickTo;

    /// <summary>The name of a kind of job in the panel.</summary>
    public static string KindName(string kind) => kind switch
    {
        JobKinds.HistoryPurge => KntTexts.Job_HistoryPurge,
        JobKinds.EmailAlarms => KntTexts.Job_EmailAlarms,
        JobKinds.DesktopAlarms => KntTexts.Job_AlarmsCheck,
        JobKinds.SemanticIndex => KntTexts.Job_SemanticIndex,
        JobKinds.IndexRefresh => KntTexts.Job_SemanticIndexQuickUpdate,
        JobKinds.IndexMaintenance => KntTexts.Job_SemanticIndexMaintenance,
        JobKinds.Resources => KntTexts.Job_ProcessPendingResources,
        JobKinds.ResourcesMaintenance => KntTexts.Job_PhotosAndDocuments,
        JobKinds.RelationsMaintenance => KntTexts.Job_SuggestedRelations,
        JobKinds.ScheduledSummaries => KntTexts.Job_ScheduledSummaries,
        JobKinds.KnowledgeMaintenance => KntTexts.Job_KnowledgeBase,
        JobKinds.DocumentProcess => KntTexts.Job_SummariesExtractionsAndCards,
        JobKinds.AlarmNotices => KntTexts.Job_AlarmNotices,
        _ => kind
    };

    public static string Priority(EnumJobPriority priority) => priority switch
    {
        EnumJobPriority.Interactive => KntTexts.Job_AskedFor,
        EnumJobPriority.Maintenance => KntTexts.Job_Maintenance,
        _ => KntTexts.Job_WhenIdle
    };

    /// <summary>The state of a job of the panel, with its reason: running (its progress text), queued (its place) or waiting (why).</summary>
    public static string State(JobSnapshotDto job) => job.State switch
    {
        EnumJobState.Running => string.IsNullOrWhiteSpace(job.Text) ? KntTexts.Job_Running : string.Format(KntTexts.Job_Running2, job.Text),
        EnumJobState.Ready => job.QueuePosition is int position ? Queued(position) : KntTexts.Job_Queued,
        EnumJobState.Waiting => string.IsNullOrWhiteSpace(job.Reason) ? KntTexts.Job_Waiting : string.Format(KntTexts.Job_Waiting2, job.Reason),
        _ => job.State.ToString()
    };

    public static string Progress(JobSnapshotDto job) => job.Total > 0 ? string.Format(KntTexts.Job_Of, job.Done, job.Total) : job.Done > 0 ? $"{job.Done:N0}" : "";

    /// <summary>Who asked for it: a user, or KNote (its schedule, the opening of a repository).</summary>
    public static string RequestedBy(JobSnapshotDto job) => job.Automatic || string.IsNullOrEmpty(job.RequestedBy) ? ScheduledBy : job.RequestedBy;

    #endregion

    #region The tab Scheduled (T.3b)

    public static string ScheduledTab => KntTexts.Job_Scheduled;

    public static string NothingScheduled => KntTexts.Job_ThisRepositoryHasNoScheduledJobs;

    public static string RunNow => KntTexts.Job_RunNow;

    public static string RunNowHelp => KntTexts.Job_RunsTheJobNowWithoutWaiting;

    public static string SettingsButton => KntTexts.Job_Settings;

    public static string SettingsHelp => KntTexts.Job_TheScheduleOfTheJobsOf;

    public static string SettingsTitle => KntTexts.Job_ScheduledJobsSettings;

    public static string SettingsSaved => KntTexts.Job_TheSettingsOfTheScheduledJobs;

    public static string RunAsked => KntTexts.Job_AskedForItIsInThe;

    public static string NotRunHere => KntTexts.Job_AnotherInstallationRunsThisJobIt;

    public static string ThisComputer => KntTexts.Job_ThisComputer2;

    public static string ThisServer => KntTexts.Job_ThisServer2;

    public static string TheServer => KntTexts.Job_TheServer2;

    public static string AnotherComputer => KntTexts.Job_AnotherComputer2;

    public static string AnotherInstallation => KntTexts.Job_AnotherInstallation;

    public static string NobodyNow => KntTexts.Job_NobodyNowTheFirstInstallationThat;

    public static string ThisComputerTasks => KntTexts.Job_ThisComputer2;

    public static string AutoSave => KntTexts.Job_AutosaveOfTheNotes;

    public static string AlarmsCheck => KntTexts.Job_AlarmsCheck;

    public static string ThisBrowser => KntTexts.Job_ThisBrowser;

    public static string ThisBrowserHelp => KntTexts.Job_TheWebSOwnTaskThis;

    public static string Never => KntTexts.Job_NotYet;

    public static string Off => KntTexts.Job_Off;

    // «Background work on this computer» (T1, T36).
    public static string BackgroundWork => KntTexts.Job_BackgroundWorkOnThisComputer;

    public static string BackgroundWorkHelp => KntTexts.Job_TheAutomaticWorkOfKNoteAtlas;

    // The help of the editor «Scheduled jobs settings», in labels beside the boxes: an hour suggested inside an empty box looks like data.
    public static string TimeHelp => KntTexts.Job_HHMm24HoursForExample;

    public static string MinutesHelp => KntTexts.Job_From1To10080Minutes;

    // The window: only with «every N minutes» (a time of the day says already when it runs).
    public static string WindowHelp => KntTexts.Job_HHMmBothOrNoneFor;

    public static string WindowOnlyEveryMinutes => KntTexts.Job_OnlyWithEveryNMinutes;

    /// <summary>A schedule in words: «Every day at 03:00», «Every 5 minutes, 22:00–06:00, Mon, Tue».</summary>
    public static string Schedule(JobSettingsDto settings)
    {
        if (settings == null)
            return "";
        if (!settings.Enabled)
            return Off;
        // A time of the day: without the window of settings saved before it went only with «every N minutes».
        var schedule = (settings.Schedule ?? new JobScheduleDto()).Effective();
        var when = schedule.At is TimeSpan at ? string.Format(KntTexts.Job_EveryDayAt, Time(at))
            : schedule.EveryMinutes is int minutes ? Every(minutes)
            : KntTexts.Job_NoSchedule;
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
        minutes == 1 ? KntTexts.Job_EveryMinute
        : minutes % 60 == 0 ? (minutes == 60 ? KntTexts.Job_EveryHour : string.Format(KntTexts.Job_EveryHours, minutes / 60))
        : string.Format(KntTexts.Job_EveryMinutes, minutes);

    public static string Day(DayOfWeek day) => System.Globalization.CultureInfo.CurrentUICulture.DateTimeFormat.GetAbbreviatedDayName(day);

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
        EnumJobRunResult.NothingToDo => KntTexts.Job_NothingToDo,
        EnumJobRunResult.Done => KntTexts.Job_Done,
        EnumJobRunResult.MoreWork => KntTexts.Job_DoneMoreLeft,
        EnumJobRunResult.Failed => KntTexts.Job_Failed,
        EnumJobRunResult.Canceled => KntTexts.Job_Canceled,
        _ => result.ToString()
    };

    /// <summary>The state of a row of Scheduled in this installation: running, queued, waiting (why) or its next run (local time).</summary>
    public static string ScheduledState(JobScheduledDto row)
    {
        if (row == null || !row.RunsHere)
            return "";
        return row.State switch
        {
            EnumJobState.Running => KntTexts.Job_Running,
            EnumJobState.Ready => KntTexts.Job_Queued,
            EnumJobState.Waiting => string.IsNullOrWhiteSpace(row.Reason) ? KntTexts.Job_Waiting : string.Format(KntTexts.Job_Waiting2, row.Reason),
            EnumJobState.Scheduled when row.NextDue is DateTime due => string.Format(KntTexts.Job_NextRun, Local(due)),
            _ => ""
        };
    }

    /// <summary>The schedule of a task of the app (T32): «Every 60 seconds» (or off).</summary>
    public static string AppTaskSchedule(bool activated, int seconds) => !activated ? Off : seconds == 1 ? KntTexts.Job_EverySecond : string.Format(KntTexts.Job_EverySeconds, seconds);

    /// <summary>The last time a task of the app ran (local time, today: only the time).</summary>
    public static string AppTaskLast(DateTime? last, DateTime now) =>
        last is not DateTime at ? Never : at.Date == now.Date ? $"{at:T}" : $"{at:g}";

    public static string Ago(TimeSpan elapsed) =>
        elapsed < TimeSpan.FromMinutes(1) ? KntTexts.Job_JustNow
        : elapsed < TimeSpan.FromHours(1) ? string.Format(KntTexts.Job_MinAgo, (int)elapsed.TotalMinutes)
        : string.Format(KntTexts.Job_HAgo, (int)elapsed.TotalHours);

    private static DateTime Local(DateTime utc) => (utc.Kind == DateTimeKind.Local ? utc : DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToLocalTime();

    #endregion

    #region The tab Log (T.3c, T49)

    public static string LogTab => KntTexts.Job_Log;

    /// <summary>The days the tab Log shows: those of «Repository changes» by default.</summary>
    public const int LogDays = Dto.RepositoryChangesQueryDto.DefaultDays;

    public static string NothingLogged => KntTexts.Job_NoBackgroundJobDidAnythingIn;

    public static string LogHelp => KntTexts.Job_OneRowForTheRunsOf;

    /// <summary>The header of the tab: how many rows in the last days.</summary>
    public static string LogSummary(int total) => total == 1 ? string.Format(KntTexts.Job_1RowInTheLastDays, LogDays) : string.Format(KntTexts.Job_RowsInTheLastDays, total, LogDays);

    /// <summary>Who asked for the runs of a row: a user, or KNote (its schedule, a nudge, the opening of a repository).</summary>
    public static string LogRequestedBy(Dto.KLogDto row) => string.IsNullOrEmpty(row?.UserName) ? ScheduledBy : row.UserName;

    /// <summary>The job of a row: its name as it was noted (EntityTitle), or the name of its kind.</summary>
    public static string LogJob(Dto.KLogDto row) => row == null ? "" : !string.IsNullOrWhiteSpace(row.EntityTitle) ? row.EntityTitle : KntTexts.Job_BackgroundJob;

    /// <summary>Whether the row is of a failure (its own row, T44).</summary>
    public static bool LogFailed(Dto.KLogDto row) => row?.ActionType == nameof(EnumHistoryAction.Failed);

    /// <summary>The message of a check of the Application info alarms that handed over some notices (T51).</summary>
    public static string AlarmNoticesDelivered(int count) => count == 1 ? KntTexts.Job_1NoticeDelivered : string.Format(KntTexts.Job_NoticesDelivered, count);

    #endregion

    private static string Time(TimeSpan time) => $"{(int)time.TotalHours:00}:{time.Minutes:00}";
}
