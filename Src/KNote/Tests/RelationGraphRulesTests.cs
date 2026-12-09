using KNote.Model.Core;
using KNote.Model.Dto;
using static KNote.Model.Core.RelationGraphRules;

namespace KNote.Tests;

/// <summary>
/// The graph of a note without the database (KNote Atlas, stage 3b, B15, RelationGraphRules): which notes go in it (levels, the limit, the
/// order of the kinds, 5 for each neighbour, «+N more»), which lines join them, and its text for Mermaid (the lines of each kind, the texts
/// escaped).
/// </summary>
[TestClass]
public class RelationGraphRulesTests
{
    private static readonly Guid Me = Guid.NewGuid();

    private static Link Person(Guid from, Guid to, string type = "Blocks", double weight = 1, int order = 0) =>
        new(from, to, EnumRelationGraphEdgeKind.Person, EnumRelationGraphArrow.Forward, type, weight, order);

    private static Link Derived(Guid from, Guid to) =>
        new(from, to, EnumRelationGraphEdgeKind.DerivedFrom, EnumRelationGraphArrow.Forward, "Derived from");

    private static Link Suggested(Guid from, Guid to, int order = 0, EnumRelationGraphArrow arrow = EnumRelationGraphArrow.None) =>
        new(from, to, EnumRelationGraphEdgeKind.Suggested, arrow, "Similar 0.80", 0, order);

    private static List<Guid> NewIds(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();

    [TestMethod]
    public void Neighbours_FirstThePeople_ThenDerivedFrom_ThenTheSuggestions_EachNoteOnce()
    {
        var (person, heavy, derived, suggested) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var links = new[]
        {
            Suggested(Me, suggested), Derived(derived, Me), Person(Me, person, weight: 1), Person(heavy, Me, weight: 3),
            Suggested(Me, person)  // already there as a relation of a person
        };

        CollectionAssert.AreEqual(new[] { heavy, person, derived, suggested }, Neighbours(Me, links));
    }

    [TestMethod]
    public void OneLevel_TheNoteAndItsRelations_AtMostTheLimit_WithTheRestAsMore()
    {
        var others = NewIds(MaxNotes + 5);
        var links = others.Select((o, i) => Person(Me, o, order: i)).ToList();

        var graph = Select(Me, links);

        Assert.AreEqual(MaxNotes, graph.Notes.Count);
        Assert.AreEqual(new Note(Me, 0, 6), graph.Notes[0], "the centre first, with the 6 left out");
        CollectionAssert.AreEqual(others.Take(MaxNotes - 1).ToList(), graph.Notes.Skip(1).Select(n => n.NoteId).ToList());
        Assert.IsTrue(graph.Notes.Skip(1).All(n => n.Level == 1 && n.More == 0), "a note whose relations were not read says nothing");
        Assert.AreEqual(MaxNotes - 1, graph.Links.Count);
    }

    [TestMethod]
    public void TwoLevels_AtMostFiveNewForEachNeighbour_AndTheirMore()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        var ofA = NewIds(7);
        var ofB = NewIds(2);
        var neighbourLinks = new Dictionary<Guid, IReadOnlyList<Link>>
        {
            [a] = new[] { Person(Me, a), Person(a, b) }.Concat(ofA.Select((o, i) => Person(a, o, order: i))).ToList(),
            [b] = new[] { Person(b, Me) }.Concat(ofB.Select(o => Person(o, b))).ToList()
        };

        var graph = Select(Me, new[] { Person(Me, a), Person(b, Me) }, neighbourLinks);

        CollectionAssert.AreEqual(new[] { Me, a, b }.Concat(ofA.Take(MaxPerNeighbour)).Concat(ofB).ToList(), graph.Notes.Select(n => n.NoteId).ToList());
        Assert.AreEqual(2, graph.Notes.Single(n => n.NoteId == a).More, "two of its seven left out");
        Assert.AreEqual(0, graph.Notes.Single(n => n.NoteId == b).More);
        Assert.IsTrue(graph.Notes.Where(n => ofA.Contains(n.NoteId) || ofB.Contains(n.NoteId)).All(n => n.Level == 2));
        Assert.AreEqual(1, graph.Links.Count(l => l.FromId == a && l.ToId == b), "the line between two neighbours, once");
        Assert.AreEqual(1, graph.Links.Count(l => l.FromId == Me && l.ToId == a), "read from both notes, once");
    }

