using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The maintenance of the semantic index (KNote Atlas, stage 3a, A1-A5, A8): IndexMaintenanceJob in the engine, with the fake embedding
/// model. Off by default; on, the installation that holds its lease brings the pending notes up to date in runs of MaxItems; the other one
/// waits, and so does one without the repository's model; its command only works with the job on and the lease here; saving a note nudges
/// it; and the searches, with the maintenance active, do not ask for the quick update and say who brings the notes up to date.
/// </summary>
[TestClass]
public class IndexMaintenanceJobTests
{
    private readonly List<KntJobEngine> engines = new();
    private readonly List<IDisposable> disposables = new();

    [TestCleanup]
    public async Task TestCleanup()
    {
        foreach (var engine in engines)
            await engine.StopAsync();
        foreach (var disposable in disposables.AsEnumerable().Reverse())
            disposable.Dispose();
    }

    private async Task<SemanticIndexFixture> NewFixtureAsync()
    {
        var fixture = await SemanticIndexFixture.CreateAsync();
        disposables.Add(fixture);
        return fixture;
    }

    // An installation with the maintenance registered (the real clock: the lease is checked against it by the searches).
    private (KntJobEngine Engine, TestJobHost Host) Installation(Guid repositoryId, IKntService service, string installationId,
        EnumJobHosts kind = EnumJobHosts.Desktop)
    {
        var host = new TestJobHost(installationId, kind);
        host.Add(repositoryId, service);
        service.JobHost = host;
        var engine = new KntJobEngine(host);
        engine.Register(new IndexMaintenanceJob());
        engines.Add(engine);
        return (engine, host);
    }

    // Another installation on the same database, with its own service.
    private KntService OtherService(SemanticIndexFixture fixture, IKntEmbeddingGenerators generators)
    {
        var service = new KntService(fixture.Db.CreateRepository("Dapper"), activateMessageBroker: false) { EmbeddingGenerators = generators };
        disposables.Add(service);
        return service;
    }

