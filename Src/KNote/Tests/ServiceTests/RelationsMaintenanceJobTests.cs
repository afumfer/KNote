using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The suggested relations (KNote Atlas, stage 3b, B1-B7, B13, B14): RelationsMaintenanceJob in the engine, with the fake embedding model.
/// Off by default; on, the installation that holds its lease writes the @Mentions (what a note cites with #123, only of the people's notes)
/// and the @Similar (at most 5, from 0.60) of the notes, never for a pair with a relation of a person or dismissed; another index deletes
/// the @Similar; the readings of always do not give them, the history does not note them, a note with them is deleted; and the types of
/// KNote are protected.
/// </summary>
[TestClass]
public class RelationsMaintenanceJobTests
{
    private const string Keyboard = "Replaced the keyboard membrane of the Spectrum and cleaned the keyboard contacts with alcohol.";
    private const string Garden = "Planted tomatoes, lettuce and peppers in the garden beds this spring.";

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

    private async Task<SemanticIndexFixture> NewFixtureAsync(string orm = "Dapper")
    {
        var fixture = await SemanticIndexFixture.CreateAsync(orm);
        disposables.Add(fixture);
        return fixture;
    }

    private (KntJobEngine Engine, Guid RepositoryId) Installation(IKntService service, string installationId = "laptop")
    {
        var repositoryId = Guid.NewGuid();
        var host = new TestJobHost(installationId);
        host.Add(repositoryId, service);
        service.JobHost = host;
        var engine = new KntJobEngine(host);
        engine.Register(new RelationsMaintenanceJob());
        engines.Add(engine);
        return (engine, repositoryId);
    }

