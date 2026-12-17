using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// A card of the knowledge base brought up to date by parts, without the AI (KNote Atlas, stage 5, K17, K18, K19): its facts and
/// contradictions that stay as they are, the ones to review and the ones taken out; the card built again with the ones that stay exact;
/// when it is written whole; the paragraphs changed of a long note; what the AI receives; and the proposal to archive a still card.
/// </summary>
[TestClass]
public class KnowledgeUpdateRulesTests
{
    private static readonly Guid N12 = Guid.NewGuid();
    private static readonly Guid N13 = Guid.NewGuid();
    private static readonly Guid N14 = Guid.NewGuid();
    private static readonly DateTime Written = new(2026, 12, 1, 3, 0, 0);

    private static PeriodNoteDto Note(Guid id, int number, string text) => new() { NoteId = id, NoteNumber = number, Topic = $"Note {number}", Text = text };

    // A card written whole from #12, #13 and #14.
    private static string Card(KnowledgeCardHeaderDto? previous = null) => KnowledgeCard.Build(new KnowledgeCardSaveDto
    {
        Request = new KnowledgeCardRequestDto { NoteId = Guid.NewGuid() },
        Model = "fake-llm",
        CurrentState = "The QL was a computer of Sinclair (#12).",
        Facts = "- It was launched in 1984 (#12).\n- Its CPU was a 68008 (#12, #13).\n- It had two microdrives (#14).\n- It cost 399 pounds (#13).",
        Timeline = "- 1984-01-12: launched (#12)",
        OpenQuestions = "- How many were sold? (#12)",
        Contradictions = "- #12 says 1984 and #13 says 1985 for its launch.\n- #12 says two drives and #14 says one.",
        Prepared = new KnowledgeCardPreparedDto
        {
            Card = new KnowledgeCardInfoDto { Name = "Sinclair QL" },
            Sources = new ExtractionPreparedDto
            {
                Notes = new List<PeriodNoteDto> { Note(N12, 12, "The QL."), Note(N13, 13, "A 68008."), Note(N14, 14, "Microdrives.") }
            }
        }
    }, Written, null!, new List<KnowledgeCard.Related>(), new List<string>(), previous!);

    private static readonly Dictionary<Guid, int> Numbers = new() { [N12] = 12, [N13] = 13, [N14] = 14 };

    private static string Facts(string card) => KnowledgeUpdateRules.Part(card, KnowledgeCard.FactsHeading);

    [TestMethod]
    public void Facts_OfNotesUnchangedStay_OfChangedToReview_OfDeletedTakenOut()
    {
        var card = Card();
        var lines = Facts(card).Split('\n');

        var split = KnowledgeUpdateRules.Facts(card, new HashSet<Guid> { N14 }, new HashSet<Guid> { N13 }, Numbers);

        Assert.AreEqual(2, split.Kept.Count);
        Assert.AreEqual(lines[0], split.Kept[0], "a fact of a note unchanged stays exactly as it is, with its mark");
        Assert.AreEqual($"- Its CPU was a 68008 (#12). <!-- knt-fact {N12} -->", split.Kept[1], "only the citation of the note deleted goes");
        CollectionAssert.AreEqual(new[] { "- It had two microdrives (#14)." }, split.ToReview, "to review, without its mark");
    }

    [TestMethod]
    public void Contradictions_WithANoteDeletedTakenOut_WithAChangedOneToReview_TheOthersStay()
    {
        var card = Card();
        var all = KnowledgeUpdateRules.Contradictions(card, new HashSet<int>(), new HashSet<int>());
        Assert.AreEqual(2, all.Kept.Count);

        var split = KnowledgeUpdateRules.Contradictions(card, new HashSet<int> { 14 }, new HashSet<int>());
        CollectionAssert.AreEqual(new[] { all.Kept[0] }, split.Kept);
        CollectionAssert.AreEqual(new[] { "- #12 says two drives and #14 says one." }, split.ToReview);

        Assert.AreEqual(0, KnowledgeUpdateRules.Contradictions(card, new HashSet<int>(), new HashSet<int> { 12 }).Kept.Count);
    }

    [TestMethod]
    public void WithoutNotes_TheBracketsLeftEmptyGo_TheSentenceStays()
    {
        Assert.AreEqual($"- It cost 399 pounds. <!-- knt-fact {N12} -->",
            KnowledgeUpdateRules.WithoutNotes($"- It cost 399 pounds (#13). <!-- knt-fact {N12},{N13} -->", new[] { N12, N13 }, new HashSet<Guid> { N13 }, Numbers));
        Assert.AreEqual($"- It sold well (#12, #14). <!-- knt-fact {N12},{N14} -->",
            KnowledgeUpdateRules.WithoutNotes($"- It sold well (#12, #13, #14). <!-- knt-fact {N12},{N13},{N14} -->", new[] { N12, N13, N14 },
                new HashSet<Guid> { N13 }, Numbers), "#130 or #1 are not #13");
    }

