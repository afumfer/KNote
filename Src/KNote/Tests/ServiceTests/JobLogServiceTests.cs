using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The rows of the background jobs in the history (KNote's background jobs, T.3c, T42-T50), with the engine and real repositories: what a
/// run that did something leaves (one row of the day for each job, installation and user; a failure, its own row), what is not noted (nothing
/// to do, JobLogDays 0), the notes it touched (only those that exist and are not of the system), «Repository changes» for a Guest, and the
/// purge of the old rows. Dapper and EF.
/// </summary>
[TestClass]
public class JobLogServiceTests
{
    private static readonly Guid Repository = Guid.NewGuid();

    private RepositoryTestDatabase db = null!;
    private KntService service = null!;
    private FolderDto home = null!;
    private readonly List<KntJobEngine> engines = new();

    private async Task OpenAsync(string orm)
    {
        db = new RepositoryTestDatabase();
        service = new KntService(db.CreateRepository(orm), activateMessageBroker: false) { HistoryOrigin = EnumHistoryOrigin.Desktop };
        home = (await service.Repository.Folders.GetAsync(KntConst.DefaultFolderNumber)).Entity;
    }

    [TestCleanup]
    public async Task TestCleanup()
    {
        foreach (var engine in engines)
            await engine.StopAsync();
        service?.Dispose();
        db?.Dispose();
    }

    // An engine of an installation with the job (a light one, so that it is not «off on this computer»).
    private KntJobEngine Engine(TestJob job, string installation = "server-1", EnumJobHosts kind = EnumJobHosts.Server)
    {
        var host = new TestJobHost(installation, kind);
        host.Add(Repository, service);
        var engine = new KntJobEngine(host);
        engine.Register(job);
        engines.Add(engine);
        return engine;
    }

    private static TestJob Job(Func<KntJobOutcome> outcome) =>
        new(JobKinds.Resources, EnumJobLane.Light) { RunImpl = _ => Task.FromResult(outcome()) };

    private async Task<List<KLogDto>> JobRowsAsync() =>
        (await service.History.GetRepositoryChangesAsync(new RepositoryChangesQueryDto { EntityName = HistoryEntities.Job })).Entity.Rows;

    private async Task<NoteDto> NoteAsync(string topic, Guid? noteTypeId = null)
    {
        var note = new NoteDto
        {
            NoteId = Guid.NewGuid(), Topic = topic, Description = "Text", Tags = "", FolderId = home.FolderId, ContentType = "markdown",
            NoteTypeId = noteTypeId, CreationDateTime = DateTime.Now, ModificationDateTime = DateTime.Now
        };
        var added = await service.Repository.Notes.AddAsync(note);
        Assert.IsTrue(added.IsValid, added.ErrorMessage);
        return added.Entity;
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheRunsOfADay_GoIntoOneRow_AFailureHasItsOwn_AndNothingToDoIsNotNoted(string orm)
    {
        await OpenAsync(orm);
        var outcomes = new Queue<KntJobOutcome>(new[]
        {
            KntJobOutcome.Done(3, "3 photos described"), KntJobOutcome.NothingToDo(), KntJobOutcome.Done(2, "2 documents read"),
            KntJobOutcome.Failed("The model did not answer"), KntJobOutcome.Done(1, "1 photo described")
        });
        var engine = Engine(Job(() => outcomes.Dequeue()));

        for (var i = 0; i < 5; i++)
            await engine.CompletionAsync(engine.Enqueue(Repository, JobKinds.Resources, userName: "marta")).Within();

        // By their content, not by their order: runs of a few milliseconds can end in the same one.
        var rows = await JobRowsAsync();
        Assert.HasCount(3, rows, "the day's row, the failure and the row after it");
        var first = rows.Single(r => JobRunDetailsDto.FromJson(r.ChangeDetails).Runs == 2);
        var details = JobRunDetailsDto.FromJson(first.ChangeDetails);
        Assert.AreEqual((2, 5, nameof(EnumHistoryAction.Ran)), (details.Runs, details.Items, first.ActionType));
        Assert.AreEqual("2 runs on PC-server-1 · 5 items · last: 2 documents read", first.RegistryMessage);
        Assert.AreEqual(("marta", nameof(EnumHistoryOrigin.KNote), "Process pending resources"), (first.UserName, first.Origin, first.EntityTitle));
        Assert.AreEqual(JobLogRules.JobId(JobKinds.Resources), first.EntityId);
        Assert.AreEqual(EnumJobHosts.Server, details.Host);
        var failed = rows.Single(r => r.ActionType == nameof(EnumHistoryAction.Failed));
        StringAssert.Contains(failed.RegistryMessage, "1 failed: The model did not answer");
        var after = rows.Single(r => r != first && r != failed);
        Assert.AreEqual(nameof(EnumHistoryAction.Ran), after.ActionType);
        Assert.AreEqual(1, JobRunDetailsDto.FromJson(after.ChangeDetails).Runs);
        Assert.AreEqual("1 photo described", JobRunDetailsDto.FromJson(after.ChangeDetails).LastMessage);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task AnotherInstallationOrUser_OpensItsOwnRow_AndWhatKNoteAsksForHasNoUser(string orm)
    {
        await OpenAsync(orm);
        var server = Engine(Job(() => KntJobOutcome.Done(1)));
        var desktop = Engine(Job(() => KntJobOutcome.Done(1)), "desktop-1", EnumJobHosts.Desktop);

        await server.CompletionAsync(server.EnqueueAutomatic(Repository, JobKinds.Resources)).Within();
        await server.CompletionAsync(server.EnqueueAutomatic(Repository, JobKinds.Resources)).Within();
        await desktop.CompletionAsync(desktop.EnqueueAutomatic(Repository, JobKinds.Resources)).Within();
        await desktop.CompletionAsync(desktop.Enqueue(Repository, JobKinds.Resources, userName: "armando")).Within();

        var rows = await JobRowsAsync();
        Assert.HasCount(3, rows);
        var asked = rows.Single(r => r.UserName == "armando");
        Assert.AreEqual("PC-desktop-1", JobRunDetailsDto.FromJson(asked.ChangeDetails).Computer);
        var byKNote = rows.Where(r => r.UserName == null).Select(r => JobRunDetailsDto.FromJson(r.ChangeDetails)).ToList();
        Assert.AreEqual(1, byKNote.Single(d => d.Host == EnumJobHosts.Desktop).Runs, "KNote's run in the desktop app");
        Assert.AreEqual(2, byKNote.Single(d => d.Host == EnumJobHosts.Server).Runs, "the Server's runs of the day");
    }

    // Found by the measure (T.3c2): on a Server the users interleave, and grouping with the newest row of the job opened a row at each change.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task InterleavedUsersAndInstallations_EachGoIntoTheirOwnRowOfTheDay(string orm)
    {
        await OpenAsync(orm);
        var server = Engine(Job(() => KntJobOutcome.Done(1)));
        var desktop = Engine(Job(() => KntJobOutcome.Done(1)), "desktop-1", EnumJobHosts.Desktop);

        foreach (var (engine, user) in new[] { (server, "ana"), (server, "luis"), (desktop, "ana"), (server, "ana"), (server, "luis"), (desktop, "ana"), (server, "ana") })
            await engine.CompletionAsync(engine.Enqueue(Repository, JobKinds.Resources, userName: user)).Within();

        var rows = await JobRowsAsync();
        Assert.HasCount(3, rows, "ana and luis on the Server, ana on the desktop app");
        var runs = rows.ToDictionary(r => (r.UserName, JobRunDetailsDto.FromJson(r.ChangeDetails).InstallationId), r => JobRunDetailsDto.FromJson(r.ChangeDetails).Runs);
        Assert.AreEqual(3, runs[("ana", "server-1")]);
        Assert.AreEqual(2, runs[("luis", "server-1")]);
        Assert.AreEqual(2, runs[("ana", "desktop-1")]);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheNotesTouched_AreThoseThatExist_WithoutTheSystemOnes_AndAGuestSeesThemInRepositoryChanges(string orm)
    {
        await OpenAsync(orm);
        var photo = await NoteAsync("Holidays");
        var document = await NoteAsync("Manual");
        var sessions = (await service.Repository.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = KntConst.ChatSessionsTag })).Entity;
        var session = await NoteAsync("A conversation", sessions.NoteTypeId);
        var engine = Engine(Job(() => new KntJobOutcome(EnumJobRunResult.Done, "2 photos described", 3,
            Notes: new[] { photo.NoteId, Guid.NewGuid(), session.NoteId, document.NoteId })));

        await engine.CompletionAsync(engine.EnqueueAutomatic(Repository, JobKinds.Resources)).Within();

        var row = (await JobRowsAsync()).Single();
        var notes = JobRunDetailsDto.FromJson(row.ChangeDetails).Notes;
        CollectionAssert.AreEqual(new[] { photo.NoteId, document.NoteId }, notes.Select(n => n.NoteId).ToList());
        Assert.AreEqual((photo.NoteNumber, "Holidays"), (notes[0].NoteNumber, notes[0].Topic));

        // A Guest: the notes and the jobs, not the structure; the notes of the jobs that exist («Open note ...»).
        Assert.IsTrue((await service.Repository.Users.AddAsync(new UserDto
        {
            UserId = Guid.NewGuid(), UserName = "guest", EMail = "guest@knote.tests", FullName = "Guest", RoleDefinition = "Guest"
        })).IsValid);
        Assert.IsTrue((await service.Repository.Notes.DeleteAsync(document.NoteId)).IsValid);
        service.UserIdentityName = "guest";
        var page = (await service.History.GetRepositoryChangesAsync(new RepositoryChangesQueryDto())).Entity;
        Assert.IsFalse(page.StructureIncluded);
        Assert.IsTrue(page.Rows.Any(r => r.EntityName == HistoryEntities.Job));
        var jobs = (await service.History.GetRepositoryChangesAsync(new RepositoryChangesQueryDto { EntityName = HistoryEntities.Job })).Entity;
        Assert.HasCount(1, jobs.Rows);
        Assert.IsFalse(jobs.States.Any(), "no state on the rows of the jobs");
        var toOpen = JobLogRules.NotesToOpen(jobs.Rows.Single(), jobs.ExistingNotes);
        CollectionAssert.AreEqual(new[] { photo.NoteId }, toOpen.Select(n => n.NoteId).ToList(), "the deleted one is not offered");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task WithTheLogOff_NothingIsNoted_AndThePurgeDeletesTheOldRows(string orm)
    {
        await OpenAsync(orm);
        var old = new KLogDto
        {
            KLogId = Guid.NewGuid(), EntityName = HistoryEntities.Job, EntityId = JobLogRules.JobId(JobKinds.Resources), ActionType = nameof(EnumHistoryAction.Ran),
            Origin = nameof(EnumHistoryOrigin.KNote), RegistryDateTime = DateTime.Now.AddDays(-100), LastDateTime = DateTime.Now.AddDays(-100),
            RegistryMessage = "1 run", EntityTitle = "Process pending resources", ChangeDetails = new JobRunDetailsDto { Runs = 1 }.ToJson()
        };
        Assert.IsTrue((await service.Repository.History.WriteAsync(new KLogWriteDto { Row = old })).IsValid);
        var engine = Engine(Job(() => KntJobOutcome.Done(1)));
        await engine.CompletionAsync(engine.EnqueueAutomatic(Repository, JobKinds.Resources)).Within();

        // The daily purge: the row of 100 days ago goes (90 by default), today's stays; the purge notes its own run.
        var purge = await PurgeAsync();
        StringAssert.Contains(purge.Message, "1 job row removed");
        var rows = (await service.History.GetRepositoryChangesAsync(new RepositoryChangesQueryDto
        {
            EntityName = HistoryEntities.Job, From = DateTime.Today.AddDays(-200)
        })).Entity.Rows;
        Assert.IsFalse(rows.Any(r => r.KLogId == old.KLogId));
        Assert.IsTrue(rows.Any(r => r.EntityTitle == "Process pending resources"));
        Assert.IsTrue(rows.Any(r => r.EntityTitle == "History purge"));

        // Off (0 days): nothing more is noted, and the purge deletes them all.
        Assert.IsTrue((await service.History.SaveRetentionAsync(new HistoryRetentionDto { JobLogDays = 0 })).IsValid);
        await engine.CompletionAsync(engine.EnqueueAutomatic(Repository, JobKinds.Resources)).Within();
        Assert.AreEqual(1, JobRunDetailsDto.FromJson((await JobRowsAsync()).Single(r => r.EntityTitle == "Process pending resources").ChangeDetails).Runs,
            "not noted: still the first run");
        await PurgeAsync();
        Assert.HasCount(0, await JobRowsAsync());
    }

    private async Task<KntJobOutcome> PurgeAsync()
    {
        var host = new TestJobHost("purge", EnumJobHosts.Server);
        host.Add(Repository, service);
        var engine = new KntJobEngine(host);
        engine.Register(new HistoryPurgeJob());
        engines.Add(engine);
        return await engine.CompletionAsync(engine.Enqueue(Repository, JobKinds.HistoryPurge)).Within();
    }
}
