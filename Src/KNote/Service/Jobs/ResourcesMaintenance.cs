using System;
using System.Threading.Tasks;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.Service.Jobs;

/// <summary>
/// The maintenance of the photos and the documents (KNote Atlas, stage 3a, A1, A2, A4, A6): what the Service knows of the job, whose
/// run is in KNote.Ai (ResourcesMaintenanceJob, it needs a chat model). The Ai lane, Idle (it yields to everything else), with a lease,
/// periodic, in both apps; off by default, every 30 minutes between 01:00 and 06:00, 20 resources in each run. Its Staff commands
/// (PrepareResourcesMaintenanceAsync, SaveResourcesMaintenanceRunAsync) only work with the job on and its lease in this installation.
/// </summary>
public static class ResourcesMaintenance
{
    public const string JobKind = JobKinds.ResourcesMaintenance;

    public const int DefaultMaxItems = 20;

    public static JobSettingsDto Defaults => new()
    {
        Kind = JobKind, Enabled = false,
        Schedule = new JobScheduleDto { EveryMinutes = 30, WindowFrom = TimeSpan.FromHours(1), WindowTo = TimeSpan.FromHours(6) },
        MaxItems = DefaultMaxItems
    };

    public static KntJobTraits Traits { get; } = new(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Idle,
        NeedsLease: true, Periodic: true, RunsOn: EnumJobHosts.Both);

    /// <summary>Why this installation cannot process the resources of the repository now (off, or its lease is not here), or null.</summary>
    public static Task<string> CannotMaintainAsync(IKntService service) => KntJobsState.CannotMaintainAsync(service, JobKind, Defaults);
}
