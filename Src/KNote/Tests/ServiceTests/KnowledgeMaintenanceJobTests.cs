using System.Runtime.CompilerServices;
using KNote.Ai.Jobs;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Service.ServicesCommands;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The maintenance of the knowledge base (KNote Atlas, stage 5, 5.3b.1, K14, K16, K19): KnowledgeMaintenanceJob in the engine, with a
/// repository, the fake embedding model and a fake chat model. Off by default, at night; on, it writes the cards never written and brings
/// up to date the ones with a source changed (its text or a task; saving it without changes does not count), deleted, new notes of its
/// subject or «People's notes» changed; with no source left it archives the card without the AI; a card edited by hand is never taken;
/// at most MaxItems cards a run. Its commands only work with the job on and its lease here.
/// </summary>
[TestClass]
public class KnowledgeMaintenanceJobTests
{
    private const string Cpc = "amstrad cpc computer history colour monitor";
    private static readonly AiProviderRef Provider = new() { Alias = "Fake", Provider = EnumAiProvider.OpenAI, Model = "fake-llm", ApiKey = "k" };
    private static readonly Guid RepositoryId = Guid.NewGuid();

    private readonly List<KntJobEngine> engines = new();
    private readonly HashSet<KntJobEngine> ticked = new();

    [TestCleanup]
    public async Task TestCleanup()
    {
        foreach (var engine in engines)
            await engine.StopAsync();
    }

    [TestMethod]
    public void TheJob_IsOfTheAiLane_Idle_WithLease_Periodic_InBothApps_AtNight_AndOffByDefault()
    {
        var job = new KnowledgeMaintenanceJob(() => [], _ => new FakeModel(_ => ""));

        Assert.AreEqual((JobKinds.KnowledgeMaintenance, "Knowledge base"), (job.Kind, JobTexts.KindName(job.Kind)));
        Assert.AreEqual(new KntJobTraits(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Idle, NeedsLease: true, Periodic: true,
            RunsOn: EnumJobHosts.Both), job.Traits);
        Assert.IsFalse(job.DefaultSettings.Enabled);
        Assert.AreEqual((30, TimeSpan.FromHours(1), TimeSpan.FromHours(6), 3),
            (job.DefaultSettings.Schedule.EveryMinutes, job.DefaultSettings.Schedule.WindowFrom, job.DefaultSettings.Schedule.WindowTo, job.DefaultSettings.MaxItems));
    }

    [TestMethod]
    public async Task ItsCommands_OnlyWithTheJobOn_AndItsLeaseHere()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var service = fixture.Service;
        service.JobHost = new TestJobHost("laptop");
        var request = new KnowledgeCardRequestDto { NoteId = Guid.NewGuid() };
        var save = new KnowledgeCardSaveDto { Request = request, Model = "m", CurrentState = "x", Prepared = new() { Sources = new() { Notes = { new() } } } };

        Assert.AreEqual(JobTexts.TurnedOff, (await service.Knowledge.NextCardToMaintainAsync(new())).ErrorMessage);
        Assert.AreEqual(JobTexts.TurnedOff, (await service.Knowledge.PrepareCardToMaintainAsync(request)).ErrorMessage);
        Assert.AreEqual(JobTexts.TurnedOff, (await service.Knowledge.SaveCardFromMaintenanceAsync(save)).ErrorMessage);

