using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

/// <summary>The summaries of KNote Atlas (stage 2, api/summaries): for now, of a long document of a note (CU-43), and its translations.</summary>
public interface ISummaryWebApiService
{
    Task<Result<DocumentProcessEstimateDto>> EstimateDocumentAsync(DocumentProcessRequestDto request, CancellationToken cancellationToken = default,
        bool notifyErrors = true);
    Task<Result<DocumentProcessProgressDto>> SummarizeDocumentAsync(DocumentProcessRequestDto request, CancellationToken cancellationToken = default);
    // The user's runs in the repository of the session (T.3a, T29): running, queued and the last finished ones, the newest first. Without
    // notifying errors: it is read at each change of the jobs hub.
    Task<Result<List<DocumentProcessProgressDto>>> GetDocumentRunsAsync(CancellationToken cancellationToken = default);
    Task<Result<bool>> CancelDocumentAsync(Guid jobId, CancellationToken cancellationToken = default);
    // The translations of a document, the last one first (2.1b2: «Continue» goes on with one not finished).
    Task<Result<List<DocumentTranslationDto>>> GetDocumentTranslationsAsync(Guid resourceId, CancellationToken cancellationToken = default);
    // The saved extractions of the repository (5.2b, K35), the newest first: their «Update» is a run (SummarizeDocumentAsync).
    Task<Result<List<SavedExtractionDto>>> GetSavedExtractionsAsync(CancellationToken cancellationToken = default);
    // The noise policy of the repository (2.2): read it, keep it (ProjectManager and Admin) and count what it leaves out.
    Task<Result<NoisePolicyDto>> GetNoisePolicyAsync(CancellationToken cancellationToken = default);
    Task<Result<NoisePolicyDto>> SaveNoisePolicyAsync(NoisePolicyDto policy, CancellationToken cancellationToken = default);
    Task<Result<NoiseCountDto>> CountNoiseAsync(NoisePolicyDto policy, CancellationToken cancellationToken = default);
    // KNote Atlas 3b (B16, B20): the scheduled summaries (ProjectManager) and «Run now» (a notice when it is not made at once, or null).
    Task<Result<ScheduledSummariesInfoDto>> GetScheduledSummariesAsync(CancellationToken cancellationToken = default);
    Task<Result<ScheduledSummariesDto>> SaveScheduledSummariesAsync(ScheduledSummariesDto schedules, CancellationToken cancellationToken = default);
    Task<Result<string>> RunScheduledSummaryNowAsync(Guid scheduleId, CancellationToken cancellationToken = default);
    // KNote Atlas 2.3: the selection of a summary and the corrections of «Review selection».
    Task<Result<NoteSelectionResultDto>> PrepareSelectionAsync(NoteSelectionRequestDto request, CancellationToken cancellationToken = default);
    Task<Result<List<RelevanceAiAnswerDto>>> ClassifyDoubtfulAsync(NoteClassificationRequestDto request, CancellationToken cancellationToken = default);
    Task<Result<List<RelevanceCorrectionDto>>> SaveRelevanceCorrectionsAsync(RelevanceCorrectionsSaveDto changes, CancellationToken cancellationToken = default);
}
