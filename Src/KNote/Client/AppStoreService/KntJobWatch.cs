using KNote.Model.Jobs;

namespace KNote.Client.AppStoreService;

/// <summary>
/// Follows a run of KNote Atlas in a screen (T.3a, T23): its progress is read again when the jobs hub says that a job of its kind changed
/// (another one starting or ending also moves its place in the queue), one read at a time and at most once a second; without the hub, every
/// 10 seconds (T31). The read says whether there is still something to follow: when it says no, the watch waits for Start again. Before
/// T.3a each screen asked every second or second and a half. The hub's callbacks and the reads run on the browser's only thread.
/// </summary>
public sealed class KntJobWatch : IDisposable
{
    public static readonly TimeSpan WithoutHub = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(1);

    private readonly JobsHubClient _hub;
    private readonly Func<JobSnapshotDto, bool> _isOfInterest;
    private readonly Func<CancellationToken, Task<bool>> _read;
    private readonly CancellationTokenSource _disposal = new();
    private readonly SemaphoreSlim _changed = new(0);
    private bool _following;
    private DateTime _lastRead = DateTime.MinValue;

    /// <param name="hub">The jobs hub of the app.</param>
    /// <param name="isOfInterest">Which changes of the hub make it read (the jobs of its kind, or of its lane).</param>
    /// <param name="read">Reads the progress and shows it; true while there is something to follow (queued or running).</param>
    public KntJobWatch(JobsHubClient hub, Func<JobSnapshotDto, bool> isOfInterest, Func<CancellationToken, Task<bool>> read)
    {
        _hub = hub;
        _isOfInterest = isOfInterest;
        _read = read;
        _hub.JobReceived += OnJobReceived;
    }

    /// <summary>Starts following (a run was asked for, or one was found going on); nothing if it already follows.</summary>
    public void Start()
    {
        if (_following || _disposal.IsCancellationRequested)
            return;
        _following = true;
        _ = FollowAsync();
    }

    private void OnJobReceived(JobSnapshotDto job)
    {
        if (_following && _isOfInterest(job) && _changed.CurrentCount == 0)
            _changed.Release();
    }

    private async Task FollowAsync()
    {
        var token = _disposal.Token;
        try
        {
            while (!token.IsCancellationRequested)
            {
                // A change of the hub, or the time without it (connected, the time only looks again).
                var signaled = await _changed.WaitAsync(WithoutHub, token);
                if (!signaled && _hub.Connected)
                    continue;

                var wait = MinInterval - (DateTime.UtcNow - _lastRead);
                if (wait > TimeSpan.Zero)
                    await Task.Delay(wait, token);
                // The changes that came meanwhile are in this read.
                while (_changed.CurrentCount > 0)
                    await _changed.WaitAsync(token);

                _lastRead = DateTime.UtcNow;
                if (!await _read(token))
                    break;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _following = false;
        }
    }

    public void Dispose()
    {
        _hub.JobReceived -= OnJobReceived;
        _disposal.Cancel();
        _disposal.Dispose();
    }
}
