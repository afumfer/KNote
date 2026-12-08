using System.Net.Http.Json;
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

    public Task<Result<List<JobScheduledDto>>> GetScheduledAsync(CancellationToken cancellationToken = default, bool notifyErrors = true) =>
        SendAsync<List<JobScheduledDto>>(ct => _httpClient.GetAsync("api/jobs/scheduled", ct), "Get the scheduled jobs", cancellationToken: cancellationToken,
            notifyErrors: notifyErrors);

    public Task<Result<Guid>> RunNowAsync(string kind) =>
        SendAsync<Guid>(ct => _httpClient.PostAsync($"api/jobs/run/{Uri.EscapeDataString(kind)}", null, ct), "Run the job now");

    public Task<Result<List<JobSettingsDto>>> GetSettingsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<JobSettingsDto>>(ct => _httpClient.GetAsync("api/jobs/settings", ct), "Get the jobs settings", cancellationToken: cancellationToken);

    public Task<Result<List<JobSettingsDto>>> SaveSettingsAsync(List<JobSettingsDto> settings) =>
        // Without the generic notice of success: the panel says it with its own words when the dialog closes (only one notice).
        SendAsync<List<JobSettingsDto>>(ct => _httpClient.PutAsJsonAsync("api/jobs/settings", settings, ct), "Save the jobs settings");}