    [TestMethod]
    public void WriteWhole_NoSourcesOrMoreThanHalfChanged()
    {
        Assert.IsTrue(KnowledgeUpdateRules.WriteWhole(0, 0));
        Assert.IsFalse(KnowledgeUpdateRules.WriteWhole(10, 5));
        Assert.IsTrue(KnowledgeUpdateRules.WriteWhole(10, 6));
        Assert.IsFalse(KnowledgeUpdateRules.WriteWhole(3, 1));
    }

    [TestMethod]
    public void Build_ByParts_TheFactsThatStayExact_OfTheAiOnlyTheOnesOfTheNotesReadNow()
    {
        var before = Card();
        var header = KnowledgeCard.ReadHeader(before)!;
        var reviewed = KnowledgeCard.ContradictionMarks(before)[0];
        header.ReviewedContradictions.Add(reviewed);
        before = KnowledgeCard.WithHeader(before, header);
        var beforeLines = Facts(before).Split('\n');

        var updated = KnowledgeCard.Build(new KnowledgeCardSaveDto
        {
            Request = new KnowledgeCardRequestDto { NoteId = Guid.NewGuid() },
            Model = "fake-llm",
            CurrentState = "The QL was a computer of Sinclair (#12) with one microdrive (#14).",
            Facts = "- It had one microdrive (#14).\n- It was launched in 1984, as said again (#12).\n- Its drives used tape (#14, #12).",
            Timeline = "- 1984-01-12: launched (#12)",
            Contradictions = "- #12 says 1984 and #13 says 1985, again.\n- #12 says two drives and #14 says one, still.",
            Prepared = new KnowledgeCardPreparedDto
            {
                Card = new KnowledgeCardInfoDto { Name = "Sinclair QL" },
                Sources = new ExtractionPreparedDto { Notes = new List<PeriodNoteDto> { Note(N14, 14, "One microdrive.") } },
                Update = new KnowledgeCardUpdateDto
                {
                    Since = Written, Changed = new List<Guid> { N14 },
                    Unchanged = header.Sources.Where(s => s.NoteId != N14).ToList()
                }
            }
        }, Written.AddDays(1), null!, new List<KnowledgeCard.Related>(), new List<string>(), header, before);

        var facts = Facts(updated).Split('\n');
        CollectionAssert.AreEqual(new[] { beforeLines[0], beforeLines[1], beforeLines[3] }, facts.Take(3).ToArray(), "the ones that stay, exact and first");
        Assert.AreEqual(5, facts.Length, "the two of #14; not the one said again of #12");
        StringAssert.Contains(facts[3], "one microdrive (#14).");
        StringAssert.Contains(facts[4], $"knt-fact {N14},{N12}");

        var after = KnowledgeCard.ReadHeader(updated)!;
        CollectionAssert.AreEquivalent(new[] { 12, 13, 14 }, after.Sources.Select(s => s.NoteNumber).ToArray());
        Assert.AreEqual(header.Sources.First(s => s.NoteId == N12).Hash, after.Sources.First(s => s.NoteId == N12).Hash, "an unchanged one as it was");
        Assert.AreNotEqual(header.Sources.First(s => s.NoteId == N14).Hash, after.Sources.First(s => s.NoteId == N14).Hash, "the one read now, its fingerprint now");

        var contradictions = KnowledgeCard.ContradictionMarks(updated);
        Assert.AreEqual(2, contradictions.Count, "the one of #12 and #13 as it was (not again), the one of #14 as the AI wrote it now");
        Assert.AreEqual(reviewed, contradictions[0]);
        CollectionAssert.AreEqual(new[] { reviewed }, after.ReviewedContradictions, "the reviewed one stays reviewed");
        Assert.IsTrue(KnowledgeCard.IsAsWritten(updated));
        StringAssert.Contains(updated, "3 notes · brought up to date: 1 note read");
    }

