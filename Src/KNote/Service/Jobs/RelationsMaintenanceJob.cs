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
using KNote.Service.Resources;

namespace KNote.Service.Jobs;

/// <summary>
/// The suggested relations (KNote Atlas, stage 3b, B6, B7, B24): the @Mentions and @Similar of the notes changed and of the next ones of the
/// rotation calculated again, in the Ai lane (behind the index, yielding to a person and to the urgent jobs), Maintenance, with a lease (one
/// installation for each repository), periodic, in both apps. Off by default; every 15 minutes, 100 notes in each run, 25 of them of the
/// rotation; saving a note nudges it for 6 minutes later (IKntIndexRefresher.Nudge, behind the index's 5). It needs no model: it reads the
/// vectors kept (without an index, only the mentions); the desktop app needs Staff (its DesktopJobHost.CannotRun). Its work goes through the
/// Staff command Relations.MaintainAsync, which checks again that the job is on and its lease is this installation's.
/// </summary>
public sealed class RelationsMaintenanceJob : IKntJob
{
    public const string JobKind = JobKinds.RelationsMaintenance;

    // B24: after the index (IndexMaintenanceJob.NudgeDelay), to find the note indexed again.
    public static readonly TimeSpan NudgeDelay = TimeSpan.FromMinutes(6);

    public static JobSettingsDto Defaults => new()
    {
        Kind = JobKind, Enabled = false, Schedule = new JobScheduleDto { EveryMinutes = 15 },
        MaxItems = RelationSuggestionRules.DefaultMaxNotes
    };

    public string Kind => JobKind;

    public KntJobTraits Traits { get; } = new(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Maintenance,
        NeedsLease: true, Periodic: true, RunsOn: EnumJobHosts.Both);

    public JobSettingsDto DefaultSettings => Defaults;

    /// <summary>Why this installation cannot keep the suggested relations of the repository now (off, or its lease is not here), or null.</summary>
    public static Task<string> CannotMaintainAsync(IKntService service) => KntJobsState.CannotMaintainAsync(service, JobKind, Defaults);

    /// <summary>B9: whether the job is on in the repository (its settings, or its defaults), whoever keeps it.</summary>
    public static async Task<bool> IsOnAsync(IKntService service) =>
        (await KntJobsState.ReadSettingsAsync(service).ConfigureAwait(false)).For(JobKind, Defaults).Enabled;

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        var service = context.Service;
        if (service == null)
            return KntJobOutcome.Failed(ServiceTexts.HistoryPurgeJob_TheRepositoryIsNoLongerOpen);
        if (await CannotMaintainAsync(service).ConfigureAwait(false) is string reason)
            return KntJobOutcome.NothingToDo(reason);

        // Yield: stop after the note it is doing, keeping what is done, and return MoreWork.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.Cancel, context.Yield);
        var result = await service.Relations.MaintainAsync(new RelationsMaintainRequest
        {
            MaxNotes = context.Settings?.MaxItems ?? RelationSuggestionRules.DefaultMaxNotes,
            CancellationToken = stop.Token,
            Progress = new Progress(context)
        }).ConfigureAwait(false);

        var progress = result.Entity;
        if (!result.IsValid)
            return KntJobOutcome.Failed(result.ListErrorMessage.FirstOrDefault() ?? ServiceTexts.RelationsMaintenanceJob_TheSuggestedRelationsCouldNotBe,
                progress?.NotesDone ?? 0);
        return Outcome(progress, context.Cancel.IsCancellationRequested);
    }

    /// <summary>B14: its row of the log, with the counts and without the notes (as the index).</summary>
    public static KntJobOutcome Outcome(RelationsProgressDto progress, bool canceled)
    {
        // A run that changed nothing (the rotation going through notes as they were) is not a row of the log.
        if (progress == null || progress.Finished && progress.Errors == 0 && !progress.IndexChanged && progress.MentionsAdded + progress.MentionsRemoved
            + progress.SimilarAdded + progress.SimilarRemoved == 0)
            return KntJobOutcome.NothingToDo(progress?.Message);
        if (progress.Errors > 0 && progress.Errors >= progress.NotesDone)
            return new KntJobOutcome(EnumJobRunResult.Failed, progress.Message, progress.NotesDone - progress.Errors, progress.Errors);
        var result = canceled ? EnumJobRunResult.Canceled : progress.Finished ? EnumJobRunResult.Done : EnumJobRunResult.MoreWork;
        return new KntJobOutcome(result, progress.Message, progress.NotesDone - progress.Errors, progress.Errors);
    }

    // The progress of the run to the engine (the column «Progress» of the panel), in the same thread.
    private sealed class Progress : IProgress<RelationsProgressDto>
    {
        private readonly KntJobContext _context;

        public Progress(KntJobContext context) => _context = context;

        public void Report(RelationsProgressDto value)
        {
            if (value != null)
                _context.Report(value.NotesDone, value.NotesTotal, RelationSuggestionRules.Line(value));
        }
    }
}
