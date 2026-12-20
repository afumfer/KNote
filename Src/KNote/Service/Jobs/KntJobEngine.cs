using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Jobs;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;
using KNote.Service.Resources;

namespace KNote.Service.Jobs;

/// <summary>The settings of an engine: its clock, the tick and the other periods (T2), the capacity of each lane and its log.</summary>
public sealed class KntJobEngineOptions
{
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    // The planner looks at the periodic jobs every Tick (and at once with each request); the leases are renewed at each one.
    public TimeSpan Tick { get; init; } = TimeSpan.FromSeconds(30);

    // The settings and states of each repository are read again every Refresh.
    public TimeSpan Refresh { get; init; } = TimeSpan.FromMinutes(2);

    // A running periodic job writes its progress in its state every Heartbeat (another installation sees it).
    public TimeSpan Heartbeat { get; init; } = TimeSpan.FromMinutes(1);

    // The most events of progress of a job in a second (the changes of state are sent at once).
    public int MaxProgressEventsPerSecond { get; init; } = 4;

    // How many jobs run at once in each lane (JobScheduler.DefaultCapacity, 1, if it is not here).
    public IReadOnlyDictionary<EnumJobLane, int> Lanes { get; init; } = new Dictionary<EnumJobLane, int>();

    // The finished jobs kept for the screens (their last progress and result).
    public int KeepFinished { get; init; } = 50;

    public ILogger Logger { get; init; }
}

/// <summary>
/// KNote's job engine (03-Trabajos.md): everything KNote does in the background goes through it, the same in the Server and the desktop
/// app. In simple words (03-Etapa-3-Motor-de-trabajos.md, § 0), the foreman of a workshop:
/// - Two lanes (Ai and Light), each one with its queue and one job at a time (KntJobEngineOptions.Lanes); both run at once.
/// - Three urgencies and yielding (JobScheduler, a pure rule): what a person asked for first; a Maintenance or Idle job yields after its
///   unit of work to a more urgent one or to a person using the model (PersonUsingModel), and goes back to the end of the queue.
/// - The periodic jobs of each repository (IKntJob with Traits.Periodic): their settings and their state in the repository
///   (SystemValues JOBS, KntJobsState); at each tick, the ones due (JobScheduleRules) are queued. Those with a lease (Traits.NeedsLease)
///   only run in the installation that holds it (LeaseRules): taken when free, renewed when half of its time is gone (T33), released when the engine stops.
/// - A running periodic job writes its progress in its state every Heartbeat, and its last run when it ends.
/// - Changed: an event at each change of state and, at most MaxProgressEventsPerSecond times a second, of progress.
/// - A job that throws is a Failed run: the queue goes on.
/// Nothing runs on the thread of the caller: each job in its own task (Task.Run, ConfigureAwait(false) inside); the screens only
/// receive the events (F1).
/// </summary>
public sealed class KntJobEngine : IAsyncDisposable
{
    #region Private types and fields

    private sealed class Entry
    {
        public Guid JobId { get; } = Guid.NewGuid();
        public IKntJob Job { get; init; }
        public Guid? RepositoryId { get; init; }
        public string Owner { get; init; }
        public string UserName { get; set; }
        public object Request { get; init; }
        public EnumJobPriority Priority { get; set; }
        public bool Automatic { get; set; }
        public EnumJobState State { get; set; } = EnumJobState.Ready;
        public long Arrival { get; set; }
        public long StartedSequence { get; set; }
        public DateTime Enqueued { get; init; }
        public DateTime? Started { get; set; }
        public DateTime? Ended { get; set; }
        public int Done { get; set; }
        public int Total { get; set; }
        public string Text { get; set; }
        public KntJobOutcome Outcome { get; set; }
        public CancellationTokenSource Cancel { get; } = new();
        public CancellationTokenSource Yield { get; set; } = new();
        public TaskCompletionSource<KntJobOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        // The language of the interface of whoever asked for it (the scheduled ones: the engine's, the default of the process): it runs
        // with it, for the texts it leaves (Docs/Dev/Localizacion.md).
        public CultureInfo UiCulture { get; } = CultureInfo.CurrentUICulture;
        public DateTime LastProgressEvent { get; set; }
        public DateTime LastHeartbeat { get; set; }

        public bool IsOf(IKntJob job, Guid? repositoryId, string owner) =>
            Job == job && RepositoryId == repositoryId && string.Equals(Owner, owner, StringComparison.OrdinalIgnoreCase);
    }

    // A periodic job in a repository (or in the installation): its settings and state as last read, and how it is now.
    private sealed class Slot
    {
        public Guid Id { get; } = Guid.NewGuid();
        public IKntJob Job { get; init; }
        public Guid? RepositoryId { get; init; }
        public JobSettingsDto Settings { get; set; }
        public JobStateDto State { get; set; }
        public DateTime? ReadAt { get; set; }
        // Why it cannot run here, as its IKntJobServiceCondition said when it was read (null: it can).
        public string Condition { get; set; }
        public bool HasLease { get; set; }
        public EnumJobState View { get; set; } = EnumJobState.Scheduled;
        public string Reason { get; set; }
        public DateTime? NextDue { get; set; }
    }