        await TurnOnAsync(fixture);
        Assert.AreEqual(JobTexts.NotHeldHere, (await service.Knowledge.NextCardToMaintainAsync(new())).ErrorMessage);
        Assert.AreEqual(JobTexts.NotHeldHere, (await service.Knowledge.PrepareCardToMaintainAsync(request)).ErrorMessage);
        var rewrite = (await service.Knowledge.PrepareCardToMaintainAsync(new KnowledgeCardRequestDto { NoteId = Guid.NewGuid(), Rewrite = true })).ErrorMessage;
        StringAssert.Contains(rewrite, KntKnowledgeTexts.MaintenanceNeverRewrites, rewrite);
    }

    [TestMethod]
    public async Task TheCandidates_AreDetectedFirst_OnceADay_AndOnlyWithTheJobOn()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        Assert.AreEqual(JobTexts.TurnedOff, (await fixture.Service.Knowledge.DetectCandidatesAsync()).ErrorMessage);
        await KnowledgeCandidatesServiceTests.AddSubjectAsync(fixture, "Motorola", 9);
        await fixture.RunAsync();
        var (engine, model) = await InstallationAsync(fixture);

        var first = await RunAsync(engine);

        Assert.AreEqual((EnumJobRunResult.Done, "1 new candidate", 0), (first.Result, first.Message, model.Calls), "without the AI");
        var detected = (await fixture.Service.Knowledge.GetCandidatesAsync()).Entity;
        Assert.AreEqual("Motorola", detected.Candidates.Single().Name);
        await KnowledgeCandidatesServiceTests.AddSubjectAsync(fixture, "Intel", 9);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result);
        Assert.AreEqual(detected.DetectedDate, (await fixture.Service.Knowledge.GetCandidatesAsync()).Entity.DetectedDate, "once a day");
    }

    [TestMethod]
    public async Task ADetectionCanceled_WritesNothing()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await KnowledgeCandidatesServiceTests.AddSubjectAsync(fixture, "Motorola", 9);
        var (engine, _) = await InstallationAsync(fixture);
        await RunAsync(engine); // takes the lease
        var stored = await fixture.Service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiKnowledgeCandidatesKey);
        Assert.IsTrue((await fixture.Service.Repository.SystemValues.DeleteAsync(stored.Entity.SystemValueId)).IsValid);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var detection = await fixture.Service.Knowledge.DetectCandidatesAsync(canceled.Token);

        Assert.IsTrue(detection.IsValid, detection.ErrorMessage);
        Assert.AreEqual((false, true), (detection.Entity.Ran, detection.Entity.Canceled));
        Assert.IsNull((await fixture.Service.Knowledge.GetCandidatesAsync()).Entity.DetectedDate);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardNeverWritten_IsWritten_ThenOnlyWhatChanged_BringsItUpToDate(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var source = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}. It came with a green monitor.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var (engine, model) = await InstallationAsync(fixture);

        var first = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Done, "1 card written"), (first.Result, first.Message), first.Message);
        CollectionAssert.Contains(first.Notes!.ToList(), card.NoteId);
        var info = await CardAsync(fixture, card.NoteId);
        Assert.IsTrue(info.IsWritten);
        Assert.IsNotNull(info.Header.PeopleNotesHash);
        var calls = model.Calls;

        // Nothing changed: no call to the model.
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result);
        // Saved again without changing anything: neither.
        var note = (await fixture.Service.Notes.GetAsync(source.NoteId)).Entity;
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(note)).IsValid);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result, "the fingerprint, not the date");
        Assert.AreEqual(calls, model.Calls);

        // Its text changed.
        note = (await fixture.Service.Notes.GetAsync(source.NoteId)).Entity;
        note.Description += " It cost 199 pounds.";
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(note)).IsValid);
        var changed = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Done, "1 card updated"), (changed.Result, changed.Message));
        Assert.IsTrue(model.Calls > calls);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result, "up to date");

        // A task of it, too.
        Assert.IsTrue((await fixture.Service.Notes.SaveNoteTaskAsync(new NoteTaskDto
        {
            NoteTaskId = Guid.NewGuid(), NoteId = source.NoteId, UserId = fixture.UserId, Tags = "Manual", Description = "Find its manual"
        }, true)).IsValid);
        var byTask = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Done, "1 card updated"), (byTask.Result, byTask.Message));

        // «People's notes» changed: written again, kept as it is.
        var people = "## People's notes\r\n\r\nI had one in 1986.\r\n";
        var written = (await fixture.Service.Notes.GetAsync(card.NoteId)).Entity;
        written.Description = written.Description[..written.Description.IndexOf("## People's notes", StringComparison.Ordinal)] + people;
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(written)).IsValid);
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        StringAssert.EndsWith((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description, people);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result);
        var rows = (await fixture.Service.Repository.History.GetEntityHistoryAsync(HistoryEntities.Note, card.NoteId)).Entity;
        Assert.AreEqual(nameof(EnumHistoryOrigin.KNote), rows.OrderByDescending(r => r.LastDateTime).First().Origin);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ANewNoteOfItsSubject_BringsItUpToDate_AnotherSubjectDoesNot(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var (engine, _) = await InstallationAsync(fixture);
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);

        await fixture.AddNoteAsync("Garden", "Planted tomatoes and lettuce.");
        await fixture.RunAsync();
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result, "not of its subject");

        var fresh = await fixture.AddNoteAsync("CPC 6128", $"The Amstrad CPC 6128: {Cpc} with a disc drive.");
        await fixture.RunAsync();
        var updated = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Done, "1 card updated"), (updated.Result, updated.Message));
        CollectionAssert.Contains((await CardAsync(fixture, card.NoteId)).Header.Sources.Select(s => s.NoteId).ToList(), fresh.NoteId);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ASourceDeleted_BringsItUpToDate_AndWithNoSourceLeft_ItIsArchivedWithoutTheAI(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var one = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        var two = await fixture.AddNoteAsync("CPC games", $"Games of the Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var (engine, model) = await InstallationAsync(fixture);
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        Assert.AreEqual(2, (await CardAsync(fixture, card.NoteId)).Sources);

        Assert.IsTrue((await fixture.Service.Notes.DeleteAsync(two.NoteId)).IsValid);
        var byDeleted = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Done, "1 card updated"), (byDeleted.Result, byDeleted.Message));
        Assert.AreEqual(1, (await CardAsync(fixture, card.NoteId)).Sources);

        var calls = model.Calls;
        Assert.IsTrue((await fixture.Service.Notes.DeleteAsync(one.NoteId)).IsValid);
        var archived = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Done, "1 card archived"), (archived.Result, archived.Message));
        Assert.AreEqual(calls, model.Calls, "without the AI");
        Assert.IsTrue((await CardAsync(fixture, card.NoteId)).IsArchived);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result, "an archived card is not brought up to date");
    }

    [TestMethod]
    public async Task ACardEditedByHand_IsNeverTaken()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var source = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var (engine, model) = await InstallationAsync(fixture);
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);

        var written = (await fixture.Service.Notes.GetAsync(card.NoteId)).Entity;
        written.Description = written.Description.Replace("## Facts", "A person wrote this.\r\n\r\n## Facts");
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(written)).IsValid);
        var note = (await fixture.Service.Notes.GetAsync(source.NoteId)).Entity;
        note.Description += " It cost 199 pounds.";
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(note)).IsValid);
        var calls = model.Calls;

        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result);
        Assert.AreEqual(calls, model.Calls);
        StringAssert.Contains((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description, "A person wrote this.");
    }

    [TestMethod]
    public async Task AtMostMaxItemsCardsARun_TheRestInTheNext()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        foreach (var name in new[] { "Amstrad CPC", "CPC monitor", "CPC history", "Amstrad computer" })
            await CreateCardAsync(fixture, name);
        var (engine, _) = await InstallationAsync(fixture);
        var runs = Runs(engine);

        await engine.TickAsync();
        await JobTestWaits.Until(() => { lock (runs) return runs.Count == 2; }, "the two runs");

        lock (runs)
            CollectionAssert.AreEqual(new[] { (EnumJobRunResult.MoreWork, "3 cards written"), (EnumJobRunResult.Done, "1 card written") },
                runs.ToArray(), "its limit: the rest, back to the queue at once: " + string.Join(" | ", runs));
        Assert.IsTrue((await fixture.Service.Knowledge.GetCardsAsync()).Entity.All(c => c.IsWritten));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ByParts_TheFactsOfTheNotesUnchangedStayExact_OnlyTheChangedOneIsRead(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var history = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        var games = await fixture.AddNoteAsync("CPC games", $"Games of the Amstrad CPC: {Cpc}.");
        var monitor = await fixture.AddNoteAsync("CPC monitor", $"The monitor of the Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var round = 0;
        var (engine, model) = await InstallationAsync(fixture, request => AnswerAll(request, Interlocked.Increment(ref round)));
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        var before = FactLines((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description);
        Assert.AreEqual(3, before.Count, string.Join(" | ", before));

        await ChangeAsync(fixture, monitor.NoteId, " It came with a green screen.");
        var calls = model.Calls;
        var updated = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Done, "1 card updated"), (updated.Result, updated.Message));
        Assert.AreEqual(2, model.Calls - calls, "the batch of the note changed and the final call, not the three notes again");

        var description = (await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description;
        var after = FactLines(description);
        foreach (var unchanged in new[] { history, games })
            CollectionAssert.AreEqual(before.Where(f => f.Contains($"#{unchanged.NoteNumber})")).ToList(),
                after.Where(f => f.Contains($"#{unchanged.NoteNumber})")).ToList(), "the facts of a note unchanged, exactly as they were");
        Assert.AreEqual(1, after.Count(f => f.Contains($"#{monitor.NoteNumber})") && !before.Contains(f)), "the one of the note changed, written again");
        Assert.AreEqual(3, after.Count, "the AI said again the ones that stay: not written twice");
        StringAssert.Contains(description, "3 notes · brought up to date: 1 note read");
        Assert.AreEqual(3, (await CardAsync(fixture, card.NoteId)).Sources);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result);

        // Nothing changed: «Write now» writes nothing (no call to the model); only «Rewrite» writes it again.
        calls = model.Calls;
        var upToDate = await fixture.Service.Knowledge.PrepareCardAsync(new KnowledgeCardRequestDto { NoteId = card.NoteId });
        Assert.IsFalse(upToDate.IsValid);
        StringAssert.Contains(upToDate.ErrorMessage, "is up to date");
        var rewrite = await fixture.Service.Knowledge.PrepareCardAsync(new KnowledgeCardRequestDto { NoteId = card.NoteId, Rewrite = true });
        Assert.IsTrue(rewrite.IsValid, rewrite.ErrorMessage);
        Assert.IsNull(rewrite.Entity.Update, "«Rewrite»: from all its notes");
        Assert.AreEqual(3, rewrite.Entity.Sources.Notes.Count);
        Assert.AreEqual(calls, model.Calls);
    }

    // «Add to a card…» (5.5c): notes its search doesn't find.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task NotesAddedToTheCard_AreReadByTheNextRun_OnlyThem_AndTheOnesAddedMeanwhileByTheNextOne(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var history = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        var games = await fixture.AddNoteAsync("CPC games", $"Games of the Amstrad CPC: {Cpc}.");
        var tape = await fixture.AddNoteAsync("Tape recorder", "It loads slowly.");
        var late = await fixture.AddNoteAsync("Joystick", "Two buttons.");
        var extraction = await KnowledgeCandidatesServiceTests.AddExtractionAsync(fixture, [(history.NoteId, history.NoteNumber), (tape.NoteId, tape.NoteNumber)]);
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var round = 0;
        var addLate = false;
        var (engine, model) = await InstallationAsync(fixture, request =>
        {
            if (addLate)
            {
                // Another person adds a note while the card is being written.
                addLate = false;
                var note = fixture.Service.Notes.GetAsync(card.NoteId).GetAwaiter().GetResult().Entity;
                var header = KnowledgeCard.ReadHeader(note.Description);
                KnowledgeAddRules.AddTo(header, [late.NoteId]);
                note.Description = KnowledgeCard.WithHeader(note.Description, header);
                Assert.IsTrue(fixture.Service.Notes.SaveAsync(note).GetAwaiter().GetResult().IsValid);
            }
            var answer = AnswerAll(request, Interlocked.Increment(ref round));
            // Of the note added, more facts than a card has: the ones it had stay all the same.
            return request.StartsWith("This is the card", StringComparison.Ordinal)
                ? answer.Replace("## Facts\n", "## Facts\n" + string.Join("\n", Enumerable.Range(1, 70).Select(i => $"- New {i} (#{tape.NoteNumber}).")) + "\n")
                : answer;
        });
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        Assert.AreEqual(2, (await CardAsync(fixture, card.NoteId)).Sources);
        var before = FactLines((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description);

        var added = await fixture.Service.Knowledge.AddNotesToCardAsync(new KnowledgeAddNotesDto { CardNoteId = card.NoteId, ExtractionNoteId = extraction.NoteId });
        Assert.IsTrue(added.IsValid, added.ErrorMessage);
        Assert.AreEqual((1, 1), (added.Entity.Added, added.Entity.AlreadyThere));
        var calls = model.Calls;
        addLate = true;
        var updated = await RunAsync(engine);

        Assert.AreEqual((EnumJobRunResult.Done, "1 card updated"), (updated.Result, updated.Message));
        Assert.AreEqual(2, model.Calls - calls, "the batch of the note added and the final call");
        var info = await CardAsync(fixture, card.NoteId);
        CollectionAssert.AreEquivalent(new[] { history.NoteId, games.NoteId, tape.NoteId }, info.Header.Sources.Select(s => s.NoteId).ToList());
        CollectionAssert.AreEqual(new[] { tape.NoteId, late.NoteId }, info.Header.AddedNoteIds);
        CollectionAssert.AreEqual(new[] { late.NoteId }, info.Header.PendingNoteIds, "added while it was written: for the next time");
        Assert.IsFalse(info.EditedByHand);
        var after = FactLines((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description);
        CollectionAssert.IsSubsetOf(before, after, "the facts it had, as they were");
        Assert.IsTrue(after.Any(f => f.Contains($"#{tape.NoteNumber})")));
        Assert.HasCount(KnowledgeAddRules.MaxCardFacts, after);

        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        Assert.AreEqual(4, (await CardAsync(fixture, card.NoteId)).Sources);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result);

        // «Rewrite»: the ones added, too.
        var rewrite = await fixture.Service.Knowledge.PrepareCardAsync(new KnowledgeCardRequestDto { NoteId = card.NoteId, Rewrite = true });
        Assert.IsTrue(rewrite.IsValid, rewrite.ErrorMessage);
        Assert.AreEqual(4, rewrite.Entity.Sources.Notes.Count);
    }

    // A local model takes minutes to write a card: what changes meanwhile was not read, and the next run has to see it.
    [TestMethod]
    [DataRow("Dapper", "source")]
    [DataRow("Dapper", "new note")]
    [DataRow("Dapper", "people's notes")]
    [DataRow("EntityFramework", "source")]
    [DataRow("EntityFramework", "new note")]
    [DataRow("EntityFramework", "people's notes")]
    public async Task WhatChangesWhileTheCardIsWritten_IsReadByTheNextRun(string orm, string what)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var source = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var round = 0;
        var change = true;
        var (engine, _) = await InstallationAsync(fixture, request =>
        {
            if (change)
            {
                change = false;
                ChangeMeanwhileAsync().GetAwaiter().GetResult();
            }
            return AnswerAll(request, Interlocked.Increment(ref round));
        });

        async Task ChangeMeanwhileAsync()
        {
            if (what == "source")
                await ChangeAsync(fixture, source.NoteId, " It cost 199 pounds.");
            else if (what == "new note")
                await fixture.AddNoteAsync("Amstrad CPC 6128", $"The Amstrad CPC 6128: {Cpc} with a disc drive.");
            else
                await ChangeAsync(fixture, card.NoteId, "\r\nI had one in 1986.\r\n");
        }

        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        await fixture.RunAsync();
        if (what == "people's notes")
            StringAssert.Contains((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description, "I had one in 1986.", "what a person wrote is kept");

        var next = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Done, "1 card updated"), (next.Result, next.Message), what);
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result, "and then it is up to date");
        StringAssert.Contains((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description, KnowledgeCard.PeopleNotesHeading);
        Assert.AreEqual(what == "new note" ? 2 : 1, (await CardAsync(fixture, card.NoteId)).Sources);
    }

    [TestMethod]
    public async Task CardsThatAlwaysFail_DontKeepTheOthersWaiting()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        // As many as a run takes, without any note about them: they fail each time, and they go before (created first).
        foreach (var name in new[] { "Zxqwv", "Kjhgf", "Pqzmt" })
            await CreateCardAsync(fixture, name);
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var (engine, _) = await InstallationAsync(fixture);

        var first = await RunAsync(engine);
        Assert.AreEqual((EnumJobRunResult.Failed, 3), (first.Result, first.Failures), first.Message);

        // Its work left goes back to the queue at once: what is waited for is the end of the last run.
        var runs = Runs(engine);
        await RunAsync(engine);
        lock (runs)
            StringAssert.StartsWith(runs[0].Item2, "1 card written", "the ones that failed go last: " + string.Join(" | ", runs));
        Assert.IsTrue((await CardAsync(fixture, card.NoteId)).IsWritten);
    }

    [TestMethod]
    public async Task ByParts_OfALongNoteChanged_ItsChangedPartIsRead_AndWithMoreThanHalfChanged_ItIsWrittenWhole()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var filler = string.Join("\r\n\r\n", Enumerable.Range(1, 50).Select(i => $"Paragraph {i} about other things, {new string('x', 400)}."));
        var article = await fixture.AddNoteAsync("CPC article", $"The Amstrad CPC: {Cpc}.\r\n\r\n{filler}");
        var games = await fixture.AddNoteAsync("CPC games", $"Games of the Amstrad CPC: {Cpc}.");
        var monitor = await fixture.AddNoteAsync("CPC monitor", $"The monitor of the Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var (engine, _) = await InstallationAsync(fixture);
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);

        await ChangeAsync(fixture, article.NoteId, "\r\n\r\nThe shops kept selling the stock during 1986.");
        var prepared = await fixture.Service.Knowledge.PrepareCardAsync(new KnowledgeCardRequestDto { NoteId = card.NoteId });
        Assert.IsTrue(prepared.IsValid, prepared.ErrorMessage);
        Assert.IsNotNull(prepared.Entity.Update, "by parts");
        CollectionAssert.AreEqual(new[] { article.NoteId }, prepared.Entity.Update.Changed);
        Assert.AreEqual(2, prepared.Entity.Update.Unchanged.Count);
        var read = prepared.Entity.Sources.Notes.Single();
        Assert.IsTrue(read.Text.Length <= KnowledgeReadingRules.PerNote + 100, "still its passages");
        StringAssert.Contains(read.Text, "The shops kept selling the stock during 1986.", "what changed, though it doesn't name the subject");

        Assert.IsNull((await fixture.Service.Knowledge.PrepareCardAsync(new KnowledgeCardRequestDto { NoteId = card.NoteId, Rewrite = true })).Entity.Update,
            "«Rewrite»: whole");
        await ChangeAsync(fixture, games.NoteId, " It had 3D games.");
        Assert.IsNull((await fixture.Service.Knowledge.PrepareCardAsync(new KnowledgeCardRequestDto { NoteId = card.NoteId })).Entity.Update,
            "two of three changed: whole");
        _ = monitor;
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task AContradictionMarkedAsReviewed_LeavesToReview_AndStaysReviewedWhenItsNotesDontChange(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var history = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}. Launched in 1984.");
        var games = await fixture.AddNoteAsync("CPC games", $"Games of the Amstrad CPC: {Cpc}. Launched in 1985.");
        var monitor = await fixture.AddNoteAsync("CPC monitor", $"The monitor of the Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var round = 0;
        var contradiction = $"- #{history.NoteNumber} says 1984 and #{games.NoteNumber} says 1985 for its launch.";
        var (engine, _) = await InstallationAsync(fixture, request => AnswerAll(request, Interlocked.Increment(ref round), contradiction));
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);

        var toReview = (await fixture.Service.Knowledge.GetCardsToReviewAsync()).Entity;
        var item = toReview.Single();
        Assert.AreEqual(EnumKnowledgeReviewKind.Contradiction, item.Kind);
        CollectionAssert.AreEqual(new[] { history.NoteNumber, games.NoteNumber }, item.Notes);

        Assert.IsFalse((await fixture.Service.Knowledge.MarkContradictionReviewedAsync(new KnowledgeContradictionDto { NoteId = card.NoteId, Hash = "abc" })).IsValid);
        var marked = await fixture.Service.Knowledge.MarkContradictionReviewedAsync(new KnowledgeContradictionDto { NoteId = card.NoteId, Hash = item.Hash ,
            Comment = "Two dates: announced and delivered." });
        Assert.IsTrue(marked.IsValid, marked.ErrorMessage);
        Assert.IsFalse(marked.Entity.EditedByHand, "KNote wrote the mark");
        Assert.AreEqual(0, (await fixture.Service.Knowledge.GetCardsToReviewAsync()).Entity.Count);
        var text = (await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description;
        StringAssert.Contains(text, KnowledgeCard.ReviewedText);
        StringAssert.Contains(KnowledgeCard.PeopleNotes(text), ": Two dates: announced and delivered.");
        var calls = round;
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result, "the comment doesn't bring the card up to date");
        Assert.AreEqual(calls, round, "the comment doesn't bring the card up to date");

        // Another note changed: brought up to date by parts, the contradiction stays as it was, reviewed.
        await ChangeAsync(fixture, monitor.NoteId, " It came with a green screen.");
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        var info = await CardAsync(fixture, card.NoteId);
        CollectionAssert.AreEqual(new[] { item.Hash }, info.Header.ReviewedContradictions);
        CollectionAssert.AreEqual(new[] { item.Hash }, KnowledgeCard.ContradictionMarks((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description));
        text = (await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description;
        StringAssert.Contains(text, KnowledgeCard.ReviewedText, "still marked");
        StringAssert.Contains(KnowledgeCard.PeopleNotes(text), ": Two dates: announced and delivered.", "«People's notes» as it was");
        Assert.AreEqual(0, (await fixture.Service.Knowledge.GetCardsToReviewAsync()).Entity.Count);
    }

    [TestMethod]
    public async Task ArchiveKeepAndReactivate_ByWhoIsResponsible_AndACardEditedByHandIsToReview()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var source = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var (engine, _) = await InstallationAsync(fixture);
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        Assert.AreEqual(0, (await fixture.Service.Knowledge.GetCardsToReviewAsync()).Entity.Count, "written now: not proposed to archive");

        var kept = await fixture.Service.Knowledge.KeepCardAsync(card.NoteId);
        Assert.IsTrue(kept.IsValid, kept.ErrorMessage);
        Assert.IsNotNull(kept.Entity.Header.KeptDate);
        Assert.IsFalse(kept.Entity.EditedByHand);

        var archived = await fixture.Service.Knowledge.ArchiveCardAsync(card.NoteId);
        Assert.IsTrue(archived.IsValid, archived.ErrorMessage);
        Assert.IsTrue(archived.Entity.IsArchived);
        await ChangeAsync(fixture, source.NoteId, " It cost 199 pounds.");
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result, "archived: not brought up to date");

        var active = await fixture.Service.Knowledge.ReactivateCardAsync(card.NoteId);
        Assert.IsTrue(active.IsValid, active.ErrorMessage);
        Assert.IsFalse(active.Entity.IsArchived);
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result, "active again: brought up to date");

        var written = (await fixture.Service.Notes.GetAsync(card.NoteId)).Entity;
        written.Description = written.Description.Replace("## Facts", "A person wrote this.\r\n\r\n## Facts");
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(written)).IsValid);
        Assert.AreEqual(EnumKnowledgeReviewKind.EditedByHand, (await fixture.Service.Knowledge.GetCardsToReviewAsync()).Entity.Single().Kind);
        Assert.IsFalse((await fixture.Service.Knowledge.ArchiveCardAsync(source.NoteId)).IsValid, "not a card");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardEditedByHand_KeptAsEdited_LeavesToReview_UntilItIsEditedAgain_AndTheJobDoesntWriteIt(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var source = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var card = await CreateCardAsync(fixture, "Amstrad CPC");
        var (engine, _) = await InstallationAsync(fixture);
        Assert.AreEqual(EnumJobRunResult.Done, (await RunAsync(engine)).Result);
        Assert.IsFalse((await fixture.Service.Knowledge.KeepEditedCardAsync(card.NoteId)).IsValid, "as KNote wrote it: nothing to keep");

        var written = (await fixture.Service.Notes.GetAsync(card.NoteId)).Entity;
        written.Description = written.Description.Replace("## Facts", "A person wrote this.\r\n\r\n## Facts");
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(written)).IsValid);
        Assert.AreEqual(EnumKnowledgeReviewKind.EditedByHand, (await fixture.Service.Knowledge.GetCardsToReviewAsync()).Entity.Single().Kind);

        var kept = await fixture.Service.Knowledge.KeepEditedCardAsync(card.NoteId);
        Assert.IsTrue(kept.IsValid, kept.ErrorMessage);
        Assert.IsTrue(kept.Entity.EditedByHand, "still edited by hand");
        Assert.IsTrue(kept.Entity.EditKept);
        Assert.AreEqual(0, (await fixture.Service.Knowledge.GetCardsToReviewAsync()).Entity.Count);
        StringAssert.Contains((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description, "A person wrote this.", "the text of the person stays");

        await ChangeAsync(fixture, source.NoteId, " It cost 199 pounds.");
        Assert.AreEqual(EnumJobRunResult.NothingToDo, (await RunAsync(engine)).Result, "edited by hand: the job doesn't write it");

        written = (await fixture.Service.Notes.GetAsync(card.NoteId)).Entity;
        written.Description = written.Description.Replace("A person wrote this.", "A person wrote this again.");
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(written)).IsValid);
        var again = (await fixture.Service.Knowledge.GetCardsToReviewAsync()).Entity.Single();
        Assert.AreEqual(EnumKnowledgeReviewKind.EditedByHand, again.Kind, "edited again: to review again");
        Assert.IsFalse((await CardAsync(fixture, card.NoteId)).EditKept);
    }

    #region Helpers

    // A note changed by another origin than the one that created it: its own row in the history (a session of the same person and origin
    // within ten minutes is one row, and the note would be read as it is now).
    private static async Task ChangeAsync(SemanticIndexFixture fixture, Guid noteId, string added)
    {
        var note = (await fixture.Service.Notes.GetAsync(noteId)).Entity;
        note.Description += added;
        using (KntHistoryOrigin.Begin(EnumHistoryOrigin.Script))
            Assert.IsTrue((await fixture.Service.Notes.SaveAsync(note)).IsValid);
    }

    private static List<string> FactLines(string description) =>
        KnowledgeUpdateRules.Part(description, KnowledgeCard.FactsHeading).Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).ToList();

    // An answer that cites every note it receives: a batch, a line of each one; the final call, a fact of each note it cites (marked with the
    // round, so a fact written again is not the one before) and, if any, a contradiction.
    private static string AnswerAll(string request, int round, string contradiction = null!)
    {
        if (request.StartsWith("Read these notes", StringComparison.Ordinal))
            return string.Join("\n", System.Text.RegularExpressions.Regex.Matches(request, @"\[#(\d+)\]")
                .Select(m => $"- Something of the CPC (#{m.Groups[1].Value})").Distinct());
        var cited = System.Text.RegularExpressions.Regex.Matches(request, @"#(\d+)").Select(m => m.Groups[1].Value).Distinct().ToList();
        return $"A home computer.\n\n## Facts\n\n{string.Join("\n", cited.Select(n => $"- Fact {round} of the CPC (#{n})."))}\n\n" +
               $"## Timeline\n\nNone.\n\n## Open questions\n\nNone.\n\n## Contradictions\n\n{contradiction ?? "None."}";
    }

    private static async Task<NoteDto> CreateCardAsync(SemanticIndexFixture fixture, string name)
    {
        var created = await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = name });
        Assert.IsTrue(created.IsValid, created.ErrorMessage);
        return created.Entity;
    }

    private static async Task<KnowledgeCardInfoDto> CardAsync(SemanticIndexFixture fixture, Guid noteId) =>
        (await fixture.Service.Knowledge.GetCardsAsync()).Entity.Single(c => c.NoteId == noteId);

    private static async Task TurnOnAsync(SemanticIndexFixture fixture, int maxItems = 3)
    {
        var res = await fixture.Service.Jobs.SaveSettingsAsync(new JobsSettingsDto
        {
            Jobs = { new JobSettingsDto
            {
                Kind = JobKinds.KnowledgeMaintenance, Enabled = true, Schedule = new JobScheduleDto { EveryMinutes = 30 }, MaxItems = maxItems
            } }
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
    }

    // The job on, the recommended LLM the fake one, and an installation with its engine; the model answers each call with the parts of a card
    // citing the first note read.
    private async Task<(KntJobEngine Engine, FakeModel Model)> InstallationAsync(SemanticIndexFixture fixture, Func<string, string>? answer = null)
    {
        await TurnOnAsync(fixture);
        var models = (await fixture.Service.SystemValues.GetRepositoryAiModelsAsync()).Entity;
        models.LlmModel = Provider.Model;
        Assert.IsTrue((await fixture.Service.SystemValues.SaveRepositoryAiModelsAsync(models)).IsValid);
        var host = new TestJobHost("laptop");
        host.Add(RepositoryId, fixture.Service);
        fixture.Service.JobHost = host;
        var engine = new KntJobEngine(host);
        var model = new FakeModel(answer ?? Answer);
        engine.Register(new KnowledgeMaintenanceJob(() => [Provider], _ => model));
        engines.Add(engine);
        return (engine, model);
    }

    private static string Answer(string request)
    {
        var cited = System.Text.RegularExpressions.Regex.Match(request, @"\[#(\d+)\]") is { Success: true } m ? m.Groups[1].Value : "1";
        return request.StartsWith("Read these notes", StringComparison.Ordinal)
            ? $"- A home computer #{cited}"
            : $"A home computer (#{cited}).\n\n## Facts\n\n- A home computer (#{cited}).\n\n## Timeline\n\nNone.\n\n## Open questions\n\nNone.\n\n" +
              "## Contradictions\n\nNone.";
    }

    // The result and message of each run, in order: MoreWork goes back to the queue (its entry is Ready again, with that result); the last one
    // is Scheduled (once for each end: the engine may publish it again).
    private static List<(EnumJobRunResult, string)> Runs(KntJobEngine engine)
    {
        var runs = new List<(EnumJobRunResult, string)>();
        var ends = new HashSet<DateTime?>();
        engine.Changed += snapshot =>
        {
            if (snapshot.Kind != JobKinds.KnowledgeMaintenance || snapshot.Result is not EnumJobRunResult result)
                return;
            lock (runs)
                if (snapshot.State == EnumJobState.Ready || snapshot.State == EnumJobState.Scheduled && ends.Add(snapshot.Ended))
                    runs.Add((result, snapshot.Message));
        };
        return runs;
    }

    // A run of the job: the first one, by the schedule (the engine takes its lease in its tick); the next ones, asked for.
    private async Task<KntJobOutcome> RunAsync(KntJobEngine engine)
    {
        if (!ticked.Add(engine))
            return await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.KnowledgeMaintenance)).Within();
        var next = JobTestWaits.NextJobOf(engine, JobKinds.KnowledgeMaintenance);
        await engine.TickAsync();
        return await next.Within();
    }

    // A model that answers each call; how many it received.
    private sealed class FakeModel(Func<string, string> answer) : IChatClient
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The cards stream.");

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            var request = messages.Last(m => m.Role == ChatRole.User).Text;
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, answer(request));
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    #endregion
}
