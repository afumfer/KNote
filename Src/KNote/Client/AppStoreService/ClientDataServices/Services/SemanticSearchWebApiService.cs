using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class SemanticSearchWebApiService : BaseService, ISemanticSearchWebApiService
{
    public SemanticSearchWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<RepositoryAiModelsDto>> GetModelsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<RepositoryAiModelsDto>(ct => _httpClient.GetAsync("api/semantic/models", ct), WebTexts.SemanticSearchWebApi_GetRepositoryModels, cancellationToken: cancellationToken);

    public Task<Result<RepositoryAiModelsDto>> SaveModelsAsync(RepositoryAiModelsDto models) =>
        SendAsync<RepositoryAiModelsDto>(ct => _httpClient.PostAsJsonAsync("api/semantic/models", models, ct), WebTexts.SemanticSearchWebApi_SaveRepositoryModels, true);

    public Task<Result<AiInstallationModelsDto>> GetInstallationModelsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<AiInstallationModelsDto>(ct => _httpClient.GetAsync("api/semantic/installation-models", ct), WebTexts.SemanticSearchWebApi_GetServerModels, cancellationToken: cancellationToken);

    public Task<Result<SemanticIndexStatusDto>> GetIndexStatusAsync(CancellationToken cancellationToken = default) =>
        SendAsync<SemanticIndexStatusDto>(ct => _httpClient.GetAsync("api/semantic/status", ct), WebTexts.SemanticSearchWebApi_GetSemanticIndexStatus, cancellationToken: cancellationToken);

    public Task<Result<SemanticIndexProgressDto>> RunIndexAsync(bool rebuild) =>
        SendAsync<SemanticIndexProgressDto>(ct => _httpClient.PostAsJsonAsync("api/semantic/index", new SemanticIndexRunDto { Rebuild = rebuild }, ct),
            WebTexts.SemanticSearchWebApi_SemanticIndex);

    public Task<Result<SemanticIndexProgressDto>> GetIndexProgressAsync(CancellationToken cancellationToken = default) =>
        SendAsync<SemanticIndexProgressDto>(ct => _httpClient.GetAsync("api/semantic/index/progress", ct), WebTexts.SemanticSearchWebApi_SemanticIndexProgress,
            cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<bool>> CancelIndexAsync() =>
        SendAsync<bool>(ct => _httpClient.PostAsync("api/semantic/index/cancel", null, ct), WebTexts.SemanticSearchWebApi_CancelTheSemanticIndex);

    public Task<Result<bool>> DeleteModelIndexAsync(string indexKey) =>
        SendAsync<bool>(ct => _httpClient.DeleteAsync($"api/semantic/index?key={Uri.EscapeDataString(indexKey)}", ct), WebTexts.SemanticSearchWebApi_RemoveASemanticIndex, true);

    public Task<Result<SemanticSearchResultDto>> SearchAsync(SemanticSearchRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<SemanticSearchResultDto>(ct => _httpClient.PostAsJsonAsync("api/semantic/search", request, ct), WebTexts.SemanticSearchWebApi_SearchByMeaning,
            cancellationToken: cancellationToken);

    public Task<Result<SemanticSearchResultDto>> GetSimilarNotesAsync(Guid noteId, CancellationToken cancellationToken = default) =>
        SendAsync<SemanticSearchResultDto>(ct => _httpClient.GetAsync($"api/semantic/notes/{noteId}/similar", ct), WebTexts.SemanticSearchWebApi_SimilarNotes,
            cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<SearchEvaluationSetupDto>> GetSearchEvaluationAsync(CancellationToken cancellationToken = default) =>
        SendAsync<SearchEvaluationSetupDto>(ct => _httpClient.GetAsync("api/semantic/evaluation", ct), WebTexts.SemanticSearchWebApi_SearchEvaluation,
            cancellationToken: cancellationToken);

    public Task<Result<SearchEvaluationQueryResultDto>> EvaluateQueryAsync(SearchEvaluationQueryRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<SearchEvaluationQueryResultDto>(ct => _httpClient.PostAsJsonAsync("api/semantic/evaluation/query", request, ct),
            WebTexts.SemanticSearchWebApi_EvaluateATestQuery, cancellationToken: cancellationToken);

    public Task<Result<NoteDto>> SaveSearchEvaluationReportAsync(SearchEvaluationReportDto report) =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsJsonAsync("api/semantic/evaluation/report", report, ct), WebTexts.SemanticSearchWebApi_SaveTheEvaluationReport, true);
}
