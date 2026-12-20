using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class KnowledgeWebApiService : BaseService, IKnowledgeWebApiService
{
    public KnowledgeWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<KnowledgeBaseDto>> GetBaseAsync(CancellationToken cancellationToken = default) =>
        SendAsync<KnowledgeBaseDto>(ct => _httpClient.GetAsync("api/knowledge/base", ct), WebTexts.KnowledgeWebApi_GetTheKnowledgeBase, cancellationToken: cancellationToken);

    // The settings, archive and reactivate with the generic notice of success; creating a card, without (the dialog closes on its card).
    public Task<Result<KnowledgeSettingsDto>> SaveSettingsAsync(KnowledgeSettingsDto settings) =>
        SendAsync<KnowledgeSettingsDto>(ct => _httpClient.PutAsJsonAsync("api/knowledge/settings", settings, ct), WebTexts.KnowledgeWebApi_SaveTheSettingsOfTheKnowledge, emitNotifySucess: true);

    public Task<Result<NoteDto>> CreateCardAsync(KnowledgeCardNewDto card) =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/cards", card, ct), WebTexts.KnowledgeWebApi_CreateTheCard);

    public Task<Result<KnowledgeCardInfoDto>> ArchiveCardAsync(Guid noteId) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsync($"api/knowledge/cards/{noteId}/archive", null, ct), WebTexts.KnowledgeWebApi_ArchiveTheCard, emitNotifySucess: true);

    public Task<Result<KnowledgeCardInfoDto>> ReactivateCardAsync(Guid noteId) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsync($"api/knowledge/cards/{noteId}/reactivate", null, ct), WebTexts.KnowledgeWebApi_ReactivateTheCard, emitNotifySucess: true);

    public Task<Result<KnowledgeCardInfoDto>> KeepCardAsync(Guid noteId) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsync($"api/knowledge/cards/{noteId}/keep", null, ct), WebTexts.KnowledgeWebApi_KeepTheCard);

    public Task<Result<KnowledgeCardInfoDto>> KeepEditedCardAsync(Guid noteId) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsync($"api/knowledge/cards/{noteId}/keep-edited", null, ct), WebTexts.KnowledgeWebApi_KeepTheCardAsEdited);

    public Task<Result<KnowledgeCardInfoDto>> MarkContradictionReviewedAsync(KnowledgeContradictionDto contradiction) =>
        SendAsync<KnowledgeCardInfoDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/contradictions/reviewed", contradiction, ct),
            WebTexts.KnowledgeWebApi_MarkTheContradictionAsReviewed);

    public Task<Result<List<KnowledgeReviewItemDto>>> GetCardsToReviewAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<KnowledgeReviewItemDto>>(ct => _httpClient.GetAsync("api/knowledge/review", ct), WebTexts.KnowledgeWebApi_GetWhatIsToReviewIn,
            cancellationToken: cancellationToken);

    public Task<Result<KnowledgeCandidatesDto>> GetCandidatesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<KnowledgeCandidatesDto>(ct => _httpClient.GetAsync("api/knowledge/candidates", ct), WebTexts.KnowledgeWebApi_GetTheCandidatesOfTheKnowledge,
            cancellationToken: cancellationToken);

    public Task<Result<NoteDto>> AcceptCandidateAsync(KnowledgeCandidateAcceptDto candidate) =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/candidates/accept", candidate, ct), WebTexts.KnowledgeWebApi_AcceptTheCandidate);

    public Task<Result<KnowledgeAddedNotesDto>> AddNotesToCardAsync(KnowledgeAddNotesDto notes) =>
        SendAsync<KnowledgeAddedNotesDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/cards/add-notes", notes, ct), WebTexts.KnowledgeWebApi_AddToTheCard);

    public Task<Result<KnowledgeCandidatesDto>> DismissCandidateAsync(string key) =>
        SendAsync<KnowledgeCandidatesDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/candidates/dismiss", key, ct), WebTexts.KnowledgeWebApi_DismissTheCandidate);

    public Task<Result<KnowledgeCandidateDto>> ProposeCardAsync(KnowledgeCardProposalDto proposal) =>
        SendAsync<KnowledgeCandidateDto>(ct => _httpClient.PostAsJsonAsync("api/knowledge/candidates/propose", proposal, ct), WebTexts.KnowledgeWebApi_ProposeTheCard);
}