    private readonly object _lock = new();
    private readonly IKntJobHost _host;
    private readonly KntJobEngineOptions _options;
    private readonly Dictionary<string, IKntJob> _types = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Entry> _live = new();
    private readonly LinkedList<Entry> _finished = new();
    private readonly Dictionary<(Guid? RepositoryId, string Kind), Slot> _slots = new();
    private readonly Dictionary<(Guid? RepositoryId, string Kind), DateTime> _nudges = new();
    private readonly HashSet<Task> _running = new();
    // The repositories of the host at the last tick (a new one was opened: the jobs with RunOnOpen).
    private readonly HashSet<Guid> _known = new();
    private readonly SemaphoreSlim _tickGate = new(1, 1);
    private CancellationTokenSource _stop;
    private Task _loop;
    private long _sequence;
    private int _personsUsingModel;
    private bool _stopping;

    #endregion

    #region Constructor and events

    public KntJobEngine(IKntJobHost host, KntJobEngineOptions options = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _options = options ?? new KntJobEngineOptions();
    }

    /// <summary>A job changed (state, progress, its reason to wait). Raised on the engine's threads: a screen passes it to its own.</summary>
    public event Action<JobSnapshotDto> Changed;

    public LeaseRules.Holder Holder => new(_host.InstallationId, _host.Computer, _host.Kind, _host.UserName);

    #endregion

    #region Public methods

    /// <summary>Registers a kind of job (before Start). Only the kinds that run on this host (Traits.RunsOn).</summary>
    public void Register(IKntJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        lock (_lock)
            _types[job.Kind] = job;
    }

    public IReadOnlyCollection<IKntJob> Kinds
    {
        get { lock (_lock) return _types.Values.ToList(); }
    }

    /// <summary>Starts the tick (every KntJobEngineOptions.Tick, the first one now), on a task of its own.</summary>
    public void Start()
    {
        lock (_lock)
        {
            if (_loop != null || _stopping)
                return;
            _stop = new CancellationTokenSource();
            var stop = _stop.Token;
            _loop = Task.Run(() => LoopAsync(stop));
        }
    }

    /// <summary>
    /// A job asked for by a person (userName: who asks, for the service it runs with). One at most queued or running for each
    /// repository, kind and owner: asking again gives the one there is (more urgent if it is asked so). Interactive unless said.
    /// </summary>
    public Guid Enqueue(Guid? repositoryId, string kind, object request = null, string owner = null, string userName = null,
        EnumJobPriority priority = EnumJobPriority.Interactive) =>
        EnqueueCore(repositoryId, kind, request, owner, userName, priority, automatic: false);

    /// <summary>
    /// A job that KNote asks for itself as a consequence of another one (T.2b: the update of the index after a summary or the resources), with
    /// what it runs (request) and, if it needs one, the user whose work caused it (userName, for its service). The panel shows it as asked
    /// for by KNote, with the urgency of its kind; only an Admin cancels it. As Enqueue, one at most for each repository, kind and owner.
    /// </summary>
    public Guid EnqueueAutomatic(Guid? repositoryId, string kind, object request = null, string owner = null, string userName = null) =>
        EnqueueCore(repositoryId, kind, request, owner, userName, null, automatic: true);

    /// <summary>«Run now» of a periodic job: asked for by a person, without waiting for its schedule.</summary>
    public Guid RunNow(Guid? repositoryId, string kind, string userName = null) => Enqueue(repositoryId, kind, userName: userName);

    /// <summary>
    /// A nudge (react without waiting for the cycle): the job of the repository runs, automatically, after delay. Another nudge before
    /// that postpones it (saving a note again and again: the index waits until the editing ends).
    /// </summary>
    public void Nudge(Guid? repositoryId, string kind, TimeSpan delay)
    {
        var job = TypeOf(kind);
        lock (_lock)
            _nudges[(repositoryId, job.Kind)] = UtcNow + delay;
    }

    /// <summary>
    /// Who keeps a periodic job of a repository, as the engine last read it (stage 3a, A8: the update of the index after a summary or the
    /// resources): its lease if the job is on and the lease is still valid, of any installation, and whether it is this one; Lease null if
    /// nobody keeps it (or the engine has not read it yet). Without reading the repository.
    /// </summary>
    public (JobLeaseDto Lease, bool Mine) Keeper(Guid? repositoryId, string kind)
    {
        lock (_lock)
        {
            if (kind == null || !_types.TryGetValue(kind, out var job) || !_slots.TryGetValue((repositoryId, job.Kind), out var slot)
                || slot.Settings is not { Enabled: true })
                return (null, false);
            var lease = slot.State?.Lease;
            if (lease == null || UtcNow >= lease.Until + LeaseRules.ClockMargin)
                return (null, false);
            return (lease, LeaseRules.IsMine(lease, Holder));
        }
    }

    /// <summary>Cancels a job: a queued one is taken out; a running one is asked to stop now (what is done is kept). False if it is not there.</summary>
    public bool Cancel(Guid jobId)
    {
        Entry entry;
        bool queued;
        lock (_lock)
        {
            entry = _live.FirstOrDefault(e => e.JobId == jobId);
            if (entry == null)
                return false;
            queued = entry.State == EnumJobState.Ready;
            if (queued)
                Finish(entry, KntJobOutcome.Canceled());
        }
        if (queued)
        {
            Publish(entry);
            entry.Completion.TrySetResult(entry.Outcome);
        }
        else
            TryCancel(entry.Cancel);
        return true;
    }

    /// <summary>
    /// A person is using the model (a turn of the assistant): while it is not disposed, the Ai lane only starts what a person asked for,
    /// and its Maintenance and Idle jobs yield after their unit of work.
    /// </summary>
    public IDisposable PersonUsingModel()
    {
        lock (_lock)
            _personsUsingModel++;
        Schedule();
        return new PersonTurn(this);
    }

