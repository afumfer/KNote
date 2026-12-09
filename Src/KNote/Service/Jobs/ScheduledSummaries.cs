using System;
using System.Threading.Tasks;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.Service.Jobs;

/// <summary>
/// The scheduled summaries (KNote Atlas, stage 3b, B17): what the Service knows of the job, whose run is in KNote.Ai
/// (ScheduledSummariesJob, it needs a chat model). The Ai lane, Maintenance (a summary does not yield halfway: a person's work waits for
/// it, and the manual advises to schedule them at night), with a lease, periodic, in both apps; on by default (creating a schedule is
/// already a person's decision; without schedules it does nothing and writes nothing), every 15 minutes. Its Staff commands
/// (TakeScheduledSummaryAsync, SaveScheduledSummaryRunAsync) only work with the job on and its lease in this installation.
/// </summary>
public static class ScheduledSummaries
{
    public const string JobKind = JobKinds.ScheduledSummaries;

    public const int EveryMinutes = 15;

    public static JobSettingsDto Defaults => new()
    {
        Kind = JobKind, Enabled = true, Schedule = new JobScheduleDto { EveryMinutes = EveryMinutes }
    };

    public static KntJobTraits Traits { get; } = new(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Maintenance,
        NeedsLease: true, Periodic: true, RunsOn: EnumJobHosts.Both);

    /// <summary>Why this installation cannot make the scheduled summaries of the repository now (off, or its lease is not here), or null.</summary>
    public static Task<string> CannotMaintainAsync(IKntService service) => KntJobsState.CannotMaintainAsync(service, JobKind, Defaults);
}
