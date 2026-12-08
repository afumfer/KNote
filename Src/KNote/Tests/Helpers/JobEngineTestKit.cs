using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;

namespace KNote.Tests.Helpers;

/// <summary>A clock the test moves by hand (UTC, in the zone UTC: the local hours of the schedules are the same).</summary>
internal sealed class ManualClock : TimeProvider
{
    private DateTimeOffset _now;

    public ManualClock(DateTime utc) => _now = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));

    public override DateTimeOffset GetUtcNow() => _now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public void Advance(TimeSpan time) => _now += time;
}

/// <summary>An installation for the engine: its repositories (a service for each one) and what it says of itself.</summary>
internal sealed class TestJobHost : IKntJobHost
{
    private readonly Dictionary<Guid, IKntService> _services = new();

    public TestJobHost(string installationId, EnumJobHosts kind = EnumJobHosts.Desktop)
    {
        InstallationId = installationId;
        Kind = kind;
    }

    public string InstallationId { get; }
    public string Computer => $"PC-{InstallationId}";
    public EnumJobHosts Kind { get; }
    public string? UserName => Kind == EnumJobHosts.Server ? null : "armando";
    public bool AutomaticWork { get; set; } = true;
    public Func<Guid?, IKntJob, string?>? CannotRunImpl { get; set; }

    public void Add(Guid repositoryId, IKntService service) => _services[repositoryId] = service;

    public IReadOnlyList<Guid> Repositories() => _services.Keys.ToList();

    private int _created;
    private int _released;

    // Services given and not released yet (the engine releases each one it asked for).
    public int ServicesInUse => Volatile.Read(ref _created) - Volatile.Read(ref _released);

    public IKntService CreateService(Guid repositoryId, string userName)
    {
        Interlocked.Increment(ref _created);
        return _services[repositoryId];
    }

    public void ReleaseService(IKntService service) => Interlocked.Increment(ref _released);

    public string? CannotRun(Guid? repositoryId, IKntJob job) => CannotRunImpl?.Invoke(repositoryId, job);
}

/// <summary>
/// A kind of job for the tests: what each run does is RunImpl; by default it waits until the test releases it (Release) and is Done.
/// It notes when each run starts and ends (Log, shared by the jobs of a test) and how many runs it had.
/// </summary>
internal sealed class TestJob : IKntJob
{
    private readonly object _lock = new();
    private TaskCompletionSource _release = NewGate();
    private TaskCompletionSource _started = NewGate();

    public TestJob(string kind, EnumJobLane lane = EnumJobLane.Ai, EnumJobPriority priority = EnumJobPriority.Maintenance,
        bool periodic = false, bool needsLease = false, JobSettingsDto? defaultSettings = null, List<string>? log = null,
        EnumJobScope scope = EnumJobScope.Repository, bool runOnOpen = false)
    {
        Kind = kind;
        Traits = new KntJobTraits(scope, lane, priority, needsLease, periodic, EnumJobHosts.Both, runOnOpen);
        DefaultSettings = defaultSettings;
        Log = log ?? new List<string>();
    }

    public string Kind { get; }
    public KntJobTraits Traits { get; }
    public JobSettingsDto? DefaultSettings { get; }
    public List<string> Log { get; }
    public int Runs { get; private set; }
    public KntJobContext? LastContext { get; private set; }

    // What a run does; null: wait for Release and be Done.
    public Func<KntJobContext, Task<KntJobOutcome>>? RunImpl { get; set; }

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        TaskCompletionSource started;
        lock (_lock)
        {
            Runs++;
            LastContext = context;
            Log.Add($"{Kind} start");
            started = _started;
        }
        started.TrySetResult();
        try
        {
            if (RunImpl != null)
                return await RunImpl(context);
            Task release;
            lock (_lock)
                release = _release.Task;
            await release.WaitAsync(context.Cancel);
            return KntJobOutcome.Done(1);
        }
        finally
        {
            lock (_lock)
                Log.Add($"{Kind} end");
        }
    }

    /// <summary>Lets the run that waits end (and the next one wait again).</summary>
    public void Release()
    {
        lock (_lock)
        {
            _release.TrySetResult();
            _release = NewGate();
        }
    }

    /// <summary>When a run has started (the next one, if none is running).</summary>
    public Task WhenStarted()
    {
        lock (_lock)
            return _started.Task;
    }

    public void ResetStarted()
    {
        lock (_lock)
            _started = NewGate();
    }

    private static TaskCompletionSource NewGate() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}

internal static class JobTestWaits
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public static async Task<T> Within<T>(this Task<T> task) => await task.WaitAsync(Timeout);

    public static async Task Within(this Task task) => await task.WaitAsync(Timeout);

    /// <summary>
    /// The outcome of the next job of a kind the engine queues (call it before what queues it): it listens to its events, so a job that
    /// ends at once is not missed.
    /// </summary>
    public static Task<KntJobOutcome> NextJobOf(KntJobEngine engine, string kind)
    {
        var queued = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.Changed += snapshot =>
        {
            if (snapshot.Kind == kind && snapshot.State == EnumJobState.Ready && snapshot.QueuePosition != null)
                queued.TrySetResult(snapshot.JobId);
        };
        return queued.Task.WaitAsync(Timeout).ContinueWith(id => engine.CompletionAsync(id.Result)!, TaskScheduler.Default).Unwrap();
    }

    /// <summary>Waits until a condition is true (the engine works on its own tasks).</summary>
    public static async Task Until(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                Assert.Fail($"Timed out waiting for: {what}");
            await Task.Delay(10);
        }
    }
}
