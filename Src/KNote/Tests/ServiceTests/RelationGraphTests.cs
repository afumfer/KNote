using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The graph of a note (KNote Atlas, stage 3b, B15, Relations.GetGraphAsync) with a real repository: the relations of the people (solid, with
/// their type) and @DerivedFrom (dashed); the suggestions of the note as its group, only if asked for, without the pairs dismissed; the second
/// level; the limit of notes; never a note of the system.
/// </summary>
[TestClass]
public class RelationGraphTests
{
    private const string Keyboard = "Replaced the keyboard membrane of the Spectrum and cleaned the keyboard contacts with alcohol.";
    private const string Garden = "Planted tomatoes, lettuce and peppers in the garden beds this spring.";

    private readonly List<IDisposable> disposables = new();

    [TestCleanup]
    public void TestCleanup()
    {
        foreach (var disposable in disposables.AsEnumerable().Reverse())
            disposable.Dispose();
    }

    private async Task<SemanticIndexFixture> NewFixtureAsync(string orm = "Dapper")
    {
        var fixture = await SemanticIndexFixture.CreateAsync(orm);
        disposables.Add(fixture);
        return fixture;
    }

    private static async Task<RelationGraphDto> GraphAsync(SemanticIndexFixture fixture, Guid noteId, int levels = 1, bool suggested = true)
    {
        var res = await fixture.Service.Relations.GetGraphAsync(new RelationGraphRequest { NoteId = noteId, Levels = levels, Suggested = suggested });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity;
    }

    private static async Task RelateAsync(SemanticIndexFixture fixture, Guid fromId, Guid toId, Guid? typeId = null) =>
        Assert.IsTrue((await fixture.Service.Repository.TraceNotes.AddAsync(new TraceNoteDto
        {
            TraceNoteId = Guid.NewGuid(), FromId = fromId, ToId = toId, Weight = 1, TraceNoteTypeId = typeId
        })).IsValid);

    private static async Task<Guid> TypeAsync(SemanticIndexFixture fixture, string name)
    {
        var type = await fixture.Service.Repository.TraceNoteTypes.AddAsync(new TraceNoteTypeDto { TraceNoteTypeId = Guid.NewGuid(), Name = name });
        Assert.IsTrue(type.IsValid, type.ErrorMessage);
        return type.Entity.TraceNoteTypeId;
    }

    // The lines of the graph as «#from kind label #to».
    private static List<string> Lines(RelationGraphDto graph)
    {
        var numbers = graph.Nodes.ToDictionary(n => n.Key, n => n.NoteNumber);
        return graph.Edges.Select(e => $"#{numbers[e.FromKey]} {e.Kind} {e.Label} #{numbers[e.ToKey]}").ToList();
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task OneLevel_ThePeopleAndDerivedFrom_WithoutTheNotesOfTheSystem(string orm)
    {
        var fixture = await NewFixtureAsync(orm);
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var blocked = await fixture.AddNoteAsync("Order the membrane", Keyboard);
        var summary = await fixture.AddNoteAsync("Summary of the repairs", Garden);
        var sessionsType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.ChatSessionsTag })).Entity;
        var session = await fixture.AddNoteAsync("Session", Keyboard, noteTypeId: sessionsType.NoteTypeId);
        await RelateAsync(fixture, note.NoteId, blocked.NoteId, await TypeAsync(fixture, "Blocks"));
        await RelateAsync(fixture, summary.NoteId, note.NoteId, await TypeAsync(fixture, KntConst.DerivedFromTraceNoteType));
        await RelateAsync(fixture, session.NoteId, note.NoteId);

        var graph = await GraphAsync(fixture, note.NoteId, suggested: false);

        CollectionAssert.AreEqual(new[] { note.NoteNumber, blocked.NoteNumber, summary.NoteNumber }, graph.Nodes.Select(n => n.NoteNumber).ToList());
        Assert.AreEqual("n0", graph.Nodes[0].Key);
        Assert.AreEqual(0, graph.Nodes[0].More);
        CollectionAssert.AreEquivalent(new[]
        {
            $"#{note.NoteNumber} Person Blocks #{blocked.NoteNumber}",
            $"#{summary.NoteNumber} DerivedFrom Derived from #{note.NoteNumber}"
        }, Lines(graph));
        Assert.IsFalse((await fixture.Service.Relations.GetGraphAsync(new RelationGraphRequest { NoteId = session.NoteId })).IsValid,
            "a note of the system has no graph");
    }

    [TestMethod]
    public async Task TwoLevels_TheRelationsOfTheNeighbours()
    {
        var fixture = await NewFixtureAsync();
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var neighbour = await fixture.AddNoteAsync("Membrane", Keyboard);
        var far = await fixture.AddNoteAsync("Supplier", Garden);
        await RelateAsync(fixture, note.NoteId, neighbour.NoteId);
        await RelateAsync(fixture, far.NoteId, neighbour.NoteId);

        var one = await GraphAsync(fixture, note.NoteId, suggested: false);
        var two = await GraphAsync(fixture, note.NoteId, levels: 2, suggested: false);

        Assert.AreEqual(2, one.Nodes.Count);
        Assert.AreEqual(1, one.Levels);
        CollectionAssert.AreEqual(new[] { (note.NoteNumber, 0), (neighbour.NoteNumber, 1), (far.NoteNumber, 2) },
            two.Nodes.Select(n => (n.NoteNumber, n.Level)).ToList());
        Assert.AreEqual(2, two.Levels);
        CollectionAssert.AreEquivalent(new[] { $"#{note.NoteNumber} Person  #{neighbour.NoteNumber}", $"#{far.NoteNumber} Person  #{neighbour.NoteNumber}" },
            Lines(two));
    }

    [TestMethod]
    public async Task AtMostTheLimit_TheRestAsMore()
    {
        var fixture = await NewFixtureAsync();
        var note = await fixture.AddNoteAsync("Index", Garden);
        for (var i = 0; i < RelationGraphRules.MaxNotes + 2; i++)
        {
            var other = await fixture.AddNoteAsync($"Note {i}", Garden);
            await RelateAsync(fixture, note.NoteId, other.NoteId);
        }

        var graph = await GraphAsync(fixture, note.NoteId, suggested: false);

        Assert.HasCount(RelationGraphRules.MaxNotes, graph.Nodes);
        Assert.AreEqual(3, graph.Nodes[0].More);
        Assert.HasCount(RelationGraphRules.MaxNotes - 1, graph.Edges);
    }

    [TestMethod]
    public async Task TheSuggestions_AsTheGroupOfTheNote_OnlyIfAskedFor_WithoutTheDismissed()
    {
        var fixture = await NewFixtureAsync();
        var note = await fixture.AddNoteAsync("Spectrum repair", Keyboard);
        var similar = await fixture.AddNoteAsync("Spectrum keyboard", Keyboard);
        var dismissed = await fixture.AddNoteAsync("Spectrum membrane", Keyboard);
        await fixture.AddNoteAsync("Garden", Garden);
        await fixture.RunAsync();
        Assert.IsTrue((await fixture.Service.Relations.DismissAsync(new RelationPairDto { NoteId = note.NoteId, OtherNoteId = dismissed.NoteId })).IsValid);

        var withThem = await GraphAsync(fixture, note.NoteId);
        var without = await GraphAsync(fixture, note.NoteId, suggested: false);

        // The job off: the similar notes at the moment, as the group «Suggested by KNote».
        CollectionAssert.AreEqual(new[] { note.NoteNumber, similar.NoteNumber }, withThem.Nodes.Select(n => n.NoteNumber).ToList());
        var edge = withThem.Edges.Single();
        Assert.AreEqual((EnumRelationGraphEdgeKind.Suggested, EnumRelationGraphArrow.None), (edge.Kind, edge.Arrow));
        StringAssert.StartsWith(edge.Label, "Similar 0.");
        Assert.HasCount(1, without.Nodes);
        Assert.IsEmpty(without.Edges);
    }
}
