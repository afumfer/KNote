using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// «Add to a card…» (KNote Atlas, stage 5, 5.5c) without the AI: which notes are new for a card and how many it can have, what it says
/// before and after, and the cards a new one looks like.
/// </summary>
[TestClass]
public class KnowledgeAddRulesTests
{
    private static List<Guid> Ids(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();

    private static KnowledgeCardInfoDto Card(int number, string name, IEnumerable<Guid>? read = null, IEnumerable<Guid>? start = null,
        IEnumerable<Guid>? added = null) => new()
    {
        NoteId = Guid.NewGuid(), NoteNumber = number, Name = name, State = KntConst.KnowledgeActive,
        Header = new KnowledgeCardHeaderDto
        {
            Date = read == null ? null : new DateTime(2026, 12, 1),
            Sources = (read ?? []).Select(id => new ExtractionHeaderSourceDto { NoteId = id }).ToList(),
            StartNoteIds = (start ?? []).ToList(), AddedNoteIds = (added ?? []).ToList()
        }
    };

    [TestMethod]
    public void For_OnlyTheNewOnes_TheBestFirst_WithBothLimits()
    {
        var ids = Ids(30);
        var plan = KnowledgeAddRules.For(Card(1, "QL", read: ids.Take(3), start: ids.Skip(3).Take(2)), ids.Concat(ids));

        CollectionAssert.AreEqual(ids.Skip(5).Take(20).ToList(), plan.ToAdd, "twenty each time, in their order");
        Assert.AreEqual((5, 5), (plan.AlreadyThere, plan.LeftOut));

        var almostFull = KnowledgeAddRules.For(Card(1, "QL", start: Ids(20), added: Ids(38)), ids);
        Assert.AreEqual((2, 0, 28), (almostFull.ToAdd.Count, almostFull.AlreadyThere, almostFull.LeftOut), "sixty in all");
        Assert.IsEmpty(KnowledgeAddRules.For(Card(1, "QL", added: Ids(60)), ids).ToAdd);
        Assert.IsEmpty(KnowledgeAddRules.For(null!, null!).ToAdd);
    }

    [TestMethod]
    public void AddTo_TheyArePending_UntilTheyAreRead_AndNotCountedInTheSettings()
    {
        var ids = Ids(3);
        var header = new KnowledgeCardHeaderDto { StartNoteIds = { ids[0] } };
        KnowledgeAddRules.AddTo(header, ids.Skip(1));
        KnowledgeAddRules.AddTo(header, ids.Skip(1));

        CollectionAssert.AreEqual(ids, KnowledgeAddRules.Chosen(header));
        CollectionAssert.AreEqual(ids.Skip(1).ToList(), KnowledgeAddRules.Pending(header));
        header.Sources.Add(new ExtractionHeaderSourceDto { NoteId = ids[1] });
        CollectionAssert.AreEqual(new[] { ids[2] }, KnowledgeAddRules.Pending(header), "one its search found meanwhile is read already");
        Assert.AreEqual(42, KnowledgeAddRules.MaxSources(40, header));
        Assert.AreEqual(60, KnowledgeAddRules.MaxSources(40, new KnowledgeCardHeaderDto { AddedNoteIds = Ids(35) }));
        Assert.AreEqual(40, KnowledgeAddRules.MaxSources(40, null!));
    }

    [TestMethod]
    public void MaxFacts_MoreOnceAPersonAddedNotes_AndTheModelIsAskedForThem()
    {
        var added = new KnowledgeCardHeaderDto { AddedNoteIds = Ids(1) };
        Assert.AreEqual((60, 40, 40), (KnowledgeAddRules.MaxFacts(added), KnowledgeAddRules.MaxFacts(new KnowledgeCardHeaderDto()), KnowledgeAddRules.MaxFacts(null!)));

        var update = new KnowledgeCardUpdateDto { KeptFacts = string.Join("\n", Enumerable.Range(1, 29).Select(i => $"- Fact {i} (#12).")) };
        StringAssert.Contains(KnowledgeWritingRules.UpdateRequest("QL", null!, 600, update, 1, ["x"], "", "", maxFacts: 60), "at most 31, one per line");
        StringAssert.Contains(KnowledgeWritingRules.UpdateRequest("QL", null!, 600, update, 1, ["x"], "", ""), "at most 11, one per line");
        StringAssert.Contains(KnowledgeWritingRules.FinalRequest("QL", null!, 600, 1, ["x"], "", "", maxFacts: 60), "at most 60, one per line");
        Assert.IsGreaterThan(KnowledgeWritingRules.FinalWords(600), KnowledgeWritingRules.FinalWords(600, 60), "with room for them in the answer");
    }

    [TestMethod]
    public void TheHeader_KeepsTheNotesAdded_WrittenAndRead()
    {
        var previous = new KnowledgeCardHeaderDto();
        KnowledgeAddRules.AddTo(previous, Ids(2));
        var read = System.Text.Json.JsonSerializer.Deserialize<KnowledgeCardHeaderDto>(System.Text.Json.JsonSerializer.Serialize(previous))!;

        CollectionAssert.AreEqual(previous.AddedNoteIds, read.AddedNoteIds);
        CollectionAssert.AreEqual(previous.PendingNoteIds, read.PendingNoteIds);
        Assert.IsEmpty(System.Text.Json.JsonSerializer.Deserialize<KnowledgeCardHeaderDto>("{}")!.PendingNoteIds, "a card of before");
    }

    [TestMethod]
    public void Cards_OnlyTheActiveOnes_ByName()
    {
        var archived = Card(3, "Alfa"); archived.State = KntConst.KnowledgeArchived;
        var noHeader = Card(4, "Beta"); noHeader.Header = null;

        var cards = KnowledgeAddRules.Cards([Card(2, "Z80"), archived, Card(1, "épsilon"), noHeader]);

        CollectionAssert.AreEqual(new[] { "#1 épsilon", "#2 Z80" }, cards.Select(KnowledgeAddRules.Card).ToList());
    }

    [TestMethod]
    public void TheTexts_BeforeAndAfter()
    {
        var ids = Ids(25);
        var card = Card(871, "Sinclair QL", read: ids.Take(2));

        Assert.AreEqual("20 notes to add · 2 it has already · 3 left out (at most 20 each time and 60 chosen for a card). «Update now» reads them, or the job «Knowledge base».",
            KnowledgeAddRules.Preview(card, ids));
        Assert.AreEqual("no note to add · 2 it has already.", KnowledgeAddRules.Preview(card, ids.Take(2)));
        Assert.AreEqual("", KnowledgeAddRules.Preview(null!, ids));
        Assert.AreEqual("«Sinclair QL»: 1 note added. «Update now» reads them, or the job «Knowledge base».",
            KnowledgeAddRules.Added(new KnowledgeAddedNotesDto { Card = card, Added = 1 }));
        StringAssert.Contains(KnowledgeAddRules.Preview(Card(1, "New"), ids.Take(1)), "«Write now»");
        card.EditedByHand = true;
        StringAssert.Contains(KnowledgeAddRules.Preview(card, ids), "The card was edited by hand: only «Rewrite» reads them.");
    }

    // 5.6b: the box of a candidate added to a card.
    [TestMethod]
    public void VariantText_OnlyWithAnotherNameThatCanBeATerm()
    {
        var card = Card(871, "Sinclair QL");

        Assert.AreEqual("Propose «QL» for the glossary, as another way of writing «Sinclair QL»", KnowledgeAddRules.VariantText("QL", card));
        Assert.IsNull(KnowledgeAddRules.VariantText("QL", null!));
        Assert.IsNull(KnowledgeAddRules.VariantText("sinclair ql", card), "the same name");
        Assert.IsNull(KnowledgeAddRules.VariantText("QL, QLNET", card), "with a comma");

        var added = new KnowledgeAddedNotesDto { Card = card, AlreadyThere = 1, VariantProposed = true };
        StringAssert.EndsWith(KnowledgeAddRules.Added(added, "QL"), " «QL» waits in «Proposed terms» of the glossary.");
        added.VariantProposed = false;
        StringAssert.Contains(KnowledgeAddRules.Added(added, "QL"), "«QL» was not proposed");
        Assert.IsFalse(KnowledgeAddRules.Added(added).Contains("proposed"));
    }

    [TestMethod]
    public void Similar_ByTheName_AsWholeWords_OrByHalfOfItsNotes()
    {
        var ids = Ids(4);
        var ql = Card(871, "Sinclair QL");
        var qlnet = Card(873, "QLNET");
        var minerva = Card(874, "Minerva", read: ids.Take(2));
        var cards = new[] { minerva, qlnet, ql };

        string[] Names(string name, IEnumerable<Guid>? notes = null) => KnowledgeAddRules.Similar(name, notes!, cards).Select(c => c.Name).ToArray();

        CollectionAssert.AreEqual(new[] { "Sinclair QL" }, Names("QL"), "not QLNET: whole words");
        CollectionAssert.AreEqual(new[] { "Sinclair QL" }, Names("sinclair ql  computers"));
        CollectionAssert.AreEqual(new[] { "Minerva" }, Names("A ROM", ids));
        Assert.IsEmpty(Names("A ROM", Ids(3).Concat(ids.Take(2))), "two of five");
        CollectionAssert.AreEqual(new[] { "Sinclair QL", "Minerva" }, Names("SINCLAIR QL", ids), "the same name first");
        Assert.IsEmpty(Names(""));
        Assert.IsEmpty(Names("Amiga"));
    }

    [TestMethod]
    public void SimilarText_WarnsWithTheCards_OrNothing()
    {
        var archived = Card(5, "QL games"); archived.State = KntConst.KnowledgeArchived;

        Assert.AreEqual("It looks like #871 Sinclair QL, #5 QL games (archived). If it is the same subject, don't create another card: " +
            "«Add to a card…» adds its notes to that one.", KnowledgeAddRules.SimilarText("QL", [], [archived, Card(871, "Sinclair QL")]));
        Assert.AreEqual("It looks like #871 Sinclair QL. If it is the same subject, use that card instead of another one.",
            KnowledgeAddRules.SimilarText("QL", null!, [Card(871, "Sinclair QL")]), "a new card by hand: no notes to add");
        Assert.AreEqual(871, KnowledgeAddRules.ProposedCard("QL games", Ids(1), [archived, Card(871, "QL")])!.NoteNumber, "never an archived one");
        Assert.IsNull(KnowledgeAddRules.SimilarText("Amiga", null!, [archived]));
        Assert.IsNull(KnowledgeAddRules.SimilarText("Amiga", null!, null!));
    }

    [TestMethod]
    public void ACardWithNotesAdded_IsDue_AndSaysSoInTheList_UntilTheyAreRead()
    {
        var ids = Ids(3);
        var card = Card(1, "QL", read: ids.Take(1));
        KnowledgeAddRules.AddTo(card.Header, ids.Skip(1));

        var due = KnowledgeMaintenanceRules.Due(card, ids.ToHashSet(), null, null);
        Assert.AreEqual(EnumKnowledgeDueReason.NotesAdded, due.Reason);
        Assert.AreEqual(EnumKnowledgeDueReason.None, KnowledgeMaintenanceRules.Due(card, ids.Take(1).ToHashSet(), null, null).Reason,
            "the ones deleted don't make it due");
        Assert.AreEqual("2 notes to read", KnowledgeSectionRules.Mark(card));
        card.EditedByHand = true;
        Assert.AreEqual("Edited by hand · 2 notes to read", KnowledgeSectionRules.Mark(card));
        card.EditedByHand = false;
        card.Header.PendingNoteIds.Clear();
        Assert.AreEqual("", KnowledgeSectionRules.Mark(card));
        Assert.AreEqual(EnumKnowledgeDueReason.None, KnowledgeMaintenanceRules.Due(card, ids.ToHashSet(), null, null).Reason);
    }
}