    private static async Task TurnOnAsync(IKntService service, int maxItems = 50, bool enabled = true)
    {
        var res = await service.Jobs.SaveSettingsAsync(new JobsSettingsDto
        {
            Jobs = { new JobSettingsDto
            {
                Kind = JobKinds.IndexMaintenance, Enabled = enabled, Schedule = new JobScheduleDto { EveryMinutes = 15 }, MaxItems = maxItems
            } }
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
    }

    private static async Task<JobStateDto?> StateAsync(IKntService service) =>
        (await service.Jobs.GetStatesAsync()).Entity.SingleOrDefault(s => s.Kind == JobKinds.IndexMaintenance);

    [TestMethod]
    public void TheJob_IsOfTheAiLane_WithLease_Periodic_InBothApps_AndOffByDefault()
    {
        var job = new IndexMaintenanceJob();

        Assert.AreEqual((EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Maintenance, true, true, EnumJobHosts.Both),
            (job.Traits.Scope, job.Traits.Lane, job.Traits.Priority, job.Traits.NeedsLease, job.Traits.Periodic, job.Traits.RunsOn));
        Assert.AreEqual((false, 15, 50), (job.DefaultSettings.Enabled, job.DefaultSettings.Schedule.EveryMinutes, job.DefaultSettings.MaxItems));
        Assert.AreEqual(TimeSpan.FromMinutes(5), IndexMaintenanceJob.NudgeDelay);
    }

    [TestMethod]
    public async Task Off_ItDoesNothing()
    {
        var fixture = await NewFixtureAsync();
        var note = await fixture.AddNoteAsync("Volcano", "Lava eruption.");
        var (engine, _) = Installation(Guid.NewGuid(), fixture.Service, "laptop");

        await engine.TickAsync();

        var slot = engine.Snapshot().Single();
        Assert.AreEqual((EnumJobState.Waiting, JobTexts.TurnedOff), (slot.State, slot.Reason));
        Assert.IsTrue(await fixture.IsPendingAsync(note.NoteId));
        Assert.IsNull((await StateAsync(fixture.Service))?.Lease);
    }

    [TestMethod]
    public async Task On_TheInstallationWithTheLease_IndexesInRunsOfItsLimit_AndTheOtherOneWaits()
    {
        var fixture = await NewFixtureAsync();
        var notes = new[]
        {
            await fixture.AddNoteAsync("Volcano", "Lava eruption."),
            await fixture.AddNoteAsync("Garden", "Tomatoes and lettuces."),
            await fixture.AddNoteAsync("Spectrum", "Keyboard membrane of a Spectrum.")
        };
        await TurnOnAsync(fixture.Service, maxItems: 2);
        var repositoryId = Guid.NewGuid();
        var (laptop, _) = Installation(repositoryId, fixture.Service, "laptop");

        // Each run ends as MoreWork while there is more (its entry goes back to the queue at once); the last one, with nothing left.
        var runs = new List<(EnumJobRunResult? Result, string Message)>();
        laptop.Changed += snapshot =>
        {
            if (snapshot.State is EnumJobState.Ready or EnumJobState.Completed && snapshot.Result != null)
                lock (runs)
                    runs.Add((snapshot.Result, snapshot.Message));
        };
        await laptop.TickAsync();
        await JobTestWaits.Until(() => laptop.Snapshot().Single().State == EnumJobState.Scheduled, "the runs end");
        lock (runs)
        {
            Assert.AreEqual((EnumJobRunResult.MoreWork, "2 notes indexed"), runs[0], "its limit: the rest, back to the queue at once");
            Assert.AreEqual(EnumJobRunResult.NothingToDo, runs[^1].Result);
        }
        foreach (var note in notes)
            Assert.IsFalse(await fixture.IsPendingAsync(note.NoteId), note.Topic);
        // The index did not exist: the maintenance created it, as «Create index».
        Assert.AreEqual(EnumSemanticIndexStatus.Ready, (await fixture.StatusAsync()).Status);
        Assert.AreEqual("laptop", (await StateAsync(fixture.Service))!.Lease!.InstallationId);
        var keeper = laptop.Keeper(repositoryId, JobKinds.IndexMaintenance);
        Assert.AreEqual(("laptop", true), (keeper.Lease?.InstallationId, keeper.Mine));

        // Nothing pending: NothingToDo.
        var nothing = await laptop.CompletionAsync(laptop.RunNow(repositoryId, JobKinds.IndexMaintenance)).Within();
        Assert.AreEqual(EnumJobRunResult.NothingToDo, nothing.Result);

        // The other installation waits, and its command is refused: the lease is not there.
        var desktopService = OtherService(fixture, fixture.Models);
        var (desktop, _) = Installation(repositoryId, desktopService, "desktop");
        await desktop.TickAsync();
        var waiting = desktop.Snapshot().Single();
        Assert.AreEqual(EnumJobState.Waiting, waiting.State);
        StringAssert.Contains(waiting.Reason, "Another computer keeps this job (PC-laptop, armando)");
        var refused = await desktopService.SemanticSearch.MaintainIndexAsync(new SemanticIndexMaintainRequest());
        Assert.IsFalse(refused.IsValid);
        StringAssert.Contains(refused.ErrorMessage, "PC-laptop");
        var seen = desktop.Keeper(repositoryId, JobKinds.IndexMaintenance);
        Assert.AreEqual(("laptop", false), (seen.Lease?.InstallationId, seen.Mine));
    }

    [TestMethod]
    public async Task WithoutTheRepositorysModelHere_ItDoesNotTakeTheLease()
    {
        var fixture = await NewFixtureAsync();
        await fixture.AddNoteAsync("Volcano", "Lava eruption.");
        await TurnOnAsync(fixture.Service);
        var service = OtherService(fixture, new FakeEmbeddingGenerators("another-model"));
        var (engine, _) = Installation(Guid.NewGuid(), service, "desktop");

        await engine.TickAsync();

        var slot = engine.Snapshot().Single();
        Assert.AreEqual((EnumJobState.Waiting, JobTexts.ModelNotHere(SemanticIndexFixture.Model)), (slot.State, slot.Reason));
        Assert.IsNull((await StateAsync(service))?.Lease, "another installation does it");
    }

    [TestMethod]
    public async Task TheCommand_IsRefused_WhenTheJobIsOff_OrItsLeaseIsNotHere()
    {
        var fixture = await NewFixtureAsync();
        fixture.Service.JobHost = new TestJobHost("laptop");

        var off = await fixture.Service.SemanticSearch.MaintainIndexAsync(new SemanticIndexMaintainRequest());
        Assert.AreEqual((false, JobTexts.TurnedOff), (off.IsValid, off.ErrorMessage));

        await TurnOnAsync(fixture.Service);
        var notHere = await fixture.Service.SemanticSearch.MaintainIndexAsync(new SemanticIndexMaintainRequest());
        Assert.AreEqual((false, JobTexts.NotHeldHere), (notHere.IsValid, notHere.ErrorMessage));

        var noLimit = await fixture.Service.SemanticSearch.MaintainIndexAsync(new SemanticIndexMaintainRequest { MaxNotes = 0 });
        Assert.IsFalse(noLimit.IsValid);
        Assert.IsNull((await fixture.Service.SemanticSearch.GetIndexMaintainerAsync()).Entity, "without a lease, no maintenance");
    }

    [TestMethod]
    public async Task SavingANote_NudgesTheMaintenance()
    {
        var fixture = await NewFixtureAsync();
        var before = fixture.Refresher.Nudges;

        var note = await fixture.AddNoteAsync("Volcano", "Lava eruption.");
        note.Topic = "Volcano and lava";
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(note)).IsValid);

        Assert.IsTrue(fixture.Refresher.Nudges >= before + 2, "each save of a note marks it as changed: each one nudges (and postpones) it");
    }

