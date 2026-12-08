using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Client.AppStoreService.ClientDataServices;

// KNote's background jobs of the session's repository (api/jobs, T.2b: the tab Now of the panel). Their changes come through the hub
// (JobsHub). cancellationToken (all of them): the caller no longer wants the answer.
public interface IJobWebApiService
{
    Task<Result<List<JobSnapshotDto>>> GetNowAsync(CancellationToken cancellationToken = default);
    Task<Result> CancelAsync(Guid jobId);

    // T.3b, the tab Scheduled: its rows (any user), «Run now» (ProjectManager and up) and the settings (Admin).
    // notifyErrors false: the reading the panel repeats by itself while the tab is shown (3a.2).
    Task<Result<List<JobScheduledDto>>> GetScheduledAsync(CancellationToken cancellationToken = default, bool notifyErrors = true);
    Task<Result<Guid>> RunNowAsync(string kind);
    Task<Result<List<JobSettingsDto>>> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<Result<List<JobSettingsDto>>> SaveSettingsAsync(List<JobSettingsDto> settings);
}
