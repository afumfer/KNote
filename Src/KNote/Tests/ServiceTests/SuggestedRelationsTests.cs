using System.Text.Json;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The suggested relations as the people see them (KNote Atlas, stage 3b, B9-B13): the group «Suggested by KNote» (Relations.GetSuggestedAsync)
/// with the job off (the similar notes at the moment, without the dismissed ones), with it on (what is kept) and in a note pending (calculated
/// at the moment, «Not saved yet»); confirming (a relation of the person, noted) and dismissing (not noted, never suggested again), on the pair.
/// </summary>
[TestClass]
public class SuggestedRelationsTests
{
    private const string Keyboard = "Replaced the keyboard membrane of the Spectrum and cleaned the keyboard contacts with alcohol.";
    private const string Garden = "Planted tomatoes, lettuce and peppers in the garden beds this spring.";

    private readonly List<KntJobEngine> engines = new();
    private readonly List<IDisposable> disposables = new();
    private readonly HashSet<KntJobEngine> ticked = new();
    private Guid repositoryId;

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

    // The job on and one run of it to its end (its first tick takes the lease).
    private async Task RunTheJobAsync(SemanticIndexFixture fixture)
    {
        var res = await fixture.Service.Jobs.SaveSettingsAsync(new JobsSettingsDto
        {
            Jobs = { new JobSettingsDto
            {
                Kind = JobKinds.RelationsMaintenance, Enabled = true, Schedule = new JobScheduleDto { EveryMinutes = 15 }, MaxItems = 100
            } }
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);

        var engine = engines.FirstOrDefault();
        if (engine == null)
        {
            var host = new TestJobHost("laptop");
            repositoryId = Guid.NewGuid();
            host.Add(repositoryId, fixture.Service);
            fixture.Service.JobHost = host;
            engine = new KntJobEngine(host);
            engine.Register(new RelationsMaintenanceJob());
            engines.Add(engine);
        }
        if (ticked.Add(engine))
        {
            var next = JobTestWaits.NextJobOf(engine, JobKinds.RelationsMaintenance);
            await engine.TickAsync();
            Assert.AreNotEqual(EnumJobRunResult.Failed, (await next).Result);
        }
        else
            await engine.CompletionAsync(engine.RunNow(repositoryId, JobKinds.RelationsMaintenance)).Within();
    }

    // B9: the changes seen up to a time after now, so no note is pending (in the tests everything changed a moment ago).
    private static async Task NothingPendingAsync(SemanticIndexFixture fixture)
    {
        var stored = (await fixture.Service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiRelationsStateKey)).Entity;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var state = JsonSerializer.Deserialize<RelationsStateDto>(stored.Value, options)!;
        Assert.IsTrue(state.FirstPassDone);
        state.ChangesSeenUntil = DateTime.Now.AddMinutes(1);
        stored.Value = JsonSerializer.Serialize(state, options);
        Assert.IsTrue((await fixture.Service.Repository.SystemValues.UpdateAsync(stored)).IsValid);
    }

    private static async Task<int> NumberAsync(SemanticIndexFixture fixture, Guid noteId) =>
        (await fixture.Service.Notes.GetAsync(noteId)).Entity.NoteNumber;

    private static async Task<NoteSuggestionsDto> GroupAsync(SemanticIndexFixture fixture, Guid noteId)
    {
        var res = await fixture.Service.Relations.GetSuggestedAsync(noteId);
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity;
    }

    private static async Task<List<TraceNoteDto>> SuggestionsBetweenAsync(SemanticIndexFixture fixture, Guid a, Guid b)
    {
        var types = (await fixture.Service.Repository.TraceNoteTypes.GetAllAsync()).Entity
            .Where(t => t.Name == KntConst.MentionsTraceNoteType || t.Name == KntConst.SimilarTraceNoteType)
            .Select(t => t.TraceNoteTypeId).ToHashSet();
        var all = (await fixture.Service.Repository.TraceNotes.GetAllByFromIdAsync(a)).Entity
            .Concat((await fixture.Service.Repository.TraceNotes.GetAllByToIdAsync(a)).Entity);
        return all.Where(t => (t.FromId == b || t.ToId == b) && t.TraceNoteTypeId is Guid id && types.Contains(id)).ToList();
    }