    private static async Task TurnOnAsync(IKntService service, int maxItems = 100, bool enabled = true)
    {
        var res = await service.Jobs.SaveSettingsAsync(new JobsSettingsDto
        {
            Jobs = { new JobSettingsDto
            {
                Kind = JobKinds.RelationsMaintenance, Enabled = enabled, Schedule = new JobScheduleDto { EveryMinutes = 15 }, MaxItems = maxItems
            } }
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
    }

    private readonly HashSet<KntJobEngine> ticked = new();

    // A run of the job until it ends: the first one, of the first tick (it takes the lease); then «Run now».
    private async Task<KntJobOutcome> RunAsync(KntJobEngine engine, Guid repositoryId)
    {
        if (ticked.Add(engine))
        {
            var next = JobTestWaits.NextJobOf(engine, JobKinds.RelationsMaintenance);
            await engine.TickAsync();
            return await next;
        }
        return await engine.CompletionAsync(engine.RunNow(repositoryId, JobKinds.RelationsMaintenance)).Within();
    }

    private static async Task<int> NumberAsync(SemanticIndexFixture fixture, Guid noteId) =>
        (await fixture.Service.Notes.GetAsync(noteId)).Entity.NoteNumber;

    private static async Task<Guid> TypeIdAsync(IKntService service, string name) =>
        (await service.Repository.TraceNoteTypes.GetAllAsync()).Entity.Single(t => t.Name == name).TraceNoteTypeId;

    // The relations of a type going out of a note, by their order (from the repository: the readings of always do not give them).
    private static async Task<List<TraceNoteDto>> OutgoingAsync(IKntService service, Guid noteId, string typeName)
    {
        var typeId = await TypeIdAsync(service, typeName);
        return (await service.Repository.TraceNotes.GetAllByFromIdAsync(noteId)).Entity
            .Where(t => t.TraceNoteTypeId == typeId).OrderBy(t => t.Order).ToList();
    }

    [TestMethod]
    public void TheJob_IsOfTheAiLane_WithLease_Periodic_InBothApps_AndOffByDefault()
    {
        var job = new RelationsMaintenanceJob();

        Assert.AreEqual((EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Maintenance, true, true, EnumJobHosts.Both),
            (job.Traits.Scope, job.Traits.Lane, job.Traits.Priority, job.Traits.NeedsLease, job.Traits.Periodic, job.Traits.RunsOn));
        Assert.AreEqual((false, 15, 100), (job.DefaultSettings.Enabled, job.DefaultSettings.Schedule.EveryMinutes, job.DefaultSettings.MaxItems));
        Assert.AreEqual(TimeSpan.FromMinutes(6), RelationsMaintenanceJob.NudgeDelay);
        Assert.IsTrue(RelationsMaintenanceJob.NudgeDelay > IndexMaintenanceJob.NudgeDelay, "B24: after the index");
        Assert.AreEqual("Suggested relations", JobTexts.KindName(JobKinds.RelationsMaintenance));
    }

    [TestMethod]
    public async Task Off_ItDoesNothing_AndItsCommandIsRefused_WhenOff_OrItsLeaseIsNotHere()
    {
        var fixture = await NewFixtureAsync();
        var target = await fixture.AddNoteAsync("Target", "A note.");
        await fixture.AddNoteAsync("Source", $"See #{await NumberAsync(fixture, target.NoteId)}.");
        var (engine, _) = Installation(fixture.Service);

        await engine.TickAsync();

        var slot = engine.Snapshot().Single();
        Assert.AreEqual((EnumJobState.Waiting, JobTexts.TurnedOff), (slot.State, slot.Reason));
        Assert.IsFalse((await fixture.Service.Repository.TraceNoteTypes.GetAllAsync()).Entity.Any(t => t.Name == KntConst.MentionsTraceNoteType));

        var off = await fixture.Service.Relations.MaintainAsync(new RelationsMaintainRequest());
        Assert.AreEqual((false, JobTexts.TurnedOff), (off.IsValid, off.ErrorMessage));
        await TurnOnAsync(fixture.Service);
        fixture.Service.JobHost = new TestJobHost("desktop");
        var notHere = await fixture.Service.Relations.MaintainAsync(new RelationsMaintainRequest());
        Assert.AreEqual((false, JobTexts.NotHeldHere), (notHere.IsValid, notHere.ErrorMessage));
        Assert.IsFalse((await fixture.Service.Relations.MaintainAsync(new RelationsMaintainRequest { MaxNotes = 0 })).IsValid);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Mentions_AreTheNotesCited_InTheTopicTheTextAndTheTasks_OnlyThePeoples_AndGoWhenNoLongerCited(string orm)
    {
        var fixture = await NewFixtureAsync(orm);
        var first = await fixture.AddNoteAsync("First", "A note.");
        var second = await fixture.AddNoteAsync("Second", "A note.");
        var inTask = await fixture.AddNoteAsync("In a task", "A note.");
        var inCode = await fixture.AddNoteAsync("In code", "A note.");
        var sessionsType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.ChatSessionsTag })).Entity;
        var system = await fixture.AddNoteAsync("A session", "A note.", noteTypeId: sessionsType.NoteTypeId);
        var (n1, n2, n3, n4, ns) = (await NumberAsync(fixture, first.NoteId), await NumberAsync(fixture, second.NoteId),
            await NumberAsync(fixture, inTask.NoteId), await NumberAsync(fixture, inCode.NoteId), await NumberAsync(fixture, system.NoteId));
        var source = await fixture.AddNoteAsync($"About #{n2}", $"See #{n1} and #{n1} again, the session #{ns}, the note #99999, `#{n4}` and itself.");
        var ownNumber = await NumberAsync(fixture, source.NoteId);
        source.Description += $" #{ownNumber}";
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(source)).IsValid);
        Assert.IsTrue((await fixture.Service.Notes.SaveNoteTaskAsync(new NoteTaskDto
        {
            NoteId = source.NoteId, UserId = fixture.UserId, Description = $"Ask #{n3}", CreationDateTime = DateTime.Now, ModificationDateTime = DateTime.Now
        })).IsValid);
        var historyOfFirst = (await fixture.Service.History.GetNoteHistoryAsync(first.NoteId)).Entity.Rows.Count;
        await TurnOnAsync(fixture.Service);
        var (engine, repositoryId) = Installation(fixture.Service);

        var outcome = await RunAsync(engine, repositoryId);

        Assert.AreEqual(EnumJobRunResult.Done, outcome.Result, outcome.Message);
        StringAssert.Contains(outcome.Message, "Mentions +3 −0");
        var mentions = await OutgoingAsync(fixture.Service, source.NoteId, KntConst.MentionsTraceNoteType);
        CollectionAssert.AreEqual(new[] { second.NoteId, first.NoteId, inTask.NoteId }, mentions.Select(m => m.ToId).ToArray(),
            "the topic first, then the text and the tasks; not the system note, a number that does not exist, the code nor itself");
        CollectionAssert.AreEqual(new[] { 1.0, 2.0, 1.0 }, mentions.Select(m => m.Weight).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, mentions.Select(m => m.Order).ToArray());

        // B2: the readings of always do not give them; B14: the history does not note them.
        Assert.IsEmpty((await fixture.Service.Notes.GetTraceNotesToAsync(source.NoteId)).Entity);
        Assert.IsEmpty((await fixture.Service.Notes.GetTraceNotesFromAsync(first.NoteId)).Entity);
        var extended = (await fixture.Service.Notes.GetExtendedAsync(source.NoteId)).Entity;
        Assert.IsEmpty(extended.TraceNotesTo);
        Assert.AreEqual(historyOfFirst, (await fixture.Service.History.GetNoteHistoryAsync(first.NoteId)).Entity.Rows.Count);

        // No longer cited: it goes in the next run; nothing changed, no row of the log.
        source = (await fixture.Service.Notes.GetAsync(source.NoteId)).Entity;
        source.Topic = "About nothing";
        var resSaved = await fixture.Service.Notes.SaveAsync(source);
        Assert.IsTrue(resSaved.IsValid, resSaved.ErrorMessage);
        var again = await RunAsync(engine, repositoryId);
        StringAssert.Contains(again.Message, "Mentions +0 −1");
        CollectionAssert.AreEqual(new[] { first.NoteId, inTask.NoteId },
            (await OutgoingAsync(fixture.Service, source.NoteId, KntConst.MentionsTraceNoteType)).Select(m => m.ToId).ToArray());
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine, repositoryId)).Result);
    }

    [TestMethod]
    public async Task APersonsRelation_OrADismissal_EitherWay_PreventsTheSuggestion()
    {
        var fixture = await NewFixtureAsync();
        var related = await fixture.AddNoteAsync("Related", "A note.");
        var dismissed = await fixture.AddNoteAsync("Dismissed", "A note.");
        var source = await fixture.AddNoteAsync("Source",
            $"See #{await NumberAsync(fixture, related.NoteId)} and #{await NumberAsync(fixture, dismissed.NoteId)}.");
        await TurnOnAsync(fixture.Service);
        var (engine, repositoryId) = Installation(fixture.Service);
        await RunAsync(engine, repositoryId);
        Assert.HasCount(2, await OutgoingAsync(fixture.Service, source.NoteId, KntConst.MentionsTraceNoteType));

        // B13: a relation of a person, the other way; a pair dismissed (B12), from the other note.
        Assert.IsTrue((await fixture.Service.Notes.SaveTraceNoteAsync(new TraceNoteDto { FromId = related.NoteId, ToId = source.NoteId, Weight = 1 })).IsValid);
        Assert.IsTrue((await fixture.Service.Repository.TraceNotes.AddAsync(new TraceNoteDto
        {
            TraceNoteId = Guid.NewGuid(), FromId = dismissed.NoteId, ToId = source.NoteId, Weight = 1,
            TraceNoteTypeId = await TypeIdAsync(fixture.Service, KntConst.DismissedTraceNoteType)
        })).IsValid);
        var outcome = await RunAsync(engine, repositoryId);

        StringAssert.Contains(outcome.Message, "Mentions +0 −2");
        Assert.IsEmpty(await OutgoingAsync(fixture.Service, source.NoteId, KntConst.MentionsTraceNoteType));
        Assert.HasCount(1, (await fixture.Service.Notes.GetTraceNotesFromAsync(source.NoteId)).Entity, "the person's relation, not the dismissed one");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Similar_AreAtMost5_From060_NeverOfKNote_AndAnotherIndexDeletesThem(string orm)
    {
        var fixture = await NewFixtureAsync(orm);
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var copies = new List<NoteDto>();
        for (var i = 0; i < 6; i++)
            copies.Add(await fixture.AddNoteAsync("Spectrum repair", Keyboard));
        var garden = await fixture.AddNoteAsync("Garden", Garden);
        var sessionsType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.ChatSessionsTag })).Entity;
        var session = await fixture.AddNoteAsync("Spectrum repair", Keyboard, noteTypeId: sessionsType.NoteTypeId);
        await fixture.RunAsync();
        await TurnOnAsync(fixture.Service);
        var (engine, repositoryId) = Installation(fixture.Service);

        var outcome = await RunAsync(engine, repositoryId);

        Assert.AreEqual(EnumJobRunResult.Done, outcome.Result, outcome.Message);
        var similar = await OutgoingAsync(fixture.Service, note.NoteId, KntConst.SimilarTraceNoteType);
        Assert.HasCount(SemanticSearchRules.MaxSavedSimilarNotes, similar);
        Assert.IsTrue(similar.All(s => copies.Any(c => c.NoteId == s.ToId)), "not the garden nor the session");
        Assert.IsTrue(similar.All(s => s.Weight >= SemanticSearchRules.MinSimilarNotes));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, similar.Select(s => s.Order).ToArray());
        Assert.IsEmpty(await OutgoingAsync(fixture.Service, session.NoteId, KntConst.SimilarTraceNoteType));
        Assert.IsEmpty(await OutgoingAsync(fixture.Service, garden.NoteId, KntConst.SimilarTraceNoteType));

        // B7: another index, every @Similar deleted; without an index of it yet, only the mentions.
        await fixture.SetModelAsync("another-model");
        var another = await RunAsync(engine, repositoryId);
        StringAssert.Contains(another.Message, "another semantic index");
        StringAssert.Contains(another.Message, "only mentions");
        Assert.IsEmpty(await OutgoingAsync(fixture.Service, note.NoteId, KntConst.SimilarTraceNoteType));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ANoteWithSuggestions_IsDeleted(string orm)
    {
        var fixture = await NewFixtureAsync(orm);
        var cited = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var source = await fixture.AddNoteAsync("Spectrum repair", Keyboard + $" See #{await NumberAsync(fixture, cited.NoteId)}.");
        var other = await fixture.AddNoteAsync("Spectrum keyboard", Keyboard);
        await fixture.RunAsync();
        await TurnOnAsync(fixture.Service);
        var (engine, repositoryId) = Installation(fixture.Service);
        await RunAsync(engine, repositoryId);
        Assert.IsNotEmpty(await OutgoingAsync(fixture.Service, source.NoteId, KntConst.MentionsTraceNoteType));
        Assert.IsNotEmpty(await OutgoingAsync(fixture.Service, other.NoteId, KntConst.SimilarTraceNoteType));

        Assert.IsTrue((await fixture.Service.Notes.DeleteExtendedAsync(cited.NoteId)).IsValid, "cited and similar");
        Assert.IsTrue((await fixture.Service.Notes.DeleteAsync(source.NoteId)).IsValid, "citing and similar");

        Assert.IsEmpty(await OutgoingAsync(fixture.Service, other.NoteId, KntConst.SimilarTraceNoteType));
    }

    [TestMethod]
    public async Task TheTypesOfKNote_AreNotRenamed_DeletedNorCreated_AndAPersonDoesNotUseTheSuggestionOnes()
    {
        var fixture = await NewFixtureAsync();
        var a = await fixture.AddNoteAsync("A", "A note.");
        var b = await fixture.AddNoteAsync("B", "A note.");
        await TurnOnAsync(fixture.Service);
        var (engine, repositoryId) = Installation(fixture.Service);
        await RunAsync(engine, repositoryId);
        var similarId = await TypeIdAsync(fixture.Service, KntConst.SimilarTraceNoteType);
        Assert.IsNotNull(await TypeIdAsync(fixture.Service, KntConst.DismissedTraceNoteType), "the first run creates them");

        var renamed = await fixture.Service.TraceNoteTypes.SaveAsync(new TraceNoteTypeDto { TraceNoteTypeId = similarId, Name = "Alike" });
        var deleted = await fixture.Service.TraceNoteTypes.DeleteAsync(similarId);
        var created = await fixture.Service.TraceNoteTypes.SaveAsync(new TraceNoteTypeDto { Name = KntConst.DerivedFromTraceNoteType });
        var people = (await fixture.Service.TraceNoteTypes.SaveAsync(new TraceNoteTypeDto { Name = "Depends on" })).Entity;
        var toKNote = await fixture.Service.TraceNoteTypes.SaveAsync(new TraceNoteTypeDto { TraceNoteTypeId = people.TraceNoteTypeId, Name = KntConst.MentionsTraceNoteType });
        var bySomeone = await fixture.Service.Notes.SaveTraceNoteAsync(new TraceNoteDto { FromId = a.NoteId, ToId = b.NoteId, Weight = 1, TraceNoteTypeId = similarId });
        var ofThePeople = await fixture.Service.Notes.SaveTraceNoteAsync(new TraceNoteDto { FromId = a.NoteId, ToId = b.NoteId, Weight = 1, TraceNoteTypeId = people.TraceNoteTypeId });

        Assert.IsFalse(renamed.IsValid);
        Assert.IsFalse(deleted.IsValid);
        Assert.IsFalse(created.IsValid);
        Assert.IsFalse(toKNote.IsValid);
        Assert.IsFalse(bySomeone.IsValid);
        Assert.IsTrue(ofThePeople.IsValid, ofThePeople.ErrorMessage);
        Assert.AreEqual(KntConst.SimilarTraceNoteType, (await fixture.Service.TraceNoteTypes.GetAsync(similarId)).Entity.Name);
    }

    [TestMethod]
    public void TheOutcome_IsMoreWork_WhenItStoppedOrThereIsMore_AndNothingToDo_WhenNothingChanged()
    {
        RelationsProgressDto Progress(bool finished, bool stopped = false, int mentions = 1, int errors = 0) => new()
        {
            NotesDone = 10, NotesTotal = 10, MentionsAdded = mentions, Errors = errors, LastError = errors > 0 ? "boom" : null,
            Finished = finished, Stopped = stopped
        };

        Assert.AreEqual(EnumJobRunResult.Done, RelationsMaintenanceJob.Outcome(Progress(finished: true), canceled: false).Result);
        Assert.AreEqual(EnumJobRunResult.MoreWork, RelationsMaintenanceJob.Outcome(Progress(finished: false, stopped: true), canceled: false).Result);
        Assert.AreEqual(EnumJobRunResult.Canceled, RelationsMaintenanceJob.Outcome(Progress(finished: false, stopped: true), canceled: true).Result);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, RelationsMaintenanceJob.Outcome(Progress(finished: true, mentions: 0), canceled: false).Result);
        Assert.AreEqual(EnumJobRunResult.MoreWork, RelationsMaintenanceJob.Outcome(Progress(finished: false, mentions: 0), canceled: false).Result,
            "the first pass goes on");
        var failed = RelationsMaintenanceJob.Outcome(Progress(finished: true, mentions: 0, errors: 10), canceled: false);
        Assert.AreEqual(EnumJobRunResult.Failed, failed.Result);
    }

    [TestMethod]
    public async Task AnotherMarkOfCitations_MakesTheMentionsAgain_WithIt_AndNotTheLinksOfMarkdown()
    {
        var fixture = await NewFixtureAsync();
        var ticket = await fixture.AddNoteAsync("First", "A note.");
        var cited = await fixture.AddNoteAsync("Second", "A note.");
        var (n1, n2) = (await NumberAsync(fixture, ticket.NoteId), await NumberAsync(fixture, cited.NoteId));
        var source = await fixture.AddNoteAsync("Source",
            $"Ticket #{n1} of Redmine, [Redmine issue: #{n2}](https://redmine.example.com/issues/{n2}) and the note KN#{n2}.");
        await TurnOnAsync(fixture.Service);
        var (engine, repositoryId) = Installation(fixture.Service);

        var outcome = await RunAsync(engine, repositoryId);

        StringAssert.Contains(outcome.Message, "Mentions +1 −0");
        CollectionAssert.AreEqual(new[] { ticket.NoteId },
            (await OutgoingAsync(fixture.Service, source.NoteId, KntConst.MentionsTraceNoteType)).Select(m => m.ToId).ToArray(),
            "with #, the #123 of the text; not the one of the link nor KN#");
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine, repositoryId)).Result);

        Assert.IsTrue((await fixture.Service.SystemValues.SaveCitationMarkAsync("KN#")).IsValid);
        var again = await RunAsync(engine, repositoryId);

        Assert.AreEqual(EnumJobRunResult.Done, again.Result, again.Message);
        StringAssert.Contains(again.Message, "Mentions +1 −1");
        CollectionAssert.AreEqual(new[] { cited.NoteId },
            (await OutgoingAsync(fixture.Service, source.NoteId, KntConst.MentionsTraceNoteType)).Select(m => m.ToId).ToArray());
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine, repositoryId)).Result);
    }

    [TestMethod]
    public async Task InRunsOfItsLimit_TheFirstPassGoesOn_UntilEveryNoteIsDone()
    {
        var fixture = await NewFixtureAsync();
        var target = await fixture.AddNoteAsync("Target", "A note.");
        var number = await NumberAsync(fixture, target.NoteId);
        var sources = new List<NoteDto>();
        for (var i = 0; i < 5; i++)
            sources.Add(await fixture.AddNoteAsync($"Source {i}", $"See #{number}."));
        await TurnOnAsync(fixture.Service, maxItems: 2);
        var (engine, repositoryId) = Installation(fixture.Service);

        // Each run ends as MoreWork while the first pass goes on (its entry goes back to the queue at once).
        var runs = new List<EnumJobRunResult?>();
        engine.Changed += snapshot =>
        {
            if (snapshot.State is EnumJobState.Ready or EnumJobState.Completed && snapshot.Result != null)
                lock (runs)
                    runs.Add(snapshot.Result);
        };
        var last = await RunAsync(engine, repositoryId);
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the runs end");

        Assert.AreEqual(EnumJobRunResult.Done, last.Result, last.Message);
        lock (runs)
            Assert.AreEqual(EnumJobRunResult.MoreWork, runs[0], "its limit: the rest, back to the queue at once");

        foreach (var source in sources)
            Assert.HasCount(1, await OutgoingAsync(fixture.Service, source.NoteId, KntConst.MentionsTraceNoteType), source.Topic);
    }
}
