using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class ServerWebApiService : BaseService, IServerWebApiService
{
    public ServerWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<ServerCapabilitiesDto>> GetCapabilitiesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<ServerCapabilitiesDto>(ct => _httpClient.GetAsync("api/server/capabilities", ct), WebTexts.ServerWebApi_ServerCapabilities,
            cancellationToken: cancellationToken, notifyErrors: false);
}