    /// <summary>
    /// The periodic jobs of a repository that this installation runs (T.3b, the tab Scheduled and the settings of an Admin): their kind,
    /// whether they need a lease and their default settings.
    /// </summary>
    public IReadOnlyList<JobScheduledRules.Periodic> PeriodicKinds()
    {
        lock (_lock)
            return _types.Values
                .Where(t => t.Traits.Periodic && t.Traits.Scope == EnumJobScope.Repository && t.Traits.RunsOn.HasFlag(_host.Kind))
                .OrderBy(t => t.Kind, StringComparer.OrdinalIgnoreCase)
                .Select(t => new JobScheduledRules.Periodic(t.Kind, t.Traits.NeedsLease, (t.DefaultSettings ?? new JobSettingsDto()).Copy()))
                .ToList();
    }

    /// <summary>
    /// Reads again, now, the settings and the states of the periodic jobs of a repository (an Admin saved its settings) and looks at its
    /// jobs; the other installations read them within Refresh.
    /// </summary>
    public async Task RefreshAsync(Guid repositoryId)
    {
        lock (_lock)
            foreach (var slot in _slots.Values.Where(s => s.RepositoryId == repositoryId))
                slot.ReadAt = null;
        await TickAsync().ConfigureAwait(false);
    }

    /// <summary>The live table of the installation: what runs, what is queued and the periodic jobs that are not (scheduled or waiting).</summary>
    public IReadOnlyList<JobSnapshotDto> Snapshot()
    {
        lock (_lock)
        {
            var list = _live.Select(SnapshotOf).ToList();
            list.AddRange(_slots.Values
                .Where(s => !_live.Any(e => e.IsOf(s.Job, s.RepositoryId, null)))
                .Select(SnapshotOf));
            return list;
        }
    }

    /// <summary>A job as it is now, also a finished one (the last ones, KeepFinished); null if it is not known.</summary>
    public JobSnapshotDto Get(Guid jobId)
    {
        lock (_lock)
        {
            var entry = _live.FirstOrDefault(e => e.JobId == jobId) ?? _finished.FirstOrDefault(e => e.JobId == jobId);
            return entry == null ? null : SnapshotOf(entry);
        }
    }

    /// <summary>When a job ends (its outcome); null if it is not known.</summary>
    public Task<KntJobOutcome> CompletionAsync(Guid jobId)
    {
        lock (_lock)
            return (_live.FirstOrDefault(e => e.JobId == jobId) ?? _finished.FirstOrDefault(e => e.JobId == jobId))?.Completion.Task;
    }

    /// <summary>
    /// Stops the engine: the queued jobs are canceled, the running ones are asked to stop (what is done is kept) and waited for, and the
    /// leases of this installation are released.
    /// </summary>
    public async Task StopAsync()
    {
        List<Entry> queued;
        List<Entry> running;
        Task[] tasks;
        lock (_lock)
        {
            if (_stopping)
                return;
            _stopping = true;
            queued = _live.Where(e => e.State == EnumJobState.Ready).ToList();
            foreach (var entry in queued)
                Finish(entry, KntJobOutcome.Canceled());
            running = _live.Where(e => e.State == EnumJobState.Running).ToList();
            tasks = _running.ToArray();
        }

        TryCancel(_stop);
        foreach (var entry in queued)
        {
            Publish(entry);
            entry.Completion.TrySetResult(entry.Outcome);
        }
        foreach (var entry in running)
            TryCancel(entry.Cancel);

        await IgnoringErrors(Task.WhenAll(tasks)).ConfigureAwait(false);
        if (_loop != null)
            await IgnoringErrors(_loop).ConfigureAwait(false);

        await _tickGate.WaitAsync().ConfigureAwait(false);
        try
        {
            List<Slot> leased;
            lock (_lock)
                leased = _slots.Values.Where(s => s.HasLease && s.RepositoryId != null).ToList();
            foreach (var slot in leased)
                await ReleaseLeaseAsync(slot).ConfigureAwait(false);
        }
        finally
        {
            _tickGate.Release();
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    #endregion

    #region The tick

    private async Task LoopAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(_options.Tick, _options.Clock);
        do
        {
            try
            {
                await TickAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _options.Logger?.LogError(ex, "The job engine could not look at its jobs.");
            }
        }
        while (await NextTickAsync(timer, stop).ConfigureAwait(false));
    }

    private static async Task<bool> NextTickAsync(PeriodicTimer timer, CancellationToken stop)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>
    /// One look at the jobs now (the loop calls it every Tick; a host or a test, when it needs it at once): the periodic jobs of each
    /// repository (their settings and state read again every Refresh, their leases renewed, the due ones queued), the nudges due, the
    /// heartbeats, and the planner.
    /// </summary>
    public async Task TickAsync()
    {
        await _tickGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (IsStopping)
                return;
            var now = UtcNow;
            var repositories = _host.Repositories() ?? Array.Empty<Guid>();

            // The repositories opened since the last tick (all of them at the first one): the jobs that run when one is opened.
            List<(Guid RepositoryId, IKntJob Job)> onOpen;
            lock (_lock)
            {
                var opened = repositories.Where(r => _known.Add(r)).ToList();
                _known.IntersectWith(repositories);
                onOpen = opened.SelectMany(r => _types.Values
                        .Where(t => t.Traits.RunOnOpen && t.Traits.Scope == EnumJobScope.Repository && t.Traits.RunsOn.HasFlag(_host.Kind))
                        .Select(t => (r, t)))
                    .ToList();
            }
            foreach (var (repositoryId, job) in onOpen)
                EnqueueCore(repositoryId, job.Kind, null, null, null, null, automatic: true);

            foreach (var slot in CurrentSlots(repositories))
                await EvaluateAsync(slot, now).ConfigureAwait(false);

            // The nudges of the jobs that are not periodic: an automatic run.
            List<(Guid? RepositoryId, string Kind)> nudged;
            lock (_lock)
                nudged = _nudges.Where(n => n.Value <= now && !_types[n.Key.Kind].Traits.Periodic).Select(n => n.Key).ToList();
            foreach (var key in nudged)
            {
                lock (_lock)
                    _nudges.Remove(key);
                // The automatic work of the Ai lane, off on this computer (T1); not what KNote asks for after a person's work (T22).
                if (_types[key.Kind].Traits.Lane == EnumJobLane.Ai && !_host.AutomaticWork)
                    continue;
                EnqueueCore(key.RepositoryId, key.Kind, null, null, null, null, automatic: true);
            }

            await HeartbeatsAsync(now).ConfigureAwait(false);
            Schedule();
        }
        finally
        {
            _tickGate.Release();
        }
    }

