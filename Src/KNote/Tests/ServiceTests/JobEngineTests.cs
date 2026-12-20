using KNote.Model;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// KntJobEngine (KNote's job engine, T.1) with deterministic fake jobs (TestJob) and a clock moved by hand: the lanes, the urgencies,
/// yielding, MoreWork, canceling, failures, one job for each key, a person using the model, the nudges and the events; and, with real
/// repositories, the periodic jobs (their schedule and their last run in JOBS/STATE), the heartbeat and the lease between two engines
/// on the same database (two installations), which only one of them does.
/// </summary>
[TestClass]
public class JobEngineTests
{
    private static readonly DateTime Start = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Repository = Guid.NewGuid();

    private readonly List<KntJobEngine> engines = new();
    private readonly List<IDisposable> disposables = new();
    private ManualClock clock = null!;

    [TestInitialize]
    public void TestInitialize() => clock = new ManualClock(Start);

    [TestCleanup]
    public async Task TestCleanup()
    {
        foreach (var engine in engines)
            await engine.StopAsync();
        foreach (var disposable in disposables.AsEnumerable().Reverse())
            disposable.Dispose();
    }

    // An engine with a repository without database (the jobs that are not periodic do not use it).
    private (KntJobEngine Engine, TestJobHost Host) NewEngine(params IKntJob[] jobs)
    {
        var host = new TestJobHost("desktop-1");
        host.Add(Repository, null!);
        return (Register(new KntJobEngine(host, new KntJobEngineOptions { Clock = clock }), jobs), host);
    }

    private KntJobEngine Register(KntJobEngine engine, params IKntJob[] jobs)
    {
        foreach (var job in jobs)
            engine.Register(job);
        engines.Add(engine);
        return engine;
    }

    private KntService NewService(RepositoryTestDatabase db, string orm)
    {
        var service = new KntService(db.CreateRepository(orm), activateMessageBroker: false) { HistoryOrigin = EnumHistoryOrigin.KNote };
        disposables.Add(service);
        return service;
    }

    private RepositoryTestDatabase NewDatabase()
    {
        var db = new RepositoryTestDatabase();
        disposables.Insert(0, db);
        return db;
    }

    #region The language of the interface

    [TestMethod]
    public async Task AJob_RunsInTheLanguageOfWhoAskedForIt()
    {
        string? language = null;
        var report = new TestJob("Report", EnumJobLane.Light);
        report.RunImpl = _ =>
        {
            language = System.Globalization.CultureInfo.CurrentUICulture.Name;
            return Task.FromResult(KntJobOutcome.Done(1));
        };
        var (engine, _) = NewEngine(report);

        Guid jobId;
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("es");
            jobId = engine.Enqueue(Repository, "Report");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentUICulture = previous;
        }
        await engine.CompletionAsync(jobId).Within();

