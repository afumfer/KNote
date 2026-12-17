using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class KnowledgeWebApiService : BaseService, IKnowledgeWebApiService
{
    public KnowledgeWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<KnowledgeBaseDto>> GetBaseAsync(CancellationToken cancellationToken = default) =>
        SendAsync<KnowledgeBaseDto>(ct => _httpClient.GetAsync("api/knowledge/base", ct), "Get the knowledge base", cancellationToken: cancellationToken);

    // The settings, archive and reactivate with the generic notice of success; creating a card, without (the dialog closes on its card).
    public Task<Result<KnowledgeSettingsDto>> SaveSettingsAsync(KnowledgeSettingsDto settings) =>
        SendAsync<KnowledgeSettingsDto>(ct => _httpClient.PutAsJsonAsync("api/knowledge/settings", settings, ct), "Save the settings of the knowledge base", emitNotifySucess: true);

    public Task<Result<NoteDto>> CreateCardAsync(KnowledgeCardNewDto card) =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/cards", card, ct), "Create the card");

    public Task<Result<KnowledgeCardInfoDto>> ArchiveCardAsync(Guid noteId) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsync($"api/knowledge/cards/{noteId}/archive", null, ct), "Archive the card", emitNotifySucess: true);

    public Task<Result<KnowledgeCardInfoDto>> ReactivateCardAsync(Guid noteId) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsync($"api/knowledge/cards/{noteId}/reactivate", null, ct), "Reactivate the card", emitNotifySucess: true);

    public Task<Result<KnowledgeCardInfoDto>> KeepCardAsync(Guid noteId) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsync($"api/knowledge/cards/{noteId}/keep", null, ct), "Keep the card");

    public Task<Result<KnowledgeCardInfoDto>> KeepEditedCardAsync(Guid noteId) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsync($"api/knowledge/cards/{noteId}/keep-edited", null, ct), "Keep the card as edited");

    public Task<Result<KnowledgeCardInfoDto>> MarkContradictionReviewedAsync(KnowledgeContradictionDto contradiction) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/contradictions/reviewed", contradiction, ct),
            "Mark the contradiction as reviewed");

    public Task<Result<List<KnowledgeReviewItemDto>>> GetCardsToReviewAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<KnowledgeReviewItemDto>>(ct => _httpClient.GetAsync("api/knowledge/review", ct), "Get what is to review in the knowledge base",
            cancellationToken: cancellationToken);

    public Task<Result<KnowledgeCandidatesDto>> GetCandidatesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<KnowledgeCandidatesDto>(ct => _httpClient.GetAsync("api/knowledge/candidates", ct), "Get the candidates of the knowledge base",
            cancellationToken: cancellationToken);

    public Task<Result<NoteDto>> AcceptCandidateAsync(KnowledgeCandidateAcceptDto candidate) =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/candidates/accept", candidate, ct), "Accept the candidate");

    public Task<Result<KnowledgeAddedNotesDto>> AddNotesToCardAsync(KnowledgeAddNotesDto notes) =>
        SendAsync<KnowledgeAddedNotesDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/cards/add-notes", notes, ct), "Add to the card");

    public Task<Result<KnowledgeCandidatesDto>> DismissCandidateAsync(string key) =>
        SendAsync<KnowledgeCandidatesDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/candidates/dismiss", key, ct), "Dismiss the candidate");

    public Task<Result<KnowledgeCandidateDto>> ProposeCardAsync(KnowledgeCardProposalDto proposal) =>
        SendAsync<KnowledgeCandidateDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/candidates/propose", proposal, ct), "Propose the card");
}
