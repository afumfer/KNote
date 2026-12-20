using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class RelationsWebApiService : BaseService, IRelationsWebApiService
{
    public RelationsWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<NoteSuggestionsDto>> GetSuggestedAsync(Guid noteId, CancellationToken cancellationToken = default) =>
        SendAsync<NoteSuggestionsDto>(ct => _httpClient.GetAsync($"api/relations/{noteId}/suggested", ct), WebTexts.RelationsWebApi_SuggestedRelations,
            cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<RelationGraphDto>> GetGraphAsync(RelationGraphRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<RelationGraphDto>(ct => _httpClient.GetAsync($"api/relations/{request.NoteId}/graph?levels={request.Levels}&suggested={(request.Suggested ? "true" : "false")}", ct),
            WebTexts.RelationsWebApi_GraphOfTheNote, cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<TraceNoteDto>> ConfirmAsync(RelationConfirmDto request) =>
        SendAsync<TraceNoteDto>(ct => _httpClient.PostAsJsonAsync("api/relations/confirm", request, ct), WebTexts.RelationsWebApi_ConfirmASuggestedRelation);

    public Task<Result<bool>> DismissAsync(RelationPairDto pair) =>
        SendAsync<bool>(ct => _httpClient.PostAsJsonAsync("api/relations/dismiss", pair, ct), WebTexts.RelationsWebApi_DismissASuggestedRelation);
}
