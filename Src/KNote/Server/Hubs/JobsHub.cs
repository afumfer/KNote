using System.Threading.Tasks;
using KNote.Model.Jobs;
using KNote.Server.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace KNote.Server.Hubs;

/// <summary>
/// The hub of the background jobs (KNote's background jobs, J7, T.2b; the contract in Model/Jobs/JobsHubContract): any user with a
/// session joins the group of the repository of his token and receives its jobs as they change. It only sends: KntJobsService passes each
/// change of the engine to the group of its repository.
/// </summary>
[Authorize]
public class JobsHub : Hub
{
    private readonly KntRepositories _repositories;

    public JobsHub(KntRepositories repositories)
    {
        _repositories = repositories;
    }

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, JobsHubContract.RepositoryGroup(_repositories.ForUser(Context.User).RepositoryId));
        await base.OnConnectedAsync();
    }
}
