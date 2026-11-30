using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class JobWebApiService : BaseService, IJobWebApiService
{
    public JobWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    // Read again by the hub each time the list changes: its errors are not notified (the panel says it can't read them).
    public Task<Result<List<JobSnapshotDto>>> GetNowAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<JobSnapshotDto>>(ct => _httpClient.GetAsync("api/jobs", ct), "Get the background jobs",
            cancellationToken: cancellationToken, notifyErrors: false);

    // The server answers a Result without an entity.
    public async Task<Result> CancelAsync(Guid jobId) =>
        await SendAsync<bool>(ct => _httpClient.PostAsync($"api/jobs/cancel/{jobId}", null, ct), "Cancel the background job");
}