    [TestMethod]
    public async Task WithTheMaintenanceActive_TheSearchesDoNotAskForTheUpdate_AndSayWhoBringsTheNotesUpToDate()
    {
        var fixture = await NewFixtureAsync();
        await fixture.AddNoteAsync("Spectrum", "Keyboard membrane of a Spectrum.");
        await fixture.RunAsync();
        await TurnOnAsync(fixture.Service);
        var repositoryId = Guid.NewGuid();
        var (engine, _) = Installation(repositoryId, fixture.Service, "laptop");
        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the first run ends");
        var pending = await fixture.AddNoteAsync("Volcano", "Lava eruption from the volcano.");
        var requests = fixture.Refresher.Requests;

        var maintainer = (await fixture.Service.SemanticSearch.GetIndexMaintainerAsync()).Entity;
        var found = (await fixture.Service.SemanticSearch.SearchAsync(new SemanticSearchRequestDto { Text = "lava volcano" })).Entity;
        var similar = (await fixture.Service.SemanticSearch.GetSimilarNotesAsync(pending.NoteId));

        Assert.AreEqual("laptop", maintainer.InstallationId);
        Assert.AreEqual((1, false, "this computer"), (found.PendingNotes, found.IndexBeingUpdated, found.IndexMaintainedBy));
        Assert.IsFalse(similar.IsValid, "the note is not in the index yet");
        Assert.AreEqual(SemanticIndexTexts.NoteNotIndexedMaintained("this computer"), similar.ErrorMessage);
        Assert.AreEqual(requests, fixture.Refresher.Requests, "nothing was asked: the maintenance does it");

        // Off: as always.
        await TurnOnAsync(fixture.Service, enabled: false);
        var asAlways = (await fixture.Service.SemanticSearch.SearchAsync(new SemanticSearchRequestDto { Text = "lava volcano" })).Entity;
        Assert.AreEqual((true, null), (asAlways.IndexBeingUpdated, asAlways.IndexMaintainedBy));
        Assert.AreEqual(requests + 1, fixture.Refresher.Requests);
    }
}
