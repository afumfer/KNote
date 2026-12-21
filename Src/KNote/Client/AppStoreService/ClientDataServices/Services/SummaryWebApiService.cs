using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class SummaryWebApiService : BaseService, ISummaryWebApiService
{
    public SummaryWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<DocumentProcessEstimateDto>> EstimateDocumentAsync(DocumentProcessRequestDto request, CancellationToken cancellationToken = default,
        bool notifyErrors = true) =>
        SendAsync<DocumentProcessEstimateDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/documents/estimate", request, ct),
            WebTexts.SummaryWebApi_EstimateTheSummary, cancellationToken: cancellationToken, notifyErrors: notifyErrors);

    public Task<Result<DocumentProcessProgressDto>> SummarizeDocumentAsync(DocumentProcessRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<DocumentProcessProgressDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/documents", request, ct),
            WebTexts.SummaryWebApi_SummarizeOrTranslateDocument, cancellationToken: cancellationToken);

    public Task<Result<List<DocumentProcessProgressDto>>> GetDocumentRunsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<DocumentProcessProgressDto>>(ct => _httpClient.GetAsync("api/summaries/documents/runs", ct),
            WebTexts.SummaryWebApi_ProgressOfTheSummaries, cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<bool>> CancelDocumentAsync(Guid jobId, CancellationToken cancellationToken = default) =>
        SendAsync<bool>(ct => _httpClient.PostAsync($"api/summaries/documents/cancel/{jobId}", null, ct),
            WebTexts.SummaryWebApi_CancelTheSummary, cancellationToken: cancellationToken);

    public Task<Result<List<DocumentTranslationDto>>> GetDocumentTranslationsAsync(Guid resourceId, CancellationToken cancellationToken = default) =>
        SendAsync<List<DocumentTranslationDto>>(ct => _httpClient.GetAsync($"api/summaries/documents/{resourceId}/translations", ct),
            WebTexts.SummaryWebApi_TranslationsOfTheDocument, cancellationToken: cancellationToken);

    public Task<Result<List<SavedExtractionDto>>> GetSavedExtractionsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<SavedExtractionDto>>(ct => _httpClient.GetAsync("api/summaries/extractions", ct), WebTexts.SummaryWebApi_SavedExtractions, cancellationToken: cancellationToken);

    public Task<Result<NoisePolicyDto>> GetNoisePolicyAsync(CancellationToken cancellationToken = default) =>
        SendAsync<NoisePolicyDto>(ct => _httpClient.GetAsync("api/summaries/noise-policy", ct), WebTexts.SummaryWebApi_NoisePolicy, cancellationToken: cancellationToken);

    public Task<Result<NoisePolicyDto>> SaveNoisePolicyAsync(NoisePolicyDto policy, CancellationToken cancellationToken = default) =>
        SendAsync<NoisePolicyDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/noise-policy", policy, ct), WebTexts.SummaryWebApi_SaveTheNoisePolicy,
            emitNotifySucess: true, cancellationToken: cancellationToken);

    public Task<Result<NoiseCountDto>> CountNoiseAsync(NoisePolicyDto policy, CancellationToken cancellationToken = default) =>
        SendAsync<NoiseCountDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/noise-policy/count", policy, ct), WebTexts.SummaryWebApi_CountTheNoise,
            cancellationToken: cancellationToken);

    public Task<Result<ScheduledSummariesInfoDto>> GetScheduledSummariesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<ScheduledSummariesInfoDto>(ct => _httpClient.GetAsync("api/summaries/schedules", ct), WebTexts.SummaryWebApi_ScheduledSummaries,
            cancellationToken: cancellationToken);

    public Task<Result<ScheduledSummariesDto>> SaveScheduledSummariesAsync(ScheduledSummariesDto schedules, CancellationToken cancellationToken = default) =>
        SendAsync<ScheduledSummariesDto>(ct => _httpClient.PutAsJsonAsync("api/summaries/schedules", schedules, ct), WebTexts.SummaryWebApi_SaveTheScheduledSummaries,
            emitNotifySucess: true, cancellationToken: cancellationToken);

    public Task<Result<string>> RunScheduledSummaryNowAsync(Guid scheduleId, CancellationToken cancellationToken = default) =>
        SendAsync<string>(ct => _httpClient.PostAsync($"api/summaries/schedules/{scheduleId}/run", null, ct), WebTexts.SummaryWebApi_RunTheScheduledSummaryNow,
            cancellationToken: cancellationToken);

    public Task<Result<NoteSelectionResultDto>> PrepareSelectionAsync(NoteSelectionRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<NoteSelectionResultDto>(ct => _httpClient.PostAsJsonAsync("api/summaries/selection", request, ct), WebTexts.SummaryWebApi_PrepareTheSelection,
            cancellationToken: cancellationToken);

    // One batch of doubtful notes asked to the AI; its errors are said by the page, once for the whole run.
    public Task<Result<List<RelevanceAiAnswerDto>>> ClassifyDoubtfulAsync(NoteClassificationRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<List<RelevanceAiAnswerDto>>(ct => _httpClient.PostAsJsonAsync("api/summaries/selection/classify", request, ct),
            WebTexts.SummaryWebApi_ClassifyDoubtfulNotes, cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<List<RelevanceCorrectionDto>>> SaveRelevanceCorrectionsAsync(RelevanceCorrectionsSaveDto changes, CancellationToken cancellationToken = default) =>
        SendAsync<List<RelevanceCorrectionDto>>(ct => _httpClient.PostAsJsonAsync("api/summaries/relevance/corrections", changes, ct),
            WebTexts.SummaryWebApi_SaveTheCorrectionsOfTheSelection, emitNotifySucess: true, cancellationToken: cancellationToken);
}