        Assert.AreEqual("es", language);
    }

    #endregion

    #region Lanes, urgencies and yielding

    [TestMethod]
    public async Task ABusyAiLane_DoesNotStopTheLightOne()
    {
        var summary = new TestJob("Summary", EnumJobLane.Ai, EnumJobPriority.Interactive);
        var purge = new TestJob("Purge", EnumJobLane.Light);
        purge.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(3));
        var (engine, _) = NewEngine(summary, purge);

        var summaryId = engine.Enqueue(Repository, "Summary");
        await summary.WhenStarted().Within();
        var purgeOutcome = await engine.CompletionAsync(engine.Enqueue(Repository, "Purge")).Within();

        Assert.AreEqual(EnumJobRunResult.Done, purgeOutcome.Result);
        Assert.AreEqual(EnumJobState.Running, engine.Get(summaryId).State, "the summary goes on");
        summary.Release();
        Assert.AreEqual(EnumJobRunResult.Done, (await engine.CompletionAsync(summaryId).Within()).Result);
    }

    [TestMethod]
    public async Task OneAtATimeInALane_AndAnInteractiveJobNeverYields()
    {
        var first = new TestJob("First", priority: EnumJobPriority.Interactive);
        var second = new TestJob("Second", priority: EnumJobPriority.Interactive, log: first.Log);
        var (engine, _) = NewEngine(first, second);

        var firstId = engine.Enqueue(Repository, "First");
        await first.WhenStarted().Within();
        var secondId = engine.Enqueue(Repository, "Second");

        Assert.AreEqual((EnumJobState.Ready, 1), (engine.Get(secondId).State, engine.Get(secondId).QueuePosition));
        Assert.IsFalse(first.LastContext!.Yield.IsCancellationRequested);
        first.Release();
        await second.WhenStarted().Within();
        second.Release();
        await engine.CompletionAsync(secondId).Within();
        CollectionAssert.AreEqual(new[] { "First start", "First end", "Second start", "Second end" }, first.Log);
        Assert.AreEqual(EnumJobState.Completed, engine.Get(firstId).State);
    }

    [TestMethod]
    public async Task AMaintenanceJob_YieldsAfterItsUnit_AndGoesOnAfterTheMoreUrgentOne()
    {
        var log = new List<string>();
        var steps = new SemaphoreSlim(0);
        var done = 0;
        var index = new TestJob("Index", log: log);
        index.RunImpl = async context =>
        {
            while (done < 2)
            {
                await steps.WaitAsync(context.Cancel);
                done++;
                log.Add($"unit {done}");
                if (done < 2 && context.Yield.IsCancellationRequested)
                    return KntJobOutcome.MoreWork(1);
            }
            return KntJobOutcome.Done(done);
        };
        var summary = new TestJob("Summary", priority: EnumJobPriority.Interactive, log: log);
        var (engine, _) = NewEngine(index, summary);

        var indexId = engine.Enqueue(Repository, "Index", priority: EnumJobPriority.Maintenance);
        await index.WhenStarted().Within();
        var summaryId = engine.Enqueue(Repository, "Summary");
        Assert.IsTrue(index.LastContext!.Yield.IsCancellationRequested, "asked to yield");
        Assert.AreEqual(EnumJobState.Ready, engine.Get(summaryId).State, "it waits for the unit of work");

        steps.Release();
        await summary.WhenStarted().Within();
        Assert.AreEqual(EnumJobState.Ready, engine.Get(indexId).State, "back to the queue");
        summary.Release();
        await engine.CompletionAsync(summaryId).Within();
        steps.Release();

        Assert.AreEqual(EnumJobRunResult.Done, (await engine.CompletionAsync(indexId).Within()).Result);
        Assert.AreEqual(2, index.Runs);
        CollectionAssert.AreEqual(new[] { "Index start", "unit 1", "Index end", "Summary start", "Summary end", "Index start", "unit 2", "Index end" }, log);
    }

    [TestMethod]
    public async Task MoreWork_GoesBackToTheEndOfTheQueue()
    {
        var log = new List<string>();
        var a = new TestJob("A", log: log);
        var b = new TestJob("B", log: log);
        var gate = new TaskCompletionSource();
        var aRuns = 0;
        a.RunImpl = async _ =>
        {
            await gate.Task;
            return ++aRuns == 1 ? KntJobOutcome.MoreWork(1) : KntJobOutcome.Done(1);
        };
        b.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        var (engine, _) = NewEngine(a, b);

        var aId = engine.Enqueue(Repository, "A", priority: EnumJobPriority.Maintenance);
        var bId = engine.Enqueue(Repository, "B", priority: EnumJobPriority.Maintenance);
        gate.SetResult();
        await engine.CompletionAsync(aId).Within();
        await engine.CompletionAsync(bId).Within();

        CollectionAssert.AreEqual(new[] { "A start", "A end", "B start", "B end", "A start", "A end" }, log);
    }

    [TestMethod]
    public async Task APersonUsingTheModel_MakesTheAiLaneYield_AndWaitUntilTheTurnEnds()
    {
        var index = new TestJob("Index");
        index.RunImpl = async context =>
        {
            using var either = CancellationTokenSource.CreateLinkedTokenSource(context.Cancel, context.Yield);
            await Task.Delay(Timeout.Infinite, either.Token).ContinueWith(_ => { });
            return KntJobOutcome.MoreWork();
        };
        var (engine, _) = NewEngine(index);

        var indexId = engine.Enqueue(Repository, "Index", priority: EnumJobPriority.Maintenance);
        await index.WhenStarted().Within();
        index.ResetStarted();
        var turn = engine.PersonUsingModel();

        await JobTestWaits.Until(() => engine.Get(indexId).State == EnumJobState.Waiting, "the index waits for the person");
        Assert.AreEqual(JobTexts.PersonUsingModel, engine.Get(indexId).Reason);
        Assert.AreEqual(1, index.Runs);

        turn.Dispose();
        await index.WhenStarted().Within();
        Assert.AreEqual(2, index.Runs);
    }

    #endregion

    #region Canceling, failures and the queue

    [TestMethod]
    public async Task Canceling_AQueuedJob_TakesItOut_AndARunningOne_StopsIt()
    {
        var running = new TestJob("Running", priority: EnumJobPriority.Interactive);
        var queued = new TestJob("Queued", priority: EnumJobPriority.Interactive);
        var (engine, _) = NewEngine(running, queued);

        var runningId = engine.Enqueue(Repository, "Running");
        await running.WhenStarted().Within();
        var queuedId = engine.Enqueue(Repository, "Queued");

        Assert.IsTrue(engine.Cancel(queuedId));
        Assert.IsTrue(engine.Cancel(runningId));
        Assert.IsFalse(engine.Cancel(Guid.NewGuid()));

        Assert.AreEqual(EnumJobRunResult.Canceled, (await engine.CompletionAsync(queuedId).Within()).Result);
        Assert.AreEqual(EnumJobRunResult.Canceled, (await engine.CompletionAsync(runningId).Within()).Result);
        Assert.AreEqual((EnumJobState.Canceled, EnumJobState.Canceled), (engine.Get(queuedId).State, engine.Get(runningId).State));
        Assert.AreEqual(0, queued.Runs);
    }

    [TestMethod]
    public async Task AJobThatThrows_HasFailed_AndTheQueueGoesOn()
    {
        var broken = new TestJob("Broken", priority: EnumJobPriority.Interactive);
        broken.RunImpl = _ => throw new InvalidOperationException("The model is not there.");
        var next = new TestJob("Next", priority: EnumJobPriority.Interactive);
        next.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        var (engine, _) = NewEngine(broken, next);

        var brokenId = engine.Enqueue(Repository, "Broken");
        var nextId = engine.Enqueue(Repository, "Next");

        var failed = await engine.CompletionAsync(brokenId).Within();
        Assert.AreEqual((EnumJobRunResult.Failed, "The model is not there."), (failed.Result, failed.Message));
        Assert.AreEqual(EnumJobState.Failed, engine.Get(brokenId).State);
        Assert.AreEqual(EnumJobRunResult.Done, (await engine.CompletionAsync(nextId).Within()).Result);
    }

    [TestMethod]
    public async Task OneJobForEachRepositoryKindAndOwner_AndAPersonMakesItMoreUrgent()
    {
        var blocker = new TestJob("Blocker", priority: EnumJobPriority.Interactive);
        var summary = new TestJob("Summary");
        var (engine, _) = NewEngine(blocker, summary);
        engine.Enqueue(Repository, "Blocker");
        await blocker.WhenStarted().Within();

        var automatic = engine.Enqueue(Repository, "Summary", priority: EnumJobPriority.Idle);
        var again = engine.Enqueue(Repository, "Summary");
        var ofAna = engine.Enqueue(Repository, "Summary", owner: "ana");

        Assert.AreEqual(automatic, again);
        Assert.AreNotEqual(automatic, ofAna);
        Assert.AreEqual(EnumJobPriority.Interactive, engine.Get(automatic).Priority);
        Assert.ThrowsExactly<ArgumentException>(() => engine.Enqueue(Repository, "Unknown"));
        Assert.ThrowsExactly<ArgumentException>(() => engine.Enqueue(null, "Summary"));
        blocker.Release();
        summary.Release();
    }

    [TestMethod]
    public async Task Stopping_CancelsTheQueue_AndWaitsForWhatRuns()
    {
        var running = new TestJob("Running", priority: EnumJobPriority.Interactive);
        var queued = new TestJob("Queued", priority: EnumJobPriority.Interactive);
        var (engine, _) = NewEngine(running, queued);
        var runningId = engine.Enqueue(Repository, "Running");
        await running.WhenStarted().Within();
        var queuedId = engine.Enqueue(Repository, "Queued");

        await engine.StopAsync().Within();

        Assert.AreEqual(EnumJobRunResult.Canceled, (await engine.CompletionAsync(runningId)).Result);
        Assert.AreEqual(EnumJobRunResult.Canceled, (await engine.CompletionAsync(queuedId)).Result);
        Assert.AreEqual(0, queued.Runs);
        Assert.ThrowsExactly<InvalidOperationException>(() => engine.Enqueue(Repository, "Queued"));
    }

    #endregion

    #region Events and nudges

    [TestMethod]
    public async Task TheEvents_TellEachState_AndAtMostFourProgressesASecond()
    {
        var job = new TestJob("Job", priority: EnumJobPriority.Interactive);
        job.RunImpl = context =>
        {
            for (var i = 1; i <= 100; i++)
                context.Report(i, 100, $"Note {i}");
            return Task.FromResult(KntJobOutcome.Done(100));
        };
        var (engine, _) = NewEngine(job);
        var events = new List<JobSnapshotDto>();
        engine.Changed += snapshot => { lock (events) events.Add(snapshot); };

        await engine.CompletionAsync(engine.Enqueue(Repository, "Job")).Within();

        List<EnumJobState> states;
        lock (events)
            states = events.Select(e => e.State).Distinct().ToList();
        CollectionAssert.AreEqual(new[] { EnumJobState.Ready, EnumJobState.Running, EnumJobState.Completed }, states);
        Assert.IsTrue(events.Count(e => e.State == EnumJobState.Running && e.Total > 0) <= 4, "the clock did not move: one progress");
        Assert.AreEqual((100, "Note 100"), (events.Last().Done, events.Last().Text), "the last one tells where it ended");
    }

    [TestMethod]
    public async Task ANudge_RunsTheJobLater_AndAnotherOnePostponesIt()
    {
        var index = new TestJob("Index");
        index.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        var (engine, _) = NewEngine(index);

        engine.Nudge(Repository, "Index", TimeSpan.FromMinutes(5));
        clock.Advance(TimeSpan.FromMinutes(4));
        engine.Nudge(Repository, "Index", TimeSpan.FromMinutes(5));
        clock.Advance(TimeSpan.FromMinutes(2));
        await engine.TickAsync();
        Assert.AreEqual(0, index.Runs, "postponed by the second nudge");

        clock.Advance(TimeSpan.FromMinutes(4));
        await engine.TickAsync();
        await JobTestWaits.Until(() => index.Runs == 1, "the nudged run");
        Assert.IsTrue(index.LastContext!.Automatic);
    }

    #endregion

    #region Periodic jobs, heartbeat and lease (real repositories)

    private static JobSettingsDto Every(int minutes) => new() { Schedule = new JobScheduleDto { EveryMinutes = minutes } };

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task APeriodicJob_RunsWhenItIsDue_AndKeepsItsLastRunInTheRepository(string orm)
    {
        var db = NewDatabase();
        var service = NewService(db, orm);
        var purge = new TestJob("Purge", EnumJobLane.Light, periodic: true, defaultSettings: Every(15));
        purge.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(7, "Emptied 7 copies"));
        var host = new TestJobHost("desktop-1");
        host.Add(Repository, service);
        var engine = Register(new KntJobEngine(host, new KntJobEngineOptions { Clock = clock }), purge);

        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Any(s => s.Kind == "Purge" && s.State == EnumJobState.Scheduled), "the run and its state");

        var state = (await service.Jobs.GetStatesAsync()).Entity.Single();
        Assert.AreEqual(("Purge", EnumJobRunResult.Done, 7, "Emptied 7 copies"), (state.Kind, state.LastRun.Result, state.LastRun.Items, state.LastRun.Message));
        Assert.AreEqual(Start.AddMinutes(15), state.NextDue);
        Assert.AreEqual(Start.AddMinutes(15), engine.Snapshot().Single(s => s.Kind == "Purge").NextDue);

        clock.Advance(TimeSpan.FromMinutes(10));
        await engine.TickAsync();
        Assert.AreEqual(1, purge.Runs, "not due yet");
        clock.Advance(TimeSpan.FromMinutes(6));
        await engine.TickAsync();
        await JobTestWaits.Until(() => purge.Runs == 2, "the second run");
    }

    [TestMethod]
    public async Task APeriodicJob_TurnedOff_OrOffOnThisComputer_Waits_WithItsReason()
    {
        var db = NewDatabase();
        var service = NewService(db, "Dapper");
        var index = new TestJob("Index", EnumJobLane.Ai, periodic: true, defaultSettings: Every(15));
        var purge = new TestJob("Purge", EnumJobLane.Light, periodic: true, defaultSettings: Every(15));
        purge.RunImpl = _ => Task.FromResult(KntJobOutcome.NothingToDo());
        var host = new TestJobHost("desktop-1") { AutomaticWork = false };
        host.Add(Repository, service);
        var engine = Register(new KntJobEngine(host, new KntJobEngineOptions { Clock = clock }), index, purge);
        Assert.IsTrue((await service.Jobs.SaveSettingsAsync(new JobsSettingsDto
        {
            Jobs = { new JobSettingsDto { Kind = "Purge", Enabled = false, Schedule = new JobScheduleDto { EveryMinutes = 15 } } }
        })).IsValid);

        await engine.TickAsync();

        var snapshot = engine.Snapshot();
        Assert.AreEqual((EnumJobState.Waiting, JobTexts.OffOnThisComputer), (snapshot.Single(s => s.Kind == "Index").State, snapshot.Single(s => s.Kind == "Index").Reason),
            "the automatic work of the Ai lane, off on this computer (T1)");
        Assert.AreEqual(JobTexts.TurnedOff, snapshot.Single(s => s.Kind == "Purge").Reason);
        Assert.AreEqual(0, index.Runs + purge.Runs);

        // Asked for by a person, it runs.
        index.Release();
        index.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        Assert.AreEqual(EnumJobRunResult.Done, (await engine.CompletionAsync(engine.RunNow(Repository, "Index")).Within()).Result);
    }

    [TestMethod]
    public async Task ARunningPeriodicJob_WritesItsProgressEveryHeartbeat()
    {
        var db = NewDatabase();
        var service = NewService(db, "Dapper");
        var index = new TestJob("Index", periodic: true, defaultSettings: Every(15));
        var report = new TaskCompletionSource();
        index.RunImpl = async context =>
        {
            context.Report(120, 400, "Indexing");
            report.SetResult();
            await Task.Delay(Timeout.Infinite, context.Cancel);
            return KntJobOutcome.Done();
        };
        var host = new TestJobHost("server-1", EnumJobHosts.Server);
        host.Add(Repository, service);
        var engine = Register(new KntJobEngine(host, new KntJobEngineOptions { Clock = clock }), index);

        await engine.TickAsync();
        await report.Task.Within();
        clock.Advance(TimeSpan.FromMinutes(1));
        await engine.TickAsync();

        var progress = (await service.Jobs.GetStatesAsync()).Entity.Single().Progress;
        Assert.AreEqual((120, 400, "Indexing", "server-1"), (progress.Done, progress.Total, progress.Text, progress.InstallationId));
        Assert.AreEqual(Start.AddMinutes(1), progress.At);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TwoInstallations_OnTheSameDatabase_OnlyTheOneWithTheLeaseDoesIt_AndTheOtherTakesItWhenItExpires(string orm)
    {
        var db = NewDatabase();
        var (laptop, laptopJob) = Installation(db, orm, "laptop");
        var (desktop, desktopJob) = Installation(db, orm, "desktop");

        await laptop.TickAsync();
        await JobTestWaits.Until(() => laptop.Snapshot().Single().State == EnumJobState.Scheduled, "the laptop takes the lease and runs");
        Assert.AreEqual(1, laptopJob.Runs);
        await desktop.TickAsync();

        var waiting = desktop.Snapshot().Single();
        Assert.AreEqual((EnumJobState.Waiting, 0), (waiting.State, desktopJob.Runs));
        StringAssert.Contains(waiting.Reason, "Another computer keeps this job (PC-laptop, armando)");

        // The laptop hangs (no more ticks): its lease expires; a desktop app waits the margin and the extra wait.
        clock.Advance(LeaseRules.Duration + LeaseRules.ClockMargin);
        await desktop.TickAsync();
        Assert.AreEqual(0, desktopJob.Runs, "a desktop app waits more");
        clock.Advance(LeaseRules.DesktopExtraWait);
        await desktop.TickAsync();
        await JobTestWaits.Until(() => desktop.Snapshot().Single().State == EnumJobState.Scheduled, "the desktop app takes it");
        Assert.AreEqual(1, desktopJob.Runs);

        await laptop.TickAsync();
        Assert.AreEqual(1, laptopJob.Runs, "it lost its lease: it does not run again");
        StringAssert.Contains(laptop.Snapshot().Single().Reason, "PC-desktop");
    }

    [TestMethod]
    public async Task WithTheServerAndADesktopApp_TheServerTakesAnExpiredLeaseFirst_AndStoppingReleasesIt()
    {
        var db = NewDatabase();
        var (desktop, desktopJob) = Installation(db, "Dapper", "desktop");
        var (server, serverJob) = Installation(db, "Dapper", "server", EnumJobHosts.Server);

        await desktop.TickAsync();
        await JobTestWaits.Until(() => desktopJob.Runs == 1, "the desktop app holds it");
        // Ended (its row in the history and its state written), so that its state is not written after the Server's.
        await JobTestWaits.Until(() => desktop.Snapshot().Single().State == EnumJobState.Scheduled, "its run ended");
        await server.TickAsync();
        Assert.AreEqual(0, serverJob.Runs, "not even the Server takes a valid lease");

        clock.Advance(LeaseRules.Duration + LeaseRules.ClockMargin);
        await server.TickAsync();
        await JobTestWaits.Until(() => serverJob.Runs == 1, "the Server takes it at once");

        // The Server stops cleanly: its lease is released and the desktop app takes it at its next tick (when it is due again).
        await server.StopAsync();
        clock.Advance(TimeSpan.FromMinutes(1));
        await desktop.TickAsync();
        await JobTestWaits.Until(() => desktopJob.Runs == 2, "the desktop app again");
    }

    [TestMethod]
    public async Task Started_ItLooksAtOnce_AndAJobOfTheInstallation_RunsWithoutARepository()
    {
        var alarms = new TestJob("DesktopAlarms", EnumJobLane.Light, periodic: true, defaultSettings: Every(1), scope: EnumJobScope.Installation);
        alarms.RunImpl = context => Task.FromResult(context.RepositoryId == null && context.Service == null ? KntJobOutcome.Done(2) : KntJobOutcome.Failed("A repository"));
        var host = new TestJobHost("desktop-1");
        var engine = Register(new KntJobEngine(host, new KntJobEngineOptions { Tick = TimeSpan.FromMilliseconds(50) }), alarms);

        engine.Start();

        await JobTestWaits.Until(() => alarms.Runs >= 1, "the first tick, at once");
        var snapshot = engine.Snapshot().Single();
        await JobTestWaits.Until(() => engine.Snapshot().Single().Result == EnumJobRunResult.Done, "its last run");
        Assert.IsNull(snapshot.RepositoryId);
        Assert.AreEqual(1, alarms.Runs, "every minute, not at each tick");
    }

    [TestMethod]
    public async Task AJobThatRunsOnOpen_RunsWhenARepositoryAppears_OnceForEachOne()
    {
        var purge = new TestJob("Purge", EnumJobLane.Light, runOnOpen: true);
        purge.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        var (engine, host) = NewEngine(purge);

        await engine.TickAsync();
        await JobTestWaits.Until(() => purge.Runs == 1, "the repository of the start");
        await engine.TickAsync();
        var other = Guid.NewGuid();
        host.Add(other, null!);
        await engine.TickAsync();

        await JobTestWaits.Until(() => purge.Runs == 2, "the repository opened later");
        Assert.AreEqual(other, purge.LastContext!.RepositoryId);
        Assert.IsTrue(purge.LastContext.Automatic);
        await engine.TickAsync();
        Assert.AreEqual(2, purge.Runs, "once for each one");
    }

    [TestMethod]
    public async Task ARunWithNothingToDo_IsOnlyRemembered_AndNotRepeatedAfterReadingTheStateAgain()
    {
        var db = NewDatabase();
        var service = NewService(db, "Dapper");
        var purge = new TestJob("Purge", EnumJobLane.Light, periodic: true,
            defaultSettings: new JobSettingsDto { Schedule = new JobScheduleDto { At = TimeSpan.FromHours(3) } });
        purge.RunImpl = _ => Task.FromResult(KntJobOutcome.NothingToDo());
        var host = new TestJobHost("desktop-1");
        host.Add(Repository, service);
        var engine = Register(new KntJobEngine(host, new KntJobEngineOptions { Clock = clock }), purge);

        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the missed run of 03:00");
        Assert.AreEqual(0, (await service.Jobs.GetStatesAsync()).Entity.Count, "nothing written (T12)");

        clock.Advance(TimeSpan.FromMinutes(5));
        await engine.TickAsync();
        Assert.AreEqual(1, purge.Runs, "the state read again does not forget the run");
        await JobTestWaits.Until(() => host.ServicesInUse == 0, "every service released");
    }

    #region T.3b: the tab Scheduled, the lease at half, the switch

    [TestMethod]
    public async Task TheLease_IsWrittenAgainOnlyWhenHalfOfItIsGone()
    {
        var db = NewDatabase();
        var service = NewService(db, "Dapper");
        var (engine, _) = Installation(db, "Dapper", "laptop", service: service);

        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the first run");
        var until = (await service.Jobs.GetStatesAsync()).Entity.Single().Lease.Until;
        Assert.AreEqual(Start + LeaseRules.Duration, until);

        clock.Advance(TimeSpan.FromMinutes(1));
        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the second run");
        Assert.AreEqual(until, (await service.Jobs.GetStatesAsync()).Entity.Single().Lease.Until, "T33: not written at each tick");

        clock.Advance(TimeSpan.FromMinutes(5));
        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the third run");
        Assert.AreEqual(Start.AddMinutes(6) + LeaseRules.Duration, (await service.Jobs.GetStatesAsync()).Entity.Single().Lease.Until,
            "renewed with half of it gone");
    }

    [TestMethod]
    public async Task TheSettingsSaved_AreReadAtOnce_WithRefresh()
    {
        var db = NewDatabase();
        var service = NewService(db, "Dapper");
        var purge = new TestJob("Purge", EnumJobLane.Light, periodic: true, defaultSettings: Every(15));
        purge.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        var host = new TestJobHost("desktop-1");
        host.Add(Repository, service);
        var engine = Register(new KntJobEngine(host, new KntJobEngineOptions { Clock = clock }), purge);
        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the first run");

        Assert.IsTrue((await service.Jobs.SaveSettingsAsync(new JobsSettingsDto
        {
            Jobs = { new JobSettingsDto { Kind = "Purge", Enabled = false, Schedule = new JobScheduleDto { EveryMinutes = 15 } } }
        })).IsValid);
        await engine.TickAsync();
        Assert.AreEqual(EnumJobState.Scheduled, engine.Snapshot().Single().State, "read again every 2 minutes");

        await engine.RefreshAsync(Repository);

        Assert.AreEqual((EnumJobState.Waiting, JobTexts.TurnedOff), (engine.Snapshot().Single().State, engine.Snapshot().Single().Reason));
    }

    [TestMethod]
    public void PeriodicKinds_AreThePeriodicJobsOfARepository_ThatRunHere()
    {
        var purge = new TestJob("Purge", EnumJobLane.Light, periodic: true, needsLease: true, defaultSettings: Every(15));
        var alarms = new TestJob("DesktopAlarms", EnumJobLane.Light, periodic: true, defaultSettings: Every(1), scope: EnumJobScope.Installation);
        var asked = new TestJob("Index");
        var (engine, _) = NewEngine(asked, purge, alarms);

        var periodic = engine.PeriodicKinds().Single();

        Assert.AreEqual(("Purge", true, 15), (periodic.Kind, periodic.NeedsLease, periodic.Defaults.Schedule.EveryMinutes));
    }

    [TestMethod]
    public async Task OffOnThisComputer_ANudgeOfTheAiLane_DoesNotRun_ButWhatKNoteAsksForAfterAPersonsWork_Does()
    {
        var index = new TestJob("Index");
        index.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        var (engine, host) = NewEngine(index);
        host.AutomaticWork = false;

        engine.Nudge(Repository, "Index", TimeSpan.FromMinutes(1));
        clock.Advance(TimeSpan.FromMinutes(2));
        await engine.TickAsync();
        await Task.Delay(100);
        Assert.AreEqual(0, index.Runs, "the automatic work of the Ai lane, off (T1)");

        Assert.AreEqual(EnumJobRunResult.Done, (await engine.CompletionAsync(engine.EnqueueAutomatic(Repository, "Index")).Within()).Result,
            "the index after a summary (T22)");
    }

    [TestMethod]
    public async Task TheHistoryPurge_HasALease_ButItsRunWhenARepositoryIsOpened_DoesNotWaitForIt()
    {
        var purge = new HistoryPurgeJob();
        Assert.IsTrue(purge.Traits.NeedsLease && purge.Traits.RunOnOpen, "T21");

        var db = NewDatabase();
        var (laptop, laptopJob) = Installation(db, "Dapper", "laptop");
        await laptop.TickAsync();
        await JobTestWaits.Until(() => laptopJob.Runs == 1, "the laptop holds the lease");

        var desktopJob = new TestJob("Index", EnumJobLane.Light, periodic: true, needsLease: true, defaultSettings: Every(1), runOnOpen: true);
        desktopJob.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        var host = new TestJobHost("desktop");
        host.Add(Repository, NewService(db, "Dapper"));
        var desktop = Register(new KntJobEngine(host, new KntJobEngineOptions { Clock = clock }), desktopJob);

        await desktop.TickAsync();
        await JobTestWaits.Until(() => desktopJob.Runs == 1, "its run when the repository is opened");
        await JobTestWaits.Until(() => desktop.Snapshot().Count() == 1 && desktop.Snapshot().All(s => s.State != EnumJobState.Running), "that run ended");
        clock.Advance(TimeSpan.FromMinutes(1));
        await desktop.TickAsync();
        await Task.Delay(100);
        Assert.AreEqual(1, desktopJob.Runs, "its schedule waits for the lease");
        StringAssert.Contains(desktop.Snapshot().Single().Reason, "PC-laptop");
    }

    #endregion

    // An installation with a periodic job with a lease, due every minute, on the shared database.
    private (KntJobEngine Engine, TestJob Job) Installation(RepositoryTestDatabase db, string orm, string id, EnumJobHosts kind = EnumJobHosts.Desktop,
        KntService? service = null)
    {
        var job = new TestJob("Index", EnumJobLane.Light, periodic: true, needsLease: true, defaultSettings: Every(1));
        job.RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1));
        var host = new TestJobHost(id, kind);
        host.Add(Repository, service ?? NewService(db, orm));
        return (Register(new KntJobEngine(host, new KntJobEngineOptions { Clock = clock }), job), job);
    }

    #endregion
}