    [TestMethod]
    public async Task JobOff_TheGroupIsTheSimilarNotesAtTheMoment_WithoutMentions_NorTheDismissed_AndNoneWithoutTheIndex()
    {
        var fixture = await NewFixtureAsync();
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var copy = await fixture.AddNoteAsync("Spectrum keyboard", Keyboard);
        var other = await fixture.AddNoteAsync("Spectrum membrane", Keyboard);
        await fixture.AddNoteAsync("Garden", Garden + $" See #{await NumberAsync(fixture, note.NoteId)}.");

        Assert.IsFalse((await GroupAsync(fixture, note.NoteId)).Available, "without the job and without the index, no group");

        await fixture.RunAsync();
        var group = await GroupAsync(fixture, note.NoteId);
        Assert.AreEqual((true, false, false), (group.Available, group.JobOn, group.NotSavedYet));
        CollectionAssert.AreEquivalent(new[] { copy.NoteId, other.NoteId }, group.Relations.Select(r => r.NoteId).ToArray(), "no mentions");
        Assert.IsTrue(group.Relations.All(r => r.Similarity >= SemanticSearchRules.MinSimilarNotes && !string.IsNullOrEmpty(r.Fragment)));

        // B12: a pair dismissed, out of the group and of the similar notes of always, from either note.
        var dismissed = await fixture.Service.Relations.DismissAsync(new RelationPairDto { NoteId = copy.NoteId, OtherNoteId = note.NoteId });
        Assert.IsTrue(dismissed.IsValid, dismissed.ErrorMessage);
        Assert.AreEqual(other.NoteId, (await GroupAsync(fixture, note.NoteId)).Relations.Single().NoteId);
        var similar = await fixture.Service.SemanticSearch.GetSimilarNotesAsync(note.NoteId);
        Assert.IsTrue(similar.IsValid, similar.ErrorMessage);
        CollectionAssert.DoesNotContain(similar.Entity.Notes.Select(n => n.NoteId).ToArray(), copy.NoteId);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task JobOn_TheGroupIsWhatIsKept_InBothDirections_OneLineForEachPair(string orm)
    {
        var fixture = await NewFixtureAsync(orm);
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var copy = await fixture.AddNoteAsync("Spectrum keyboard", Keyboard + $" See #{await NumberAsync(fixture, note.NoteId)}.");
        var cited = await fixture.AddNoteAsync("Garden", Garden);
        await fixture.Service.Notes.SaveAsync(await ReloadedWithAsync(fixture, note.NoteId,
            $"{Keyboard} See #{await NumberAsync(fixture, cited.NoteId)} and #{await NumberAsync(fixture, cited.NoteId)}."));
        await fixture.RunAsync();
        await RunTheJobAsync(fixture);
        await NothingPendingAsync(fixture);

        var group = await GroupAsync(fixture, note.NoteId);

        Assert.AreEqual((true, true, false), (group.Available, group.JobOn, group.NotSavedYet));
        Assert.HasCount(2, group.Relations);
        var both = group.Relations[0];
        Assert.AreEqual((copy.NoteId, false, true), (both.NoteId, both.Cites, both.CitedBy), "similar first; it cites this note");
        Assert.IsNotNull(both.Similarity);
        var mention = group.Relations[1];
        Assert.AreEqual((cited.NoteId, true, false, 2, (double?)null), (mention.NoteId, mention.Cites, mention.CitedBy, mention.Times, mention.Similarity));
    }

    [TestMethod]
    public async Task APendingNote_IsCalculatedAtTheMoment_NotSavedYet()
    {
        var fixture = await NewFixtureAsync();
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var oldCited = await fixture.AddNoteAsync("Old", "A note.");
        var newCited = await fixture.AddNoteAsync("New", "A note.");
        var citing = await fixture.AddNoteAsync("Citing", $"See #{await NumberAsync(fixture, note.NoteId)}.");
        await fixture.Service.Notes.SaveAsync(await ReloadedWithAsync(fixture, note.NoteId, $"{Keyboard} See #{await NumberAsync(fixture, oldCited.NoteId)}."));
        await fixture.RunAsync();
        await RunTheJobAsync(fixture);
        await NothingPendingAsync(fixture);
        Assert.IsFalse((await GroupAsync(fixture, note.NoteId)).NotSavedYet);

        // Changed after the mark: its mentions from its text now; the ones of the others, kept.
        var changed = await ReloadedWithAsync(fixture, note.NoteId, $"{Keyboard} See #{await NumberAsync(fixture, newCited.NoteId)}.");
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(changed)).IsValid);
        await TouchHistoryAsync(fixture, note.NoteId, DateTime.Now.AddMinutes(2));

