using System.Linq;
using System.Threading.Tasks;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.Resources;

namespace KNote.Service.Jobs;

/// <summary>
/// The quick update of the semantic index that a search asks for (KNote's background jobs, J6, T5): the one of always (up to 50 notes or
/// about 10 seconds, the notes with more than 64 fragments to calculate left for the full indexing), now in the background, so the search
/// does not wait for it. The Ai lane, Interactive (a person asked for it, by searching), one at most for each repository queued or running
/// (asking again gives the one there is), in both apps. Its service is the one the host gives for the user who searched (Guest is enough).
/// </summary>
public sealed class IndexRefreshJob : IKntJob
{
    public const string JobKind = JobKinds.IndexRefresh;

    public string Kind => JobKind;

    public KntJobTraits Traits { get; } = new(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Interactive,
        NeedsLease: false, Periodic: false, RunsOn: EnumJobHosts.Both);

    public JobSettingsDto DefaultSettings { get; } = new();

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        var service = context.Service;
        if (service == null)
            return KntJobOutcome.Failed(ServiceTexts.HistoryPurgeJob_TheRepositoryIsNoLongerOpen);
        context.Report(0, 0, ServiceTexts.IndexRefreshJob_BringingThePendingNotesUpTo);
        var result = await service.SemanticSearch.RefreshPendingAsync(new SemanticIndexRefreshRequest { CancellationToken = context.Cancel })
            .ConfigureAwait(false);
        if (!result.IsValid)
            return KntJobOutcome.Failed(result.ListErrorMessage.FirstOrDefault() ?? ServiceTexts.IndexRefreshJob_TheSemanticIndexCouldNotBe);

        var progress = result.Entity;
        if (progress == null || (progress.NotesDone == 0 && progress.ErrorsCount == 0))
            return KntJobOutcome.NothingToDo();
        return KntJobOutcome.Done(progress.NotesDone, Message(progress.NotesDone, progress.ErrorsCount));
    }

    public static string Message(int notes, int errors) =>
        (notes == 1 ? ServiceTexts.IndexRefresh_OneNoteUpToDate : string.Format(ServiceTexts.IndexRefresh_NotesUpToDate, notes))
        + (errors > 0 ? " · " + string.Format(ServiceTexts.Outcome_Failed, errors) : "");
}