    // The periodic jobs of this host in each of its repositories (or in the installation); the repositories that left are forgotten.
    private List<Slot> CurrentSlots(IReadOnlyList<Guid> repositories)
    {
        lock (_lock)
        {
            var periodic = _types.Values.Where(t => t.Traits.Periodic && t.Traits.RunsOn.HasFlag(_host.Kind)).ToList();
            var keys = periodic.SelectMany(job => job.Traits.Scope == EnumJobScope.Installation
                    ? new[] { ((Guid?)null, job) }
                    : repositories.Select(r => ((Guid?)r, job)))
                .ToList();

            foreach (var gone in _slots.Keys.Where(k => !keys.Any(n => n.Item1 == k.RepositoryId && n.job.Kind == k.Kind)).ToList())
                _slots.Remove(gone);

            return keys.Select(k =>
            {
                if (!_slots.TryGetValue((k.Item1, k.job.Kind), out var slot))
                    _slots[(k.Item1, k.job.Kind)] = slot = new Slot { Job = k.job, RepositoryId = k.Item1 };
                return slot;
            }).ToList();
        }
    }

    private async Task EvaluateAsync(Slot slot, DateTime now)
    {
        var job = slot.Job;
        try
        {
            await ReadIfStaleAsync(slot, now).ConfigureAwait(false);

            JobSettingsDto settings;
            lock (_lock)
                settings = slot.Settings;

            var reason = !settings.Enabled ? JobTexts.TurnedOff
                : job.Traits.Lane == EnumJobLane.Ai && !_host.AutomaticWork ? JobTexts.OffOnThisComputer
                : _host.CannotRun(slot.RepositoryId, job) is { Length: > 0 } cannot ? cannot
                : (job as IKntJobCondition)?.CannotRun(slot.RepositoryId) is { Length: > 0 } itself ? itself
                : slot.Condition is { Length: > 0 } condition ? condition
                : null;
            if (reason != null)
            {
                if (slot.HasLease)
                    await ReleaseLeaseAsync(slot).ConfigureAwait(false);
                SetSlot(slot, EnumJobState.Waiting, reason);
                return;
            }

            if (job.Traits.NeedsLease && slot.RepositoryId != null && !await TakeLeaseAsync(slot, now).ConfigureAwait(false))
                return;

            bool live;
            DateTime? lastStart;
            bool nudged;
            lock (_lock)
            {
                live = _live.Any(e => e.IsOf(job, slot.RepositoryId, null));
                lastStart = slot.State?.LastRun?.Started is DateTime started ? Local(AsUtc(started)) : null;
                nudged = _nudges.TryGetValue((slot.RepositoryId, job.Kind), out var at) && at <= now;
            }
            // Queued or running (asked for, or when the repository was opened): its entry tells it, and when it ends, its next run.
            if (live)
            {
                SetSlot(slot, EnumJobState.Ready, null);
                return;
            }

            var nowLocal = Local(now);
            var schedule = settings.Schedule;
            var inWindow = JobScheduleRules.InWindow(schedule, nowLocal);
            if ((nudged && inWindow) || JobScheduleRules.IsDue(schedule, lastStart, nowLocal))
            {
                if (IsStopping)
                    return;
                lock (_lock)
                    _nudges.Remove((slot.RepositoryId, job.Kind));
                SetSlot(slot, EnumJobState.Ready, null);
                EnqueueCore(slot.RepositoryId, job.Kind, null, null, null, null, automatic: true);
                return;
            }

            var due = JobScheduleRules.NextDue(schedule, lastStart, nowLocal);
            if (due == null)
                SetSlot(slot, EnumJobState.Waiting, JobTexts.NoSchedule);
            else if (due <= nowLocal || nudged)
                SetSlot(slot, EnumJobState.Waiting, JobTexts.OutsideWindow(schedule));
            else
                SetSlot(slot, EnumJobState.Scheduled, JobTexts.Due(due.Value), Utc(due.Value));
        }
        catch (Exception ex)
        {
            _options.Logger?.LogError(ex, "The job engine could not look at {kind} in the repository {repository}.", job.Kind, slot.RepositoryId);
            SetSlot(slot, EnumJobState.Waiting, string.Format(ServiceTexts.JobEngine_ItCouldNotBeLookedAt, ex.Message));
        }
    }

