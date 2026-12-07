using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Interfaces;

namespace KNote.Service.Jobs;

/// <summary>
/// The maintenance of the semantic index (KNote Atlas, stage 3a, A1-A5): the pending notes of the repository brought up to date by
/// themselves, in the Ai lane, Maintenance (it yields to a person and to the urgent jobs), with a lease (one installation for each
/// repository), periodic, in both apps. Off by default; every 15 minutes, 50 notes in each run; saving a note nudges it for 5 minutes
/// later (MarkStaleAsync → IKntIndexRefresher.Nudge; each save postpones it). Unlike the quick update a search asks for (IndexRefreshJob),
/// it also does the notes with many fragments. It runs only where the repository's embedding model is configured (IKntJobServiceCondition:
/// elsewhere it does not take its lease); the desktop app also needs Staff (its DesktopJobHost.CannotRun). Its work goes through the Staff
/// command MaintainIndexAsync, which checks again that the job is on and its lease is this installation's.
/// </summary>
public sealed class IndexMaintenanceJob : IKntJob, IKntJobServiceCondition
{
    public const string JobKind = JobKinds.IndexMaintenance;

    // A3: the index waits for the editing to end.
    public static readonly TimeSpan NudgeDelay = TimeSpan.FromMinutes(5);

    public static JobSettingsDto Defaults => new()
    {
        Kind = JobKind, Enabled = false, Schedule = new JobScheduleDto { EveryMinutes = 15 },
        MaxItems = SemanticIndexMaintainRequest.DefaultMaxNotes
    };

    public string Kind => JobKind;

    public KntJobTraits Traits { get; } = new(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Maintenance,
        NeedsLease: true, Periodic: true, RunsOn: EnumJobHosts.Both);

    public JobSettingsDto DefaultSettings => Defaults;

    /// <summary>
    /// Who keeps the maintenance of the repository of the service now (A8): its lease, if it is on and the lease is valid; null: there is
    /// no maintenance, and the searches ask for the quick update as always.
    /// </summary>
    public static Task<JobLeaseDto> KeeperAsync(IKntService service) => KntJobsState.KeeperAsync(service, JobKind, Defaults);

    /// <summary>Why this installation cannot maintain the index of the repository now (off, or its lease is not here), or null.</summary>
    public static async Task<string> CannotMaintainAsync(IKntService service)
    {
        var settings = (await KntJobsState.ReadSettingsAsync(service).ConfigureAwait(false)).For(JobKind, Defaults);
        if (!settings.Enabled)
            return JobTexts.TurnedOff;
        var host = service.JobHost;
        var lease = (await KntJobsState.ReadStateAsync(service, JobKind).ConfigureAwait(false)).State.Lease;
        if (host == null || !LeaseRules.IsMine(lease, new LeaseRules.Holder(host.InstallationId, host.Computer, host.Kind, host.UserName)))
            return lease != null ? JobTexts.HeldBy(lease) : JobTexts.NotHeldHere;
        return null;
    }

    /// <summary>A5: the repository's embedding model, resolved by this installation.</summary>
    public async Task<string> CannotRunAsync(IKntService service)
    {
        var resModels = await service.SystemValues.GetRepositoryAiModelsAsync().ConfigureAwait(false);
        var models = resModels.IsValid ? resModels.Entity : null;
        if (models?.GetIndexKey() == null)
            return JobTexts.ModelNotHere(null);
        return service.EmbeddingGenerators?.Find(models.EmbeddingModel) == null ? JobTexts.ModelNotHere(models.EmbeddingModel) : null;
    }

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        var service = context.Service;
        if (service == null)
            return KntJobOutcome.Failed("The repository is no longer open here.");
        if (await CannotMaintainAsync(service).ConfigureAwait(false) is string reason)
            return KntJobOutcome.NothingToDo(reason);

        var maxNotes = context.Settings?.MaxItems ?? SemanticIndexMaintainRequest.DefaultMaxNotes;
        // Yield: stop after the note it is doing (the indexer checks between notes), keeping what is done, and return MoreWork.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.Cancel, context.Yield);
        var result = await service.SemanticSearch.MaintainIndexAsync(new SemanticIndexMaintainRequest
        {
            MaxNotes = maxNotes,
            CancellationToken = stop.Token,
            Progress = new Progress(context)
        }).ConfigureAwait(false);

        var progress = result.Entity;
        if (!result.IsValid)
            return KntJobOutcome.Failed(result.ListErrorMessage.FirstOrDefault() ?? "The semantic index could not be maintained.",
                progress?.NotesDone ?? 0);
        if (progress == null || progress.Phase == EnumSemanticIndexPhase.Completed && progress.NotesDone == 0 && progress.ErrorsCount == 0)
            return KntJobOutcome.NothingToDo(progress?.Message);

        var outcome = KntAtlasOutcomes.Of(progress);
        if (progress.Phase == EnumSemanticIndexPhase.Canceled && !context.Cancel.IsCancellationRequested)
            return outcome with { Result = EnumJobRunResult.MoreWork };
        if (outcome.Result == EnumJobRunResult.Done && progress.NotesDone >= maxNotes)
            return outcome with { Result = EnumJobRunResult.MoreWork };
        return outcome;
    }

    // The progress of the indexer to the engine (the column «Progress» of the panel), in the same thread: IProgress<T> of the BCL would
    // post it to the synchronization context.
    private sealed class Progress : IProgress<SemanticIndexProgressDto>
    {
        private readonly KntJobContext _context;

        public Progress(KntJobContext context) => _context = context;

        public void Report(SemanticIndexProgressDto value)
        {
            if (value == null)
                return;
            var line = AtlasJobProgress.Of(value);
            _context.Report(line.Done, line.Total, line.Text);
        }
    }
}
