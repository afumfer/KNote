using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class TraceNoteTypeWebApiService : BaseService, ITraceNoteTypeWebApiService
{
    public TraceNoteTypeWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<List<TraceNoteTypeDto>>> GetAllAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<TraceNoteTypeDto>>(ct => _httpClient.GetAsync($"api/tracenotetypes", ct), WebTexts.TraceNoteTypeWebApi_GetTraceNoteTypes,
            cancellationToken: cancellationToken);

    public Task<Result<TraceNoteTypeDto>> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<TraceNoteTypeDto>(ct => _httpClient.GetAsync($"api/tracenotetypes/{id}", ct), WebTexts.TraceNoteTypeWebApi_GetTraceNoteType,
            cancellationToken: cancellationToken);

    public Task<Result<TraceNoteTypeDto>> SaveAsync(TraceNoteTypeDto traceNoteType, CancellationToken cancellationToken = default) =>
        SendAsync<TraceNoteTypeDto>(ct => traceNoteType.TraceNoteTypeId == Guid.Empty
                ? _httpClient.PostAsJsonAsync($"api/tracenotetypes", traceNoteType, ct)
                : _httpClient.PutAsJsonAsync($"api/tracenotetypes", traceNoteType, ct),
            WebTexts.TraceNoteTypeWebApi_SaveTraceNoteType, true, cancellationToken);

    public Task<Result<TraceNoteTypeDto>> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<TraceNoteTypeDto>(ct => _httpClient.DeleteAsync($"api/tracenotetypes/{id}", ct), WebTexts.TraceNoteTypeWebApi_DeleteTraceNoteType, true,
            cancellationToken);

    public Task<Result<TraceNoteTypeDto>> AddSystemTypeAsync(string name, CancellationToken cancellationToken = default) =>
        SendAsync<TraceNoteTypeDto>(ct => _httpClient.PostAsync($"api/tracenotetypes/system/{Uri.EscapeDataString(name)}", null, ct), WebTexts.TraceNoteTypeWebApi_AddTraceNoteType, true,
            cancellationToken);
}