        var group = await GroupAsync(fixture, note.NoteId);

        Assert.IsTrue(group.NotSavedYet);
        Assert.IsTrue(group.Relations.Single(r => r.NoteId == newCited.NoteId).Cites);
        Assert.IsFalse(group.Relations.Any(r => r.NoteId == oldCited.NoteId), "no longer cited");
        Assert.IsTrue(group.Relations.Single(r => r.NoteId == citing.NoteId).CitedBy, "the mention of the other note, kept");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Confirm_MakesARelationOfThePerson_InPlaceOfTheSuggestionsOfThePair_Noted(string orm)
    {
        var fixture = await NewFixtureAsync(orm);
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var citing = await fixture.AddNoteAsync("Spectrum keyboard", Keyboard + $" See #{await NumberAsync(fixture, note.NoteId)}.");
        await fixture.RunAsync();
        await RunTheJobAsync(fixture);
        Assert.HasCount(3, await SuggestionsBetweenAsync(fixture, note.NoteId, citing.NoteId), "the mention and the similar ones, from both notes");
        var type = (await fixture.Service.TraceNoteTypes.SaveAsync(new TraceNoteTypeDto { Name = "Same repair" })).Entity;
        var similarity = (await GroupAsync(fixture, note.NoteId)).Relations.Single().Similarity;

        // B11: a mention, from the note that cites.
        var confirmed = await fixture.Service.Relations.ConfirmAsync(new RelationConfirmDto
        {
            NoteId = note.NoteId, OtherNoteId = citing.NoteId, Outgoing = false, TraceNoteTypeId = type.TraceNoteTypeId,
            Mentions = true, Similarity = similarity, Order = 3, Weight = 2.5
        });

        Assert.IsTrue(confirmed.IsValid, confirmed.ErrorMessage);
        Assert.AreEqual((citing.NoteId, note.NoteId, type.TraceNoteTypeId), (confirmed.Entity.FromId, confirmed.Entity.ToId, confirmed.Entity.TraceNoteTypeId));
        var saved = (await fixture.Service.Notes.GetTraceNotesFromAsync(note.NoteId)).Entity.Single();
        Assert.AreEqual((3, 2.5), (saved.Order, saved.Weight), "the order and weight chosen");
        Assert.IsEmpty(await SuggestionsBetweenAsync(fixture, note.NoteId, citing.NoteId));
        Assert.AreEqual(confirmed.Entity.TraceNoteId, (await fixture.Service.Notes.GetTraceNotesFromAsync(note.NoteId)).Entity.Single().TraceNoteId, "incoming");
        var history = (await fixture.Service.History.GetNoteHistoryAsync(note.NoteId)).Entity.Rows;
        Assert.IsTrue(history.Any(r => r.RegistryMessage.Contains("(suggested by KNote · Mentions · Similar ")), string.Join(" | ", history.Select(r => r.RegistryMessage)));
        Assert.IsEmpty((await GroupAsync(fixture, note.NoteId)).Relations);

        var again = await fixture.Service.Relations.ConfirmAsync(new RelationConfirmDto { NoteId = note.NoteId, OtherNoteId = citing.NoteId });
        Assert.IsFalse(again.IsValid, "already related");
        await RunTheJobAsync(fixture);
        Assert.IsEmpty(await SuggestionsBetweenAsync(fixture, note.NoteId, citing.NoteId), "the job never suggests it again");
    }

