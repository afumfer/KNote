using System;

namespace KNote.Model.Jobs;

// KNote's background jobs (the job engine, Service/Jobs/KntJobEngine): everything KNote does on its own goes through one engine,
// common to the Server and the desktop app. These are its words; the rules are in Model/Core (JobScheduler, JobScheduleRules,
// LeaseRules, JobTexts).

/// <summary>The kinds of the background jobs of KNote, the same in both apps (the key of their settings and their state).</summary>
public static class JobKinds
{
    public const string HistoryPurge = "HistoryPurge";
    public const string EmailAlarms = "EmailAlarms";
    public const string DesktopAlarms = "DesktopAlarms";
    public const string SemanticIndex = "SemanticIndex";
    // The quick update of the semantic index that a search asks for (J6, T5): the search never indexes inside the request.
    public const string IndexRefresh = "IndexRefresh";
    // The semantic index kept up to date by itself (KNote Atlas, stage 3a, A1): periodic, with a nudge when a note changes, with a lease.
    public const string IndexMaintenance = "IndexMaintenance";
    // The photos and the documents of the repository processed by themselves (KNote Atlas, stage 3a, A1): periodic, at night, with a lease.
    public const string ResourcesMaintenance = "ResourcesMaintenance";
    // The suggested relations of the notes (KNote Atlas, stage 3b, B6): @Mentions and @Similar, periodic, nudged when a note changes, with a lease.
    public const string RelationsMaintenance = "RelationsMaintenance";
    // The scheduled summaries (KNote Atlas, stage 3b, B17): periodic, every 15 minutes, with a lease; one due summary in each run.
    public const string ScheduledSummaries = "ScheduledSummaries";
    // The cards of the knowledge base kept up to date by themselves (KNote Atlas, stage 5, K14): periodic, at night, with a lease; 3 cards in each run.
    public const string KnowledgeMaintenance = "KnowledgeMaintenance";
    public const string Resources = "Resources";
    public const string DocumentProcess = "DocumentProcess";
    // Not a job of the engine: the Application info notices a user received (T51). Its runs go to the history as the jobs' do.
    public const string AlarmNotices = "AlarmNotices";
}

/// <summary>Whose a job is: one for each repository, or one for the installation (the alarms of the desktop app).</summary>
public enum EnumJobScope
{
    Repository,
    Installation
}

/// <summary>
/// The two tables of work of an installation (J4): the AI one, for the long work with a model (the index, the photos, the summaries),
/// and the light one (the alarms, the purge of the history). Each one runs one job at a time (configurable) and both run at once.
/// </summary>
public enum EnumJobLane
{
    Ai,
    Light
}

/// <summary>
/// How urgent a job is (J5), the most urgent first: a person asked for it and waits; keeping things up to date; what can wait. In a
/// lane, a Maintenance or Idle job yields its place (after its unit of work) to a more urgent one; an Interactive one never yields.
/// </summary>
public enum EnumJobPriority
{
    Interactive = 0,
    Maintenance = 1,
    Idle = 2
}

/// <summary>Where a job is: Scheduled (not due yet), Ready (queued), Running, Waiting (it cannot run now, always with its reason), and how it ended.</summary>
public enum EnumJobState
{
    Scheduled,
    Ready,
    Running,
    Waiting,
    Completed,
    Failed,
    Canceled
}

/// <summary>How a run ended: nothing to do, done, more work left (it yielded or reached its limit: back to the queue), failed or canceled.</summary>
public enum EnumJobRunResult
{
    NothingToDo,
    Done,
    MoreWork,
    Failed,
    Canceled
}

/// <summary>The kinds of host of the engine: where a job runs (KntJobTraits.RunsOn) and who holds a lease (JobLeaseDto.Host).</summary>
[Flags]
public enum EnumJobHosts
{
    None = 0,
    Server = 1,
    Desktop = 2,
    Both = Server | Desktop
}
