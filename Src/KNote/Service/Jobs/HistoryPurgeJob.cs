using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Resources;

namespace KNote.Service.Jobs;

/// <summary>
/// The purge of the history (KNote's first background job, C1): every day at 03:00 and when a repository is opened, in the light lane and
/// in both apps. Its daily run has a lease (T21): with a Server and a desktop app on the same database, only one purges at its time, and
/// the tab Scheduled says which; the run when a repository is opened has none (it is cheap and idempotent). It empties the trash (the versions of the notes deleted DeletedNotesDays ago, as it was
/// done when opening a repository), applies the retention to every note with old copies (until now only to a note that changed again)
/// and deletes the rows of the background jobs older than JobLogDays (T50). The rows of the notes stay; only their copies are emptied.
/// The notes that lost copies are the notes it touched (T46).
/// </summary>
public sealed class HistoryPurgeJob : IKntJob
{
    public const string JobKind = JobKinds.HistoryPurge;

    public string Kind => JobKind;

    public KntJobTraits Traits { get; } = new(EnumJobScope.Repository, EnumJobLane.Light, EnumJobPriority.Maintenance,
        NeedsLease: true, Periodic: true, RunsOn: EnumJobHosts.Both, RunOnOpen: true);

    public JobSettingsDto DefaultSettings { get; } = new() { Schedule = new JobScheduleDto { At = TimeSpan.FromHours(3) } };

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        var service = context.Service;
        if (service == null)
            return KntJobOutcome.Failed(ServiceTexts.HistoryPurgeJob_TheRepositoryIsNoLongerOpen);
        var touched = new List<Guid>();
        context.Report(0, 3, ServiceTexts.HistoryPurgeJob_EmptyingTheDeletedNotes);
        var trash = await KntHistory.PurgeDeletedNotesAsync(service, touched).ConfigureAwait(false);
        context.Report(1, 3, ServiceTexts.HistoryPurgeJob_ApplyingTheRetention);
        var (notes, copies) = await KntHistory.ApplyRetentionToAllAsync(service, context.Cancel, touched).ConfigureAwait(false);
        context.Report(2, 3, ServiceTexts.HistoryPurgeJob_DeletingTheOldRowsOfThe);
        var retention = await KntHistory.RetentionAsync(service).ConfigureAwait(false);
        var jobRows = await KntHistory.PurgeJobRowsAsync(service, retention, DateTime.Now).ConfigureAwait(false);
        context.Report(3, 3, null);

        if (trash == 0 && copies == 0 && jobRows == 0)
            return KntJobOutcome.NothingToDo();
        return new KntJobOutcome(EnumJobRunResult.Done, Message(trash, notes, copies, jobRows), trash + copies + jobRows, Notes: touched);
    }

    public static string Message(int trash, int notes, int copies, int jobRows = 0)
    {
        var parts = new List<string>();
        if (copies > 0)
            parts.Add(copies == 1 ? ServiceTexts.HistoryPurge_EmptiedOneCopy
                : notes == 1 ? string.Format(ServiceTexts.HistoryPurge_EmptiedCopiesOfOneNote, copies)
                : string.Format(ServiceTexts.HistoryPurge_EmptiedCopiesOfNotes, copies, notes));
        if (trash > 0)
            parts.Add(trash == 1 ? ServiceTexts.HistoryPurge_OneDeletedNoteEmptied : string.Format(ServiceTexts.HistoryPurge_DeletedNotesEmptied, trash));
        if (jobRows > 0)
            parts.Add(jobRows == 1 ? ServiceTexts.HistoryPurge_OneJobRowRemoved : string.Format(ServiceTexts.HistoryPurge_JobRowsRemoved, jobRows));
        return string.Join(" · ", parts);
    }
}
