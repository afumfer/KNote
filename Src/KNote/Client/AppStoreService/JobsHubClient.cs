using System.Security.Claims;
using KNote.Client.AppStoreService.ClientDataServices;
using KNote.Model;
using KNote.Model.Jobs;
using Microsoft.AspNetCore.SignalR.Client;

namespace KNote.Client.AppStoreService;

/// <summary>
/// KNote's background jobs as the Web sees them (T.2b, J7): the connection to the Server's hub (JobsHubContract, Server/Hubs/JobsHub)
/// with the user's token, and the jobs of the session's repository that run or are queued (the tab Now of the panel, JobPanelRules.Now),
/// for the header's indicator and the panel. Started by MainLayout for any user with a session (and stopped when signing out). The list
/// is read (api/jobs) when it connects and each time a job enters or leaves it (the places in the queue of the others change), and a
/// change of progress is applied as it comes. JobReceived gives every change (the searches by meaning wait for theirs). The hub's
/// callbacks run on the browser's only thread.
/// </summary>
public class JobsHubClient : IAsyncDisposable
{
    private readonly HttpClient _httpClient;
    private readonly IJobWebApiService _jobs;
    private readonly Uri _hubUri;
    private HubConnection? _connection;
    private string? _connectedUserName;
    private string? _connectedRepositoryId;
    // Canceled only when the session ends (StopAsync, DisposeAsync): a read is never canceled by the next one.
    private CancellationTokenSource? _reading;
    private bool _readInProgress;
    private bool _readAgain;

    public JobsHubClient(HttpClient httpClient, IJobWebApiService jobs, Uri hubUri)
    {
        _httpClient = httpClient;
        _jobs = jobs;
        _hubUri = hubUri;
    }

    #region State

    public bool Started => _connection != null;

    /// <summary>Connected to the hub now: without it, the screens that follow a job ask for its progress themselves (KntJobWatch, T31).</summary>
    public bool Connected => _connection?.State == HubConnectionState.Connected;

    public string? UserName => _connectedUserName;

    /// <summary>What runs and what is queued in the session's repository (JobPanelRules.Now).</summary>
    public List<JobSnapshotDto> Jobs { get; private set; } = new();

    /// <summary>The list could not be read the last time.</summary>
    public bool ReadFailed { get; private set; }

    public event Action? Changed;

    /// <summary>A job of the repository changed (also one that ends, with its Result).</summary>
    public event Action<JobSnapshotDto>? JobReceived;

    #endregion

    #region Connection

    /// <summary>Connects as the user, if signed in (any role); otherwise disconnects. The jobs are the ones of the session's repository.</summary>
    public async Task StartForUserAsync(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated == true && !string.IsNullOrEmpty(user.Identity.Name))
            await StartAsync(user.Identity.Name, user.FindFirst(KntConst.RepositoryClaimType)?.Value);
        else
            await StopAsync();
    }

    public async Task StartAsync(string userName, string? repositoryId)
    {
        if (_connection != null && _connectedUserName == userName && _connectedRepositoryId == repositoryId)
            return;

        await StopAsync();

        _connectedUserName = userName;
        _connectedRepositoryId = repositoryId;
        _connection = new HubConnectionBuilder()
            .WithUrl(_hubUri, options =>
                options.AccessTokenProvider = () => Task.FromResult(_httpClient.DefaultRequestHeaders.Authorization?.Parameter))
            .WithAutomaticReconnect()
            .Build();
        _connection.On<JobSnapshotDto>(JobsHubContract.JobChanged, OnJobChanged);
        // The changes while it was not connected are lost: the list is read again.
        _connection.Reconnected += async _ => await ReadAsync();

        try
        {
            await _connection.StartAsync();
        }
        catch (Exception)
        {
            // Without the hub, the list is read when the panel opens (ReadAsync); the indicator just doesn't move.
        }
        await ReadAsync();
    }

    public async Task StopAsync()
    {
        var connection = _connection;
        _connection = null;
        _connectedUserName = null;
        _connectedRepositoryId = null;
        CancelReading();
        Jobs = new();
        ReadFailed = false;
        if (connection != null)
            await connection.DisposeAsync();
        Changed?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        CancelReading();
        if (_connection != null)
            await _connection.DisposeAsync();
        _connection = null;
    }

    #endregion

    #region The list

    /// <summary>Reads again what runs and what is queued (the last read wins).</summary>
    public async Task ReadAsync()
    {
        if (_connection == null)
            return;
        // One read at a time, never canceled by the next one: the changes of a job that starts come one after another (queued, running,
        // its progress), and canceling the request each time aborted fetches in the browser. Asked for meanwhile: read once more after.
        if (_readInProgress)
        {
            _readAgain = true;
            return;
        }
        _readInProgress = true;
        var reading = _reading ??= new CancellationTokenSource();
        try
        {
            do
            {
                _readAgain = false;
                var result = await _jobs.GetNowAsync(reading.Token);
                if (reading.IsCancellationRequested)
                    return;
                ReadFailed = !result.IsValid;
                if (result.IsValid)
                    Jobs = JobPanelRules.Now(result.Entity);
                Changed?.Invoke();
            }
            while (_readAgain && _connection != null);
        }
        finally
        {
            _readInProgress = false;
        }
    }

    /// <summary>«Cancel» of the panel; the list is read again.</summary>
    public async Task<bool> CancelAsync(Guid jobId)
    {
        var result = await _jobs.CancelAsync(jobId);
        await ReadAsync();
        return result.IsValid;
    }

    private void OnJobChanged(JobSnapshotDto job)
    {
        JobReceived?.Invoke(job);
        var wasThere = Jobs.Any(j => j.JobId == job.JobId);
        var isNow = JobPanelRules.IsNow(job);
        if (!wasThere && !isNow)
            return;
        // At once in the list (it enters, changes or leaves); if it enters or leaves, the places of the others change too: read again.
        Jobs = JobPanelRules.Apply(Jobs, job);
        Changed?.Invoke();
        if (wasThere != isNow)
            _ = ReadAsync();
    }

    private void CancelReading()
    {
        try
        {
            _reading?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        _reading = null;
        _readAgain = false;
    }

    #endregion
}