    // The settings and the state of a periodic job, read again every Refresh (the installation's ones: the defaults of the kind).
    private async Task ReadIfStaleAsync(Slot slot, DateTime now)
    {
        lock (_lock)
            if (slot.ReadAt != null && now - slot.ReadAt < _options.Refresh)
                return;

        JobSettingsDto settings;
        JobStateDto state;
        string condition = null;
        if (slot.RepositoryId is Guid repositoryId)
            (settings, state, condition) = await WithServiceAsync(repositoryId, async service => (
                (await KntJobsState.ReadSettingsAsync(service).ConfigureAwait(false)).For(slot.Job.Kind, slot.Job.DefaultSettings),
                (await KntJobsState.ReadStateAsync(service, slot.Job.Kind).ConfigureAwait(false)).State,
                slot.Job is IKntJobServiceCondition conditioned ? await ConditionAsync(conditioned, service).ConfigureAwait(false) : null))
                .ConfigureAwait(false);
        else
        {
            settings = new JobsSettingsDto().For(slot.Job.Kind, slot.Job.DefaultSettings);
            lock (_lock)
                state = slot.State ?? new JobStateDto { Kind = slot.Job.Kind };
        }

        lock (_lock)
        {
            // A run with nothing to do is only kept in memory (T12): the last run is the newest of both.
            if (slot.State?.LastRun is { } remembered && (state.LastRun == null || remembered.Started > state.LastRun.Started))
                state.LastRun = remembered;
            slot.Settings = settings;
            slot.State = state;
            slot.Condition = condition;
            slot.ReadAt = now;
        }
    }

    // What an IKntJobServiceCondition says; if it fails, the job cannot run here (said with the error), and it is asked again at the next read.
    private async Task<string> ConditionAsync(IKntJobServiceCondition job, IKntService service)
    {
        try
        {
            return await job.CannotRunAsync(service).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _options.Logger?.LogWarning(ex, "The job engine could not ask {kind} whether it can run.", (job as IKntJob)?.Kind);
            return string.Format(ServiceTexts.JobEngine_ItCouldNotBeLookedAt, ex.Message);
        }
    }

    // Takes or renews the lease (at each tick: it is sticky); false, with the slot waiting, if another installation holds it.
    private async Task<bool> TakeLeaseAsync(Slot slot, DateTime now)
    {
        var me = Holder;
        // Mine and with half of its time left: nobody can take it, and it is not written again yet (T33).
        lock (_lock)
            if (slot.HasLease && !LeaseRules.NeedsRenewal(slot.State?.Lease, me, now))
                return true;
        var (written, current) = await WithServiceAsync(slot.RepositoryId!.Value, async service =>
        {
            var taken = await KntJobsState.UpdateStateAsync(service, slot.Job.Kind, state =>
            {
                if (!LeaseRules.CanTake(state.Lease, me, now))
                    return null;
                state.Lease = LeaseRules.Take(me, now);
                return state;
            }).ConfigureAwait(false);
            return (taken, taken != null ? null : (await KntJobsState.ReadStateAsync(service, slot.Job.Kind).ConfigureAwait(false)).State);
        }).ConfigureAwait(false);

        if (written != null)
        {
            lock (_lock)
            {
                written.LastRun = Newest(written.LastRun, slot.State?.LastRun);
                slot.State = written;
                slot.HasLease = true;
            }
            return true;
        }

        lock (_lock)
        {
            slot.State = current;
            slot.HasLease = false;
        }
        SetSlot(slot, EnumJobState.Waiting, LeaseRules.IsHeldByAnother(current.Lease, me, now) ? JobTexts.HeldBy(current.Lease, me)
            : ServiceTexts.JobEngine_ItsLeaseCouldNotBeWritten);
        return false;
    }

    private async Task ReleaseLeaseAsync(Slot slot)
    {
        var me = Holder;
        try
        {
            await WithServiceAsync(slot.RepositoryId!.Value, service => KntJobsState.UpdateStateAsync(service, slot.Job.Kind, state =>
            {
                if (!LeaseRules.IsMine(state.Lease, me))
                    return null;
                state.Lease = null;
                return state;
            })).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _options.Logger?.LogWarning(ex, "The lease of {kind} in the repository {repository} could not be released.", slot.Job.Kind, slot.RepositoryId);
        }
        lock (_lock)
            slot.HasLease = false;
    }

    // The progress of the running periodic jobs, in their state every Heartbeat (another installation sees how they go).
    private async Task HeartbeatsAsync(DateTime now)
    {
        List<Entry> beating;
        lock (_lock)
        {
            beating = _live.Where(e => e.State == EnumJobState.Running && e.Job.Traits.Periodic && e.RepositoryId != null
                && now - e.LastHeartbeat >= _options.Heartbeat).ToList();
            foreach (var entry in beating)
                entry.LastHeartbeat = now;
        }

        foreach (var entry in beating)
        {
            JobProgressDto progress;
            lock (_lock)
                progress = new JobProgressDto
                {
                    Done = entry.Done, Total = entry.Total, Text = entry.Text, At = now, InstallationId = _host.InstallationId, Computer = _host.Computer
                };
            try
            {
                await WithServiceAsync(entry.RepositoryId!.Value, service => KntJobsState.UpdateStateAsync(service, entry.Job.Kind, state =>
                {
                    state.Progress = progress;
                    return state;
                })).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _options.Logger?.LogWarning(ex, "The progress of {kind} in the repository {repository} could not be written.", entry.Job.Kind, entry.RepositoryId);
            }
        }
    }

