using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Client.AppStoreService.ClientDataServices;

// KNote's background jobs of the session's repository (api/jobs, T.2b: the tab Now of the panel). Their changes come through the hub
// (JobsHub). cancellationToken (all of them): the caller no longer wants the answer.
public interface IJobWebApiService
{
    Task<Result<List<JobSnapshotDto>>> GetNowAsync(CancellationToken cancellationToken = default);
    Task<Result> CancelAsync(Guid jobId);
}
