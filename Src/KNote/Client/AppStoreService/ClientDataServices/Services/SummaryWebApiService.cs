using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class SummaryWebApiService : BaseService, ISummaryWebApiService
{
    public SummaryWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<DocumentProcessEstimateDto>> EstimateDocumentAsync(DocumentProcessRequestDto request, CancellationToken cancellationToken = default,
        bool notifyErrors = true) =>
        SendAsync<DocumentProcessEstimateDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/documents/estimate", request, ct),
            "Estimate the summary", cancellationToken: cancellationToken, notifyErrors: notifyErrors);

    public Task<Result<DocumentProcessProgressDto>> SummarizeDocumentAsync(DocumentProcessRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<DocumentProcessProgressDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/documents", request, ct),
            "Summarize or translate document", cancellationToken: cancellationToken);

    public Task<Result<List<DocumentProcessProgressDto>>> GetDocumentRunsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<DocumentProcessProgressDto>>(ct => _httpClient.GetAsync("api/summaries/documents/runs", ct),
            "Progress of the summaries", cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<bool>> CancelDocumentAsync(Guid jobId, CancellationToken cancellationToken = default) =>
        SendAsync<bool>(ct => _httpClient.PostAsync($"api/summaries/documents/cancel/{jobId}", null, ct),
            "Cancel the summary", cancellationToken: cancellationToken);

    public Task<Result<List<DocumentTranslationDto>>> GetDocumentTranslationsAsync(Guid resourceId, CancellationToken cancellationToken = default) =>
        SendAsync<List<DocumentTranslationDto>>(ct => _httpClient.GetAsync($"api/summaries/documents/{resourceId}/translations", ct),
            "Translations of the document", cancellationToken: cancellationToken);

    public Task<Result<List<SavedExtractionDto>>> GetSavedExtractionsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<SavedExtractionDto>>(ct => _httpClient.GetAsync("api/summaries/extractions", ct), "Saved extractions", cancellationToken: cancellationToken);

    public Task<Result<NoisePolicyDto>> GetNoisePolicyAsync(CancellationToken cancellationToken = default) =>
        SendAsync<NoisePolicyDto>(ct => _httpClient.GetAsync("api/summaries/noise-policy", ct), "Noise policy", cancellationToken: cancellationToken);

    public Task<Result<NoisePolicyDto>> SaveNoisePolicyAsync(NoisePolicyDto policy, CancellationToken cancellationToken = default) =>
        SendAsync<NoisePolicyDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/noise-policy", policy, ct), "Save the noise policy",
            emitNotifySucess: true, cancellationToken: cancellationToken);

    public Task<Result<NoiseCountDto>> CountNoiseAsync(NoisePolicyDto policy, CancellationToken cancellationToken = default) =>
        SendAsync<NoiseCountDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/noise-policy/count", policy, ct), "Count the noise",
            cancellationToken: cancellationToken);

    public Task<Result<ScheduledSummariesInfoDto>> GetScheduledSummariesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<ScheduledSummariesInfoDto>(ct => _httpClient.GetAsync("api/summaries/schedules", ct), "Scheduled summaries",
            cancellationToken: cancellationToken);

    public Task<Result<ScheduledSummariesDto>> SaveScheduledSummariesAsync(ScheduledSummariesDto schedules, CancellationToken cancellationToken = default) =>
        SendAsync<ScheduledSummariesDto>(ct => _httpClient.PutAsJsonAsync("api/summaries/schedules", schedules, ct), "Save the scheduled summaries",
            emitNotifySucess: true, cancellationToken: cancellationToken);

    public Task<Result<string>> RunScheduledSummaryNowAsync(Guid scheduleId, CancellationToken cancellationToken = default) =>
        SendAsync<string>(ct => _httpClient.PostAsync($"api/summaries/schedules/{scheduleId}/run", null, ct), "Run the scheduled summary now",
            cancellationToken: cancellationToken);

    public Task<Result<NoteSelectionResultDto>> PrepareSelectionAsync(NoteSelectionRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<NoteSelectionResultDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/selection", request, ct), "Prepare the selection",
            cancellationToken: cancellationToken);

    // One batch of doubtful notes asked to the AI; its errors are said by the page, once for the whole run.
    public Task<Result<List<RelevanceAiAnswerDto>>> ClassifyDoubtfulAsync(NoteClassificationRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<List<RelevanceAiAnswerDto>>(ct => _httpClient.PostAsJsonAsync("api/summaries/selection/classify", request, ct),
            "Classify doubtful notes", cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<List<RelevanceCorrectionDto>>> SaveRelevanceCorrectionsAsync(RelevanceCorrectionsSaveDto changes, CancellationToken cancellationToken = default) =>
        SendAsync<List<RelevanceCorrectionDto>>(ct => _httpClient.PostAsJsonAsync("api/summaries/relevance/corrections", changes, ct),
            "Save the corrections of the selection", emitNotifySucess: true, cancellationToken: cancellationToken);
}
