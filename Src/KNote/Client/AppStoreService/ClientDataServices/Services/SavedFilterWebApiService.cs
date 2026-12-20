using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class SavedFilterWebApiService : BaseService, ISavedFilterWebApiService
{
    public SavedFilterWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<List<SavedNotesFilterDto>>> GetAllAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<SavedNotesFilterDto>>(ct => _httpClient.GetAsync("api/savedfilters", ct), "Saved filters",
            cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<SavedNotesFilterDto>> SaveAsync(SavedNotesFilterDto filter) =>
        SendAsync<SavedNotesFilterDto>(ct => _httpClient.PostAsJsonAsync("api/savedfilters", filter, ct), "Save filter", emitNotifySucess: true);

    public Task<Result<bool>> DeleteAsync(Guid noteId) =>
        SendAsync<bool>(ct => _httpClient.DeleteAsync($"api/savedfilters/{noteId}", ct), "Delete filter", emitNotifySucess: true);
}