    [TestMethod]
    public async Task Confirm_RefusesTheTypesOfKNote_TheSystemNotes_AndAPairDismissed()
    {
        var fixture = await NewFixtureAsync();
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var other = await fixture.AddNoteAsync("Spectrum keyboard", Keyboard);
        var sessionsType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.ChatSessionsTag })).Entity;
        var session = await fixture.AddNoteAsync("Session", Keyboard, noteTypeId: sessionsType.NoteTypeId);
        await fixture.RunAsync();
        await RunTheJobAsync(fixture);
        var similarType = (await fixture.Service.Repository.TraceNoteTypes.GetAllAsync()).Entity.Single(t => t.Name == KntConst.SimilarTraceNoteType);

        Assert.IsFalse((await fixture.Service.Relations.ConfirmAsync(new RelationConfirmDto
            { NoteId = note.NoteId, OtherNoteId = other.NoteId, TraceNoteTypeId = similarType.TraceNoteTypeId })).IsValid);
        Assert.IsFalse((await fixture.Service.Relations.ConfirmAsync(new RelationConfirmDto { NoteId = note.NoteId, OtherNoteId = session.NoteId })).IsValid);
        Assert.IsFalse((await fixture.Service.Relations.ConfirmAsync(new RelationConfirmDto { NoteId = note.NoteId, OtherNoteId = note.NoteId })).IsValid);
        Assert.IsFalse((await GroupAsync(fixture, session.NoteId)).Available, "a note of the system has no group");

        Assert.IsTrue((await fixture.Service.Relations.DismissAsync(new RelationPairDto { NoteId = note.NoteId, OtherNoteId = other.NoteId })).IsValid);
        Assert.IsFalse((await fixture.Service.Relations.ConfirmAsync(new RelationConfirmDto { NoteId = other.NoteId, OtherNoteId = note.NoteId })).IsValid);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Dismiss_DeletesTheSuggestionsOfThePair_NotNoted_AndTheyDoNotComeBack(string orm)
    {
        var fixture = await NewFixtureAsync(orm);
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var citing = await fixture.AddNoteAsync("Spectrum keyboard", Keyboard + $" See #{await NumberAsync(fixture, note.NoteId)}.");
        await fixture.RunAsync();
        await RunTheJobAsync(fixture);
        Assert.HasCount(3, await SuggestionsBetweenAsync(fixture, note.NoteId, citing.NoteId));
        var historyBefore = (await fixture.Service.History.GetNoteHistoryAsync(note.NoteId)).Entity.Total;

        var pair = new RelationPairDto { NoteId = note.NoteId, OtherNoteId = citing.NoteId };
        Assert.IsTrue((await fixture.Service.Relations.DismissAsync(pair)).IsValid);
        Assert.IsTrue((await fixture.Service.Relations.DismissAsync(pair)).IsValid, "already dismissed: nothing");

        Assert.IsEmpty(await SuggestionsBetweenAsync(fixture, note.NoteId, citing.NoteId));
        Assert.AreEqual(historyBefore, (await fixture.Service.History.GetNoteHistoryAsync(note.NoteId)).Entity.Total, "B14: not noted");
        Assert.IsEmpty((await fixture.Service.Notes.GetTraceNotesFromAsync(note.NoteId)).Entity, "the readings of always do not give it");
        await RunTheJobAsync(fixture);
        Assert.IsEmpty(await SuggestionsBetweenAsync(fixture, note.NoteId, citing.NoteId), "the job does not suggest it again");
        Assert.IsEmpty((await GroupAsync(fixture, citing.NoteId)).Relations);
    }

    // The note as it is stored, with another text (a NoteDto saved before cannot be saved again as it is: see the tests of the job).
    private static async Task<NoteDto> ReloadedWithAsync(SemanticIndexFixture fixture, Guid noteId, string description)
    {
        var note = (await fixture.Service.Notes.GetAsync(noteId)).Entity;
        note.Description = description;
        return note;
    }

    // B9: the last change of a note after the mark: its last row of the history, later.
    private static async Task TouchHistoryAsync(SemanticIndexFixture fixture, Guid noteId, DateTime at)
    {
        var last = (await fixture.Service.Repository.History.GetLastAsync(HistoryEntities.Note, noteId)).Entity;
        Assert.IsNotNull(last);
        await fixture.Service.Repository.History.WriteAsync(new KLogWriteDto
        {
            Row = new KLogDto
            {
                KLogId = Guid.NewGuid(), EntityName = HistoryEntities.Note, EntityId = noteId, EntityTitle = last.EntityTitle,
                RegistryDateTime = at, LastDateTime = at, UserName = "test", RegistryMessage = "Touched", Fields = last.Fields
            }
        });
    }
}
