using System;
using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class KAttributeWebApiService : BaseService, IKAttributeWebApiService
{
    public KAttributeWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<List<KAttributeInfoDto>>> GetAllAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<KAttributeInfoDto>>(ct => _httpClient.GetAsync("api/kattributes", ct), WebTexts.KAttributeWebApi_GetAttributes, cancellationToken: cancellationToken);

    public Task<Result<List<KAttributeInfoDto>>> GetAllAsync(Guid? typeId, CancellationToken cancellationToken = default) =>
        SendAsync<List<KAttributeInfoDto>>(ct => _httpClient.GetAsync($"api/kattributes/getfornotetype/{typeId}", ct),
            WebTexts.KAttributeWebApi_GetAttributesForNoteType, cancellationToken: cancellationToken);

    public Task<Result<KAttributeDto>> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<KAttributeDto>(ct => _httpClient.GetAsync($"api/kattributes/{id}", ct), WebTexts.KAttributeWebApi_GetAttribute, cancellationToken: cancellationToken);

    public Task<Result<KAttributeDto>> SaveAsync(KAttributeDto kattribute, CancellationToken cancellationToken = default) =>
        SendAsync<KAttributeDto>(ct => kattribute.KAttributeId == Guid.Empty
                ? _httpClient.PostAsJsonAsync("api/kattributes", kattribute, ct)
                : _httpClient.PutAsJsonAsync("api/kattributes", kattribute, ct),
            WebTexts.KAttributeWebApi_SaveAttribute, true, cancellationToken);

    public Task<Result<KAttributeInfoDto>> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<KAttributeInfoDto>(ct => _httpClient.DeleteAsync($"api/kattributes/{id}", ct), WebTexts.KAttributeWebApi_DeleteAttribute, true, cancellationToken);

    public Task<Result<List<KAttributeTabulatedValueDto>>> GetKAttributeTabulatedValuesAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<List<KAttributeTabulatedValueDto>>(ct => _httpClient.GetAsync($"api/kattributes/{id}/gettabulatedvalues", ct),
            WebTexts.KAttributeWebApi_GetAttributesTabulatedValues, cancellationToken: cancellationToken);
}