    #endregion

    #region Queue and lanes

    private Guid EnqueueCore(Guid? repositoryId, string kind, object request, string owner, string userName, EnumJobPriority? priority,
        bool automatic)
    {
        var job = TypeOf(kind);
        if (!job.Traits.RunsOn.HasFlag(_host.Kind))
            throw new InvalidOperationException($"The job {job.Kind} does not run on this host.");
        if (job.Traits.Scope == EnumJobScope.Repository && repositoryId == null)
            throw new ArgumentException($"The job {job.Kind} is of a repository.", nameof(repositoryId));
        if (job.Traits.Scope == EnumJobScope.Installation)
            repositoryId = null;

        Entry entry;
        bool added;
        lock (_lock)
        {
            if (_stopping)
                throw new InvalidOperationException("The job engine is stopping.");

            entry = _live.FirstOrDefault(e => e.IsOf(job, repositoryId, owner));
            added = entry == null;
            if (added)
            {
                entry = new Entry
                {
                    Job = job, RepositoryId = repositoryId, Owner = owner, UserName = userName, Request = request, Automatic = automatic,
                    Priority = automatic ? job.Traits.Priority : priority ?? EnumJobPriority.Interactive,
                    Arrival = ++_sequence, Enqueued = UtcNow
                };
                _live.Add(entry);
            }
            else if (!automatic)
            {
                // A person asks for what was there: it is theirs now, and as urgent as they ask (while it is queued).
                entry.Automatic = false;
                entry.UserName ??= userName;
                if (entry.State == EnumJobState.Ready && priority is { } asked && asked < entry.Priority)
                    entry.Priority = asked;
            }
        }

        if (added)
            Publish(entry);
        Schedule();
        return entry.JobId;
    }

    // The planner (JobScheduler.Next): what starts now in each lane and who is asked to yield.
    private void Schedule()
    {
        var starting = new List<Entry>();
        var yielding = new List<Entry>();
        lock (_lock)
        {
            if (_stopping)
                return;
            var queued = _live.Where(e => e.State == EnumJobState.Ready)
                .Select(e => new JobScheduler.Queued(e.JobId, e.Job.Traits.Lane, e.Priority, e.Arrival)).ToList();
            var running = _live.Where(e => e.State == EnumJobState.Running)
                .Select(e => new JobScheduler.Running(e.JobId, e.Job.Traits.Lane, e.Priority, e.StartedSequence, e.Yield.IsCancellationRequested))
                .ToList();
            var decision = JobScheduler.Next(queued, running, _options.Lanes, _personsUsingModel > 0);

            foreach (var entry in decision.Start.Select(id => _live.First(e => e.JobId == id)))
            {
                entry.State = EnumJobState.Running;
                entry.Started = UtcNow;
                entry.StartedSequence = ++_sequence;
                entry.LastHeartbeat = entry.Started.Value;
                starting.Add(entry);
            }
            yielding.AddRange(decision.Yield.Select(id => _live.First(e => e.JobId == id)));
        }

        foreach (var entry in yielding)
            TryCancel(entry.Yield);
        foreach (var entry in starting)
        {
            Publish(entry);
            Launch(entry);
        }
    }

    private void Launch(Entry entry)
    {
        var task = Task.Run(() => RunAsync(entry));
        lock (_lock)
            _running.Add(task);
        task.ContinueWith(t =>
        {
            lock (_lock)
                _running.Remove(t);
        }, TaskScheduler.Default);
    }

    private async Task RunAsync(Entry entry)
    {
        CultureInfo.CurrentUICulture = entry.UiCulture;
        KntJobOutcome outcome;
        JobSettingsDto settings = null;
        IKntService service = null;
        try
        {
            settings = SettingsOf(entry);
            // The user who asked for it, or whose work caused it (EnqueueAutomatic); the scheduled ones have none.
            service = entry.RepositoryId is Guid repositoryId ? _host.CreateService(repositoryId, entry.UserName) : null;
            // Where it runs, for what the job does with its service (stage 3a, A4: the maintenance commands check that this installation
            // holds the lease). The desktop app's services already have it.
            if (service != null)
                service.JobHost ??= _host;
            var context = new KntJobContext(entry.JobId, entry.RepositoryId, entry.Owner, entry.Automatic, service, settings, entry.Request, _host,
                entry.Cancel.Token, entry.Yield.Token, (done, total, text) => Report(entry, done, total, text));
            outcome = await entry.Job.RunAsync(context).ConfigureAwait(false) ?? KntJobOutcome.NothingToDo();
        }
        catch (OperationCanceledException) when (entry.Cancel.IsCancellationRequested)
        {
            outcome = KntJobOutcome.Canceled();
        }
        catch (OperationCanceledException) when (entry.Yield.IsCancellationRequested)
        {
            outcome = KntJobOutcome.MoreWork();
        }
        catch (Exception ex)
        {
            _options.Logger?.LogError(ex, "The job {kind} of the repository {repository} failed.", entry.Job.Kind, entry.RepositoryId);
            outcome = KntJobOutcome.Failed(ex.Message);
        }

        // Canceled while it was yielding its place: canceled (what it did is kept, and noted).
        if (outcome.Result == EnumJobRunResult.MoreWork && entry.Cancel.IsCancellationRequested)
            outcome = outcome with { Result = EnumJobRunResult.Canceled };

        try
        {
            // Its row in the history (T43), with the service it ran with, before releasing it. It never fails the run.
            if (service != null && entry.RepositoryId != null)
                await KntHistory.NoteJobRunAsync(service, new JobLogRules.JobRun(entry.Job.Kind, outcome.Result, outcome.Message, outcome.Items,
                    outcome.Failures, _host.InstallationId, _host.Computer, _host.Kind, entry.Automatic ? null : entry.UserName),
                    outcome.Notes).ConfigureAwait(false);
        }
        finally
        {
            Release(service);
        }

        await EndRunAsync(entry, outcome, settings).ConfigureAwait(false);
    }

