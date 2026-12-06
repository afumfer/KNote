using System;
using System.Threading.Tasks;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.Service.Jobs;

/// <summary>
/// The purge of the history (KNote's first background job, C1): every day at 03:00 and when a repository is opened, in the light lane and
/// in both apps. Its daily run has a lease (T21): with a Server and a desktop app on the same database, only one purges at its time, and
/// the tab Scheduled says which; the run when a repository is opened has none (it is cheap and idempotent). It empties the trash (the versions of the notes deleted DeletedNotesDays ago, as it was
/// done when opening a repository) and applies the retention to every note with old copies (until now only to a note that changed again).
/// The rows stay; only their copies are emptied.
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
            return KntJobOutcome.Failed("The repository is no longer open here.");
        context.Report(0, 2, "Emptying the deleted notes");
        var trash = await KntHistory.PurgeDeletedNotesAsync(service).ConfigureAwait(false);
        context.Report(1, 2, "Applying the retention");
        var (notes, copies) = await KntHistory.ApplyRetentionToAllAsync(service, context.Cancel).ConfigureAwait(false);
        context.Report(2, 2, null);

        if (trash == 0 && copies == 0)
            return KntJobOutcome.NothingToDo();
        return KntJobOutcome.Done(trash + copies, Message(trash, notes, copies));
    }

    public static string Message(int trash, int notes, int copies)
    {
        var parts = new System.Collections.Generic.List<string>();
        if (copies > 0)
            parts.Add($"Emptied {copies} {(copies == 1 ? "copy" : "copies")} of {notes} {(notes == 1 ? "note" : "notes")}");
        if (trash > 0)
            parts.Add($"{trash} deleted {(trash == 1 ? "note" : "notes")} emptied");
        return string.Join(" · ", parts);
    }
}
