using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class NoteTypeWebApiService : BaseService, INoteTypeWebApiService
{
    public NoteTypeWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<List<NoteTypeDto>>> GetAllAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<NoteTypeDto>>(ct => _httpClient.GetAsync($"api/notetypes", ct), WebTexts.NoteTypeWebApi_GetNoteTypes, cancellationToken: cancellationToken);

    public Task<Result<NoteTypeDto>> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<NoteTypeDto>(ct => _httpClient.GetAsync($"api/notetypes/{id}", ct), WebTexts.NoteTypeWebApi_GetNoteType, cancellationToken: cancellationToken);

    public Task<Result<NoteTypeDto>> SaveAsync(NoteTypeDto noteType, CancellationToken cancellationToken = default) =>
        SendAsync<NoteTypeDto>(ct => noteType.NoteTypeId == Guid.Empty
                ? _httpClient.PostAsJsonAsync($"api/notetypes", noteType, ct)
                : _httpClient.PutAsJsonAsync($"api/notetypes", noteType, ct),
            WebTexts.NoteTypeWebApi_SaveNoteType, true, cancellationToken);

    public Task<Result<NoteTypeDto>> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<NoteTypeDto>(ct => _httpClient.DeleteAsync($"api/notetypes/{id}", ct), WebTexts.NoteTypeWebApi_DeleteNoteType, true, cancellationToken);

    public Task<Result<NoteTypeDto>> AddSystemTypeAsync(string name, CancellationToken cancellationToken = default) =>
        SendAsync<NoteTypeDto>(ct => _httpClient.PostAsync($"api/notetypes/system/{Uri.EscapeDataString(name)}", null, ct), WebTexts.NoteTypeWebApi_AddNoteType, true,
            cancellationToken);
}