    [TestMethod]
    public void Passages_OfANoteChanged_TheParagraphsChangedReadEvenIfTheyDontNameTheSubject()
    {
        var paragraphs = Enumerable.Range(1, 40).Select(i => $"Paragraph {i} about other things, {new string('x', 400)}.").ToList();
        var before = string.Join("\n\n", paragraphs);
        var now = before + "\n\nAfter Amstrad bought it, the shops kept selling the stock during 1986.";

        Assert.IsFalse(KnowledgeReadingRules.Passages(now, new[] { "Sinclair QL" }, 5_000).Contains("Amstrad"));
        StringAssert.Contains(KnowledgeReadingRules.Passages(now, new[] { "Sinclair QL" }, 5_000, before), "the shops kept selling the stock during 1986");
        Assert.AreEqual(0, KnowledgeReadingRules.Changed(paragraphs, before.Replace("  ", " ").ToUpperInvariant()).Count, "case and spaces don't count");
    }

    [TestMethod]
    [DataRow(true, 4)]
    [DataRow(false, 0)]
    public void Build_ByParts_WithNotesAdded_NoFactThatStaysIsLeftOutForTheNewOnes(bool added, int stay)
    {
        var before = Card();
        var header = KnowledgeCard.ReadHeader(before)!;
        var n15 = Guid.NewGuid();
        header.AddedNoteIds.Add(n15);

        var updated = KnowledgeCard.Build(new KnowledgeCardSaveDto
        {
            Request = new KnowledgeCardRequestDto { NoteId = Guid.NewGuid() },
            Model = "fake-llm",
            Facts = string.Join("\n", Enumerable.Range(1, 60).Select(i => $"- New {i} (#15).")),
            Prepared = new KnowledgeCardPreparedDto
            {
                Card = new KnowledgeCardInfoDto { Name = "Sinclair QL" },
                Sources = new ExtractionPreparedDto { Notes = new List<PeriodNoteDto> { Note(n15, 15, "More.") } },
                Update = new KnowledgeCardUpdateDto { Since = Written, New = { n15 }, Added = added ? [n15] : [], Unchanged = header.Sources }
            }
        }, Written.AddDays(1), null!, new List<KnowledgeCard.Related>(), new List<string>(), header, before);

        var facts = Facts(updated).Split('\n');
        CollectionAssert.AreEqual(Facts(before).Split('\n').Take(stay).ToArray(), facts.Where(f => !f.StartsWith("- New")).ToArray());
        Assert.AreEqual(60, facts.Length);
        StringAssert.Contains(updated, "4 facts left out: over the limit of 60");
    }

    [TestMethod]
    public void UpdateRequest_TheCardAsItIs_AndOnlyTheFactsOfTheNotesBelow()
    {
        var request = KnowledgeWritingRules.UpdateRequest("Sinclair QL", new[] { "Computers" }, 600, new KnowledgeCardUpdateDto
        {
            Since = Written, CurrentState = "The QL was a computer.", KeptFacts = "- It was launched in 1984 (#12).",
            FactsToReview = "- It had two microdrives (#14).", Timeline = "- 1984-01-12: launched (#12)"
        }, 1, new[] { "- It had one microdrive (#14)." }, "", "Spanish");

        StringAssert.Contains(request, "written on 2026-12-01");
        StringAssert.Contains(request, "[Facts that stay (don't write them again)]\n- It was launched in 1984 (#12).");
        StringAssert.Contains(request, "[Facts to review]\n- It had two microdrives (#14).");
        StringAssert.Contains(request, "Never the facts that stay");
        StringAssert.Contains(request, "- It had one microdrive (#14).");
        Assert.IsTrue(request.TrimEnd().EndsWith("Write it in Spanish."));

        var peopleOnly = KnowledgeWritingRules.UpdateRequest("Sinclair QL", null!, 600, new KnowledgeCardUpdateDto { Since = Written }, 0,
            new List<string>(), "It was my first computer.", "");
        StringAssert.Contains(peopleOnly, "Only what people wrote in it changed");
        StringAssert.Contains(peopleOnly, "It was my first computer.");
    }

    [TestMethod]
    public void ProposeArchive_AfterTwelveMonthsStill_TheLatestOfItsSourcesWritingAndKeep()
    {
        var now = new DateTime(2027, 12, 10);
        Assert.AreEqual(new DateTime(2026, 12, 1), KnowledgeUpdateRules.ProposeArchive(new DateTime(2025, 1, 1), new DateTime(2026, 12, 1), null, now));
        Assert.IsNull(KnowledgeUpdateRules.ProposeArchive(new DateTime(2027, 1, 1), new DateTime(2026, 12, 1), null, now), "a source changed");
        Assert.IsNull(KnowledgeUpdateRules.ProposeArchive(new DateTime(2025, 1, 1), new DateTime(2026, 12, 1), new DateTime(2027, 6, 1), now), "kept");
        Assert.IsNull(KnowledgeUpdateRules.ProposeArchive(null, null, null, now));
    }
}