    [TestMethod]
    public void TwoLevels_NeverMoreThanTheLimit()
    {
        var first = NewIds(30);
        var neighbourLinks = first.ToDictionary(f => f, f => (IReadOnlyList<Link>)NewIds(5).Select(o => Person(f, o)).ToList());

        var graph = Select(Me, first.Select(f => Person(Me, f)).ToList(), neighbourLinks);

        Assert.AreEqual(MaxNotes, graph.Notes.Count);
        Assert.AreEqual(9, graph.Notes.Count(n => n.Level == 2), "the first neighbour's five, four of the second one's");
        Assert.AreEqual(1, graph.Notes.Single(n => n.NoteId == first[1]).More);
        Assert.AreEqual(5, graph.Notes.Single(n => n.NoteId == first[2]).More, "the third one's, all left out");
    }

    [TestMethod]
    public void ASuggestion_OnceForEachPair_TheFirstOneRead()
    {
        var other = Guid.NewGuid();
        var fromMe = Suggested(Me, other) with { Label = "Similar 0.91" };
        var fromOther = Suggested(other, Me) with { Label = "Similar 0.90" };

        var graph = Select(Me, new[] { fromMe }, new Dictionary<Guid, IReadOnlyList<Link>> { [other] = new[] { fromOther } });

        Assert.AreEqual(fromMe, graph.Links.Single());
    }

    [TestMethod]
    public void Levels_AreOneOrTwo()
    {
        Assert.AreEqual(1, RelationGraphRules.Levels(0));
        Assert.AreEqual(2, RelationGraphRules.Levels(2));
        Assert.AreEqual(2, RelationGraphRules.Levels(5));
    }

    [TestMethod]
    public void ToMermaid_TheNotes_TheLinesOfEachKind_AndTheCentreMarked()
    {
        var graph = new RelationGraphDto
        {
            Nodes =
            {
                new() { Key = "n0", NoteNumber = 12, Topic = "Spectrum repair", More = 3 },
                new() { Key = "n1", NoteNumber = 7, Topic = "Keyboard" },
                new() { Key = "n2", NoteNumber = 8, Topic = "Summary" },
                new() { Key = "n3", NoteNumber = 9, Topic = "Cites" },
                new() { Key = "n4", NoteNumber = 10, Topic = "Similar" }
            },
            Edges =
            {
                new() { FromKey = "n0", ToKey = "n1", Kind = EnumRelationGraphEdgeKind.Person, Label = "Blocks" },
                new() { FromKey = "n2", ToKey = "n0", Kind = EnumRelationGraphEdgeKind.DerivedFrom, Label = "Derived from" },
                new() { FromKey = "n0", ToKey = "n3", Kind = EnumRelationGraphEdgeKind.Suggested, Arrow = EnumRelationGraphArrow.Both, Label = "Mentions ×2" },
                new() { FromKey = "n0", ToKey = "n4", Kind = EnumRelationGraphEdgeKind.Suggested, Arrow = EnumRelationGraphArrow.None, Label = "Similar 0.87" },
                new() { FromKey = "n1", ToKey = "n0", Kind = EnumRelationGraphEdgeKind.Person }
            }
        };

        var lines = ToMermaid(graph).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToList();

        CollectionAssert.AreEqual(new[]
        {
            "flowchart LR",
            "n0[\"#35;12 · Spectrum repair<br/>+3 more\"]",
            "n1[\"#35;7 · Keyboard\"]",
            "n2[\"#35;8 · Summary\"]",
            "n3[\"#35;9 · Cites\"]",
            "n4[\"#35;10 · Similar\"]",
            "n0 -->|\"Blocks\"| n1",
            "n2 -.->|\"Derived from\"| n0",
            "n0 <-.->|\"Mentions ×2\"| n3",
            "n0 -.-|\"Similar 0.87\"| n4",
            "n1 --> n0",
            "classDef kntCentre stroke-width:3px",
            "class n0 kntCentre"
        }, lines);
    }

    [TestMethod]
    public void ToMermaid_ATopicCantChangeTheDrawing()
    {
        var graph = new RelationGraphDto
        {
            Nodes = { new() { Key = "n0", NoteNumber = 1, Topic = "A \"quote\"] --> n9[<b>x</b> & `code` #12;\r\nend" } }
        };

        var label = ToMermaid(graph).Split('\n')[1].Trim();

        Assert.AreEqual("n0[\"#35;1 · A #quot;quote#quot;] --#gt; n9[#lt;b#gt;x#lt;/b#gt; #amp; #96;code#96; #35;12; end\"]", label);
    }

    [TestMethod]
    public void Shorten_OneLine_AtMostTheLength()
    {
        Assert.AreEqual("A topic", Shorten("  A\r\n topic "));
        var shortened = Shorten(new string('x', 100));
        Assert.AreEqual(MaxTopicLength, shortened.Length);
        Assert.IsTrue(shortened.EndsWith('…'));
    }
}