    // MoreWork: back to the end of its queue (it yielded or reached its limit). Any other: finished, and its last run written.
    private async Task EndRunAsync(Entry entry, KntJobOutcome outcome, JobSettingsDto settings)
    {
        var now = UtcNow;
        bool again;
        DateTime started;
        lock (_lock)
        {
            started = entry.Started ?? now;
            entry.Outcome = outcome;
            again = outcome.Result == EnumJobRunResult.MoreWork && !_stopping;
            if (again)
            {
                entry.State = EnumJobState.Ready;
                entry.Arrival = ++_sequence;
                entry.Started = null;
                entry.Yield.Dispose();
                entry.Yield = new CancellationTokenSource();
            }
            else
                Finish(entry, outcome);
        }

        Publish(entry);
        if (!again)
        {
            if (entry.Job.Traits.Periodic)
                await WriteLastRunAsync(entry, outcome, settings, started, now).ConfigureAwait(false);
            entry.Completion.TrySetResult(outcome);
        }
        Schedule();
    }

    // Out of the live table, with its state from its outcome (under the lock).
    private void Finish(Entry entry, KntJobOutcome outcome)
    {
        entry.Outcome = outcome;
        entry.State = outcome.Result switch
        {
            EnumJobRunResult.Failed => EnumJobState.Failed,
            EnumJobRunResult.Canceled => EnumJobState.Canceled,
            _ => EnumJobState.Completed
        };
        entry.Ended = UtcNow;
        _live.Remove(entry);
        _finished.AddFirst(entry);
        while (_finished.Count > Math.Max(1, _options.KeepFinished))
            _finished.RemoveLast();
    }

    // The last run of a periodic job: in memory (its schedule counts it before the next read) and, for a repository, in its state.
    private async Task WriteLastRunAsync(Entry entry, KntJobOutcome outcome, JobSettingsDto settings, DateTime started, DateTime ended)
    {
        var run = new JobRunDto
        {
            Started = started, Ended = ended, Result = outcome.Result, Message = outcome.Message, Items = outcome.Items, Failures = outcome.Failures,
            InstallationId = _host.InstallationId, Computer = _host.Computer
        };
        var dueLocal = settings?.Schedule == null ? null : JobScheduleRules.NextDue(settings.Schedule, Local(started), Local(ended));
        var nextDue = dueLocal is DateTime due ? Utc(due) : (DateTime?)null;

        Slot slot;
        lock (_lock)
            if (_slots.TryGetValue((entry.RepositoryId, entry.Job.Kind), out slot))
            {
                slot.State ??= new JobStateDto { Kind = entry.Job.Kind };
                slot.State.LastRun = run;
                slot.State.NextDue = nextDue;
                slot.State.Progress = null;
            }
        // Nothing to do: only in memory (T12; the alarms would write every minute in each repository), unless a heartbeat wrote its progress.
        bool write;
        lock (_lock)
            write = outcome.Result != EnumJobRunResult.NothingToDo || entry.LastHeartbeat > started;
        try
        {
            if (write && entry.RepositoryId is Guid repositoryId)
                await WithServiceAsync(repositoryId, service => KntJobsState.UpdateStateAsync(service, entry.Job.Kind, state =>
                {
                    state.LastRun = run;
                    state.NextDue = nextDue;
                    state.Progress = null;
                    return state;
                })).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _options.Logger?.LogWarning(ex, "The last run of {kind} in the repository {repository} could not be written.", entry.Job.Kind, entry.RepositoryId);
        }

        // Written: the screens see when it is due at once, not at the next tick (unless a tick said something else meanwhile).
        if (slot != null && dueLocal is DateTime next && nextDue > ended)
            SetSlot(slot, EnumJobState.Scheduled, JobTexts.Due(next), nextDue, onlyIfReady: true);
    }

    private void Report(Entry entry, int done, int total, string text)
    {
        bool publish;
        lock (_lock)
        {
            entry.Done = done;
            entry.Total = total;
            entry.Text = text;
            var now = UtcNow;
            publish = now - entry.LastProgressEvent >= TimeSpan.FromSeconds(1.0 / Math.Max(1, _options.MaxProgressEventsPerSecond));
            if (publish)
                entry.LastProgressEvent = now;
        }
        if (publish)
            Publish(entry);
    }

    private JobSettingsDto SettingsOf(Entry entry)
    {
        lock (_lock)
            return _slots.TryGetValue((entry.RepositoryId, entry.Job.Kind), out var slot) && slot.Settings != null
                ? slot.Settings.Copy()
                : new JobsSettingsDto().For(entry.Job.Kind, entry.Job.DefaultSettings);
    }

    #endregion

    #region Snapshots and events

