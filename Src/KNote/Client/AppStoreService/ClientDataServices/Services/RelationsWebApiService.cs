using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class RelationsWebApiService : BaseService, IRelationsWebApiService
{
    public RelationsWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<NoteSuggestionsDto>> GetSuggestedAsync(Guid noteId, CancellationToken cancellationToken = default) =>
        SendAsync<NoteSuggestionsDto>(ct => _httpClient.GetAsync($"api/relations/{noteId}/suggested", ct), "Suggested relations",
            cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<RelationGraphDto>> GetGraphAsync(RelationGraphRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<RelationGraphDto>(ct => _httpClient.GetAsync($"api/relations/{request.NoteId}/graph?levels={request.Levels}&suggested={(request.Suggested ? "true" : "false")}", ct),
            "Graph of the note", cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<TraceNoteDto>> ConfirmAsync(RelationConfirmDto request) =>
        SendAsync<TraceNoteDto>(ct => _httpClient.PostAsJsonAsync("api/relations/confirm", request, ct), "Confirm a suggested relation");

    public Task<Result<bool>> DismissAsync(RelationPairDto pair) =>
        SendAsync<bool>(ct => _httpClient.PostAsJsonAsync("api/relations/dismiss", pair, ct), "Dismiss a suggested relation");
}