    private JobSnapshotDto SnapshotOf(Entry entry)
    {
        int? position = null;
        if (entry.State == EnumJobState.Ready)
            position = JobScheduler.InOrder(_live.Where(e => e.State == EnumJobState.Ready && e.Job.Traits.Lane == entry.Job.Traits.Lane)
                    .Select(e => new JobScheduler.Queued(e.JobId, e.Job.Traits.Lane, e.Priority, e.Arrival)))
                .Select((q, index) => (q.JobId, index))
                .First(q => q.JobId == entry.JobId).index + 1;

        var waitsForPerson = entry.State == EnumJobState.Ready && _personsUsingModel > 0 && entry.Job.Traits.Lane == EnumJobLane.Ai
            && entry.Priority != EnumJobPriority.Interactive;
        return new JobSnapshotDto
        {
            JobId = entry.JobId, Kind = entry.Job.Kind, RepositoryId = entry.RepositoryId, Owner = entry.Owner,
            RequestedBy = entry.Automatic ? null : entry.UserName, Priority = entry.Priority,
            Lane = entry.Job.Traits.Lane, State = waitsForPerson ? EnumJobState.Waiting : entry.State,
            Reason = waitsForPerson ? JobTexts.PersonUsingModel : position is int p ? JobTexts.Queued(p) : null,
            QueuePosition = position, Automatic = entry.Automatic, Done = entry.Done, Total = entry.Total, Text = entry.Text,
            Enqueued = entry.Enqueued, Started = entry.Started, Ended = entry.Ended, Result = entry.Outcome?.Result, Message = entry.Outcome?.Message
        };
    }

    private JobSnapshotDto SnapshotOf(Slot slot) => new()
    {
        JobId = slot.Id, Kind = slot.Job.Kind, RepositoryId = slot.RepositoryId, Priority = slot.Job.Traits.Priority, Lane = slot.Job.Traits.Lane,
        State = slot.View, Reason = slot.Reason, Automatic = true, NextDue = slot.NextDue,
        Started = slot.State?.LastRun?.Started, Ended = slot.State?.LastRun?.Ended, Result = slot.State?.LastRun?.Result,
        Message = slot.State?.LastRun?.Message
    };

    private void SetSlot(Slot slot, EnumJobState view, string reason, DateTime? nextDue = null, bool onlyIfReady = false)
    {
        JobSnapshotDto snapshot = null;
        lock (_lock)
        {
            if (onlyIfReady && slot.View != EnumJobState.Ready)
                return;
            var changed = slot.View != view || slot.Reason != reason || slot.NextDue != nextDue;
            slot.View = view;
            slot.Reason = reason;
            slot.NextDue = nextDue;
            // While it is queued or running, its entry tells it.
            if (changed && view != EnumJobState.Ready)
                snapshot = SnapshotOf(slot);
        }
        if (snapshot != null)
            Raise(snapshot);
    }

    private void Publish(Entry entry)
    {
        JobSnapshotDto snapshot;
        lock (_lock)
            snapshot = SnapshotOf(entry);
        Raise(snapshot);
    }

    private void Raise(JobSnapshotDto snapshot)
    {
        var handlers = Changed;
        if (handlers == null)
            return;
        foreach (Action<JobSnapshotDto> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(snapshot);
            }
            catch (Exception ex)
            {
                _options.Logger?.LogWarning(ex, "A listener of the job engine failed.");
            }
        }
    }

    #endregion

    #region Helpers

    private bool IsStopping
    {
        get { lock (_lock) return _stopping; }
    }

    // A service of the system for a repository, released after its use.
    private async Task<T> WithServiceAsync<T>(Guid repositoryId, Func<IKntService, Task<T>> use)
    {
        var service = _host.CreateService(repositoryId, null);
        try
        {
            return await use(service).ConfigureAwait(false);
        }
        finally
        {
            Release(service);
        }
    }

    private void Release(IKntService service)
    {
        if (service == null)
            return;
        try
        {
            _host.ReleaseService(service);
        }
        catch (Exception ex)
        {
            _options.Logger?.LogWarning(ex, "The job engine could not release a service.");
        }
    }

    private static JobRunDto Newest(JobRunDto stored, JobRunDto remembered) =>
        remembered != null && (stored == null || remembered.Started > stored.Started) ? remembered : stored;

    private IKntJob TypeOf(string kind)
    {
        lock (_lock)
            return kind != null && _types.TryGetValue(kind, out var job) ? job : throw new ArgumentException($"The job {kind} is not registered.", nameof(kind));
    }

    private DateTime UtcNow => _options.Clock.GetUtcNow().UtcDateTime;

    private DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _options.Clock.LocalTimeZone);

    private DateTime Utc(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        var zone = _options.Clock.LocalTimeZone;
        // A time that does not exist (the hour skipped when the clocks go forward): the one after it.
        return zone.IsInvalidTime(unspecified) ? TimeZoneInfo.ConvertTimeToUtc(unspecified.AddHours(1), zone) : TimeZoneInfo.ConvertTimeToUtc(unspecified, zone);
    }

    private static DateTime AsUtc(DateTime time) => time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : DateTime.SpecifyKind(time, DateTimeKind.Utc);

    private static void TryCancel(CancellationTokenSource source)
    {
        try
        {
            source?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static async Task IgnoringErrors(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch
        {
            // Stopping: what failed was already logged by its job.
        }
    }

    private sealed class PersonTurn : IDisposable
    {
        private KntJobEngine _engine;

        public PersonTurn(KntJobEngine engine) => _engine = engine;

        public void Dispose()
        {
            var engine = Interlocked.Exchange(ref _engine, null);
            if (engine == null)
                return;
            lock (engine._lock)
                engine._personsUsingModel--;
            engine.Schedule();
        }
    }

    #endregion
}
