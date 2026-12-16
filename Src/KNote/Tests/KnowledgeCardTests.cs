using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The text of a card of the knowledge base (KNote Atlas, stage 5, K4, K5, K7): a new card, a card written with its facts marked (a fact
/// without a note read left out), its contradictions marked, «Related», «People's notes» kept as it is, the header read again, a card
/// edited by hand, and what it doesn't understand not breaking it.
/// </summary>
[TestClass]
public class KnowledgeCardTests
{
    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();

    private static KnowledgeCardSaveDto Saved(string facts = "- Launched in 1984 #12\n- Its CPU was a 68008 #12 #13\n- Without a note\n- Cited wrong #99",
        string contradictions = "- #12 says 1984 and #13 says 1985 for its launch.") => new()
    {
        Request = new KnowledgeCardRequestDto { NoteId = Guid.NewGuid() },
        Model = "fake-llm",
        Language = "English",
        CurrentState = "The QL was a computer of Sinclair (#12), as #77 said.",
        Facts = facts,
        Timeline = "- 1984-01-12: launched #12",
        OpenQuestions = "None.",
        Contradictions = contradictions,
        Calls = 3,
        Prepared = new KnowledgeCardPreparedDto
        {
            Card = new KnowledgeCardInfoDto { Name = "Sinclair QL" },
            Sources = new ExtractionPreparedDto
            {
                Notes = new List<PeriodNoteDto>
                {
                    new() { NoteId = First, NoteNumber = 12, Topic = "QL launch", Text = "The QL was launched in 1984." },
                    new() { NoteId = Second, NoteNumber = 13, Topic = "QL hardware", Text = "A 68008." }
                }
            }
        }
    };

    private static string Build(KnowledgeCardSaveDto card, string? peopleNotes = null, IReadOnlyList<KnowledgeCard.Related>? related = null,
        KnowledgeCardHeaderDto? previous = null) =>
        KnowledgeCard.Build(card, new DateTime(2026, 12, 13), peopleNotes!, related ?? new List<KnowledgeCard.Related>(), new[] { "Computers" }, previous!);

    [TestMethod]
    public void New_NotWrittenYet_AsWritten_WithItsNotesToStartFrom()
    {
        var text = KnowledgeCard.New("  Sinclair\nQL ", new[] { First, First });

        var header = KnowledgeCard.ReadHeader(text);
        Assert.AreEqual("Sinclair QL", header.Name);
        CollectionAssert.AreEqual(new[] { First }, header.StartNoteIds);
        Assert.IsNull(header.Date, "not written");
        Assert.IsTrue(KnowledgeCard.IsAsWritten(text));
        Assert.IsTrue(KnowledgeCard.IsAsWritten(TextLineEndings.ToCrLf(text)), "the line ends don't count");
        StringAssert.Contains(text, $"{KnowledgeCard.CurrentStateHeading}\n\n{KnowledgeCard.NotWrittenYet}");
        StringAssert.Contains(text, KnowledgeCard.PeopleNotesHeading);
        Assert.AreEqual("", KnowledgeCard.PeopleNotesText(text), "only its help comment");
    }

    [TestMethod]
    public void Build_TheFactsWithTheMarksOfTheirNotes_TheOnesWithoutANoteReadLeftOut()
    {
        var text = Build(Saved());

        StringAssert.Contains(text, $"- Launched in 1984 (#12) <!-- knt-fact {First} -->");
        StringAssert.Contains(text, $"- Its CPU was a 68008 (#12, #13) <!-- knt-fact {First},{Second} -->");
        Assert.IsFalse(text.Contains("Without a note"));
        Assert.IsFalse(text.Contains("Cited wrong"));
        StringAssert.Contains(text, "2 facts left out: without a note read");
        CollectionAssert.AreEquivalent(new[] { First, Second }, KnowledgeCard.FactNotes(text));
        StringAssert.Contains(text, "as #⁠77 said", "a citation of a note not read without its link");
        StringAssert.Contains(text, "> Knowledge card of KNote Atlas: «Sinclair QL» · Computers");
        StringAssert.Contains(text, $"{KnowledgeCard.OpenQuestionsHeading}\n\n{KnowledgeCard.None}");
    }

    [TestMethod]
    public void Build_TheHeader_WhatWasRead_AndAsWritten()
    {
        var still = KnowledgeCard.ContradictionHash("- #12 says 1984 and #13 says 1985 for its launch.");
        var previous = new KnowledgeCardHeaderDto { Name = "Sinclair QL", StartNoteIds = { Second }, ReviewedContradictions = { "abc", still } };
        var text = Build(Saved(), previous: previous);

        var header = KnowledgeCard.ReadHeader(text);
        Assert.AreEqual(new DateTime(2026, 12, 13), header.Date);
        Assert.AreEqual("fake-llm", header.Model);
        CollectionAssert.AreEqual(new[] { First, Second }, header.Sources.Select(s => s.NoteId).ToList());
        CollectionAssert.AreEqual(new[] { Second }, header.StartNoteIds, "the notes to start from stay");
        CollectionAssert.AreEqual(new[] { still }, header.ReviewedContradictions, "the reviewed ones still in the card stay; the others go");
        Assert.IsTrue(KnowledgeCard.IsAsWritten(text));
    }

    [TestMethod]
    public void Build_PeopleNotes_KeptAsTheyAre()
    {
        var people = "## People's notes\n\nIts price was **£399**, I bought one.\n\n### More\n\n- A line\n";
        var text = Build(Saved(), people);

        StringAssert.EndsWith(text, people);
        Assert.AreEqual(people, KnowledgeCard.PeopleNotes(text));
        StringAssert.Contains(KnowledgeCard.PeopleNotesText(text), "Its price was **£399**, I bought one.");
        Assert.IsTrue(KnowledgeCard.IsAsWritten(text + "\nOne more line of a person."), "what people write doesn't count");
    }

    [TestMethod]
    public void Build_TheHeadingOfThePeopleNotesWrittenByTheAI_IsNotTheOneOfThePeople()
    {
        var card = Saved();
        card.CurrentState += "\n\n## People's notes\n\nThe AI says it was sold until 1986.";
        card.OpenQuestions = "- Who designed it?\n\n```\n## People's notes\n```";

        var text = Build(card, "## People's notes\n\nMine.\n");

        Assert.AreEqual("Mine.", KnowledgeCard.PeopleNotesText(text));
        Assert.IsTrue(KnowledgeCard.IsAsWritten(text), "not a card edited by hand");
    }

    [TestMethod]
    public void EditedByHand_WhenThePartOfKNoteChanges_OrTheHeaderIsMissing()
    {
        var text = Build(Saved());

        Assert.IsFalse(KnowledgeCard.IsAsWritten(text.Replace("The QL was a computer", "The QL was a great computer")));
        Assert.IsFalse(KnowledgeCard.IsAsWritten(KnowledgeCard.WithoutHeader(text)));
        Assert.IsFalse(KnowledgeCard.IsAsWritten(text.Replace("knt-knowledge {", "knt-knowledge {broken")));
        Assert.IsNull(KnowledgeCard.ReadHeader("<!-- knt-knowledge {not json} -->\nText"));
        Assert.IsNull(KnowledgeCard.ReadHeader(null!));
    }

    [TestMethod]
    public void Contradictions_EachOneWithTheMarkOfItsFingerprint_NoneIfNothing()
    {
        var text = Build(Saved());
        var marks = KnowledgeCard.ContradictionMarks(text);

        Assert.HasCount(1, marks);
        Assert.AreEqual(KnowledgeCard.ContradictionHash("*  #12 SAYS 1984 and #13 says 1985 for its launch. "), marks[0], "without list mark, spaces or case");
        Assert.IsEmpty(KnowledgeCard.ContradictionMarks(Build(Saved(contradictions: "None."))));
        StringAssert.Contains(Build(Saved(contradictions: "No contradictions found.")), $"{KnowledgeCard.ContradictionsHeading}\n\n{KnowledgeCard.None}");
    }

    [TestMethod]
    public void Build_AReviewedContradiction_MarkedReviewed_WithTheSameFingerprint_AndNotReadByTheAI()
    {
        var still = KnowledgeCard.ContradictionHash("- #12 says 1984 and #13 says 1985 for its launch.");
        var text = Build(Saved(), previous: new KnowledgeCardHeaderDto { Name = "Sinclair QL", ReviewedContradictions = { still } });

        var line = text.Split('\n').Single(l => l.Contains("knt-contradiction"));
        StringAssert.Contains(line, $"for its launch. {KnowledgeCard.ReviewedText} <!-- knt-contradiction {still} -->");
        Assert.AreEqual(still, KnowledgeCard.ContradictionHash(line), "the mark doesn't change its fingerprint");
        Assert.IsFalse(KnowledgeCard.WithoutMarks(line).Contains("reviewed"), "the AI doesn't read it");
        Assert.IsFalse(KnowledgeCard.ContradictionLines(text).Single().Text.Contains("reviewed"));
        Assert.IsFalse(Build(Saved()).Contains(KnowledgeCard.ReviewedText), "not reviewed, not marked");
        Assert.IsTrue(KnowledgeCard.IsAsWritten(text));
    }

    [TestMethod]
    public void MarkReviewed_TheMarkAndTheHeader_TheCardAsWritten_AndOnlyOnce()
    {
        var text = Build(Saved(), "## People's notes\n\n- A line\n");
        var hash = KnowledgeCard.ContradictionMarks(text).Single();

        var marked = KnowledgeCard.MarkReviewed(text, hash, "  ", "Ana", new DateTime(2026, 12, 14));

        StringAssert.Contains(marked, $"{KnowledgeCard.ReviewedText} <!-- knt-contradiction {hash} -->");
        CollectionAssert.AreEqual(new[] { hash }, KnowledgeCard.ReadHeader(marked).ReviewedContradictions);
        Assert.IsTrue(KnowledgeCard.IsAsWritten(marked), "KNote wrote the mark: not edited by hand");
        Assert.AreEqual(KnowledgeCard.PeopleNotes(text), KnowledgeCard.PeopleNotes(marked), "without a comment, «People's notes» as it was");
        var again = KnowledgeCard.MarkReviewed(marked, hash, null!, "Ana", new DateTime(2026, 12, 14));
        Assert.AreEqual(1, again.Split(KnowledgeCard.ReviewedText).Length - 1, "marked once");
        Assert.IsNull(KnowledgeCard.MarkReviewed(text, "nosuch", null!, "Ana", DateTime.Now));
        Assert.IsNull(KnowledgeCard.MarkReviewed(KnowledgeCard.WithoutHeader(text), hash, null!, "Ana", DateTime.Now));
    }

    [TestMethod]
    public void MarkReviewed_WithAComment_ALineInPeopleNotes_NotAChangeOfThem()
    {
        var text = Build(Saved(), "## People's notes\n\n- A line\n");
        var hash = KnowledgeCard.ContradictionMarks(text).Single();

        var marked = KnowledgeCard.MarkReviewed(text, hash, "Two dates:\n announced  and delivered.", "Ana", new DateTime(2026, 12, 14));

        var people = KnowledgeCard.PeopleNotes(marked);
        StringAssert.Contains(people, "- A line\n- Reviewed contradiction «");
        StringAssert.Contains(people, "for its launch.» (Ana, 2026-12-14): Two dates: announced and delivered.\n");
        Assert.AreEqual(KnowledgeCard.ReadHeader(marked).PeopleNotesHash, KnowledgeCard.PeopleNotesHash(marked), "it doesn't bring the card up to date");
        Assert.IsTrue(KnowledgeCard.IsAsWritten(marked));
    }

    [TestMethod]
    public void MarkReviewed_ACardEditedByHand_StaysEdited_AKeptEditionStaysKept()
    {
        var edited = Build(Saved()).Replace("The QL was a computer", "The QL was a great computer");
        var hash = KnowledgeCard.ContradictionMarks(edited).Single();
        Assert.IsFalse(KnowledgeCard.IsAsWritten(KnowledgeCard.MarkReviewed(edited, hash, null!, "Ana", DateTime.Now)));

        var header = KnowledgeCard.ReadHeader(edited);
        header.KeptEditHash = KnowledgeCard.EditHash(edited);
        var kept = KnowledgeCard.WithHeader(edited, header);
        Assert.IsTrue(KnowledgeCard.IsEditKept(kept));
        var marked = KnowledgeCard.MarkReviewed(kept, hash, null!, "Ana", DateTime.Now);
        Assert.IsTrue(KnowledgeCard.IsEditKept(marked), "still kept as edited");
        Assert.IsFalse(KnowledgeCard.IsAsWritten(marked));
    }

    [TestMethod]
    public void Related_TheCardsWithThreeSourcesOrMoreInCommon_TheMostFirst()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();
        KnowledgeCardInfoDto Card(int number, string name, params Guid[] sources) => new()
        {
            NoteId = Guid.NewGuid(), NoteNumber = number, Name = name,
            Header = new KnowledgeCardHeaderDto { Sources = sources.Select(s => new ExtractionHeaderSourceDto { NoteId = s }).ToList() }
        };
        var me = Card(1, "Sinclair QL", a, b, c, d);
        var cards = new[] { me, Card(2, "Psion", a, b), Card(3, "Sinclair Research", a, b, c), Card(4, "QDOS", a, b, c, d), Card(5, "Nothing") };

        var related = KnowledgeCard.RelatedOf(me.NoteId, new[] { a, b, c, d }, cards);

        CollectionAssert.AreEqual(new[] { "QDOS", "Sinclair Research" }, related.Select(r => r.Name).ToList());
        Assert.AreEqual(4, related[0].Common);
        StringAssert.Contains(Build(Saved(), related: related), "- #4 QDOS (4 notes in common)");
    }

    [TestMethod]
    public void FactsWithMarks_HeadingsAndNothingAreNotFacts_OldMarksReplaced()
    {
        var read = new Dictionary<int, Guid> { [12] = First };
        var facts = KnowledgeCard.FactsWithMarks($"### Hardware\n\n* None.\n1. A fact #12 <!-- knt-fact {Second} -->\n", read);

        Assert.AreEqual($"- A fact (#12) <!-- knt-fact {First} -->", facts.Text);
        Assert.AreEqual((1, 0), (facts.Kept, facts.LeftOut));
    }

    [TestMethod]
    public void FactsWithMarks_OverTheLimit_AreLeftOutAndCounted()
    {
        var read = new Dictionary<int, Guid> { [12] = First };
        var many = string.Join("\n", Enumerable.Range(1, KnowledgeWritingRules.MaxFacts + 3).Select(i => $"- Fact {i} (#12)."));

        var facts = KnowledgeCard.FactsWithMarks(many, read);

        Assert.AreEqual((KnowledgeWritingRules.MaxFacts, 0, 3), (facts.Kept, facts.LeftOut, facts.OverTheLimit));
        StringAssert.Contains(facts.Text, $"- Fact {KnowledgeWritingRules.MaxFacts} (#12).");
        Assert.IsFalse(facts.Text.Contains($"Fact {KnowledgeWritingRules.MaxFacts + 1} "), "the first ones are kept");
    }

    [TestMethod]
    [DataRow(false, 11, 29)]
    [DataRow(true, 29, 11)]
    public void FactsWithMarks_OverTheLimit_TheNewOnesTakeTheirPlace_OrWithNotesAddedTheOnesThatStayAreKept(bool keepAll, int stay, int news)
    {
        var read = new Dictionary<int, Guid> { [13] = Second };
        var kept = Enumerable.Range(1, 29).Select(i => $"- Old {i} (#12). <!-- knt-fact {First} -->").ToList();
        var answer = string.Join("\n", Enumerable.Range(1, 29).Select(i => $"- New {i} (#13)."));

        var facts = KnowledgeCard.FactsWithMarks(answer, read, kept: kept, keepAll: keepAll);

        var lines = facts.Text.Split('\n');
        CollectionAssert.AreEqual(kept.Take(stay).ToList(), lines.Where(l => l.StartsWith("- Old")).ToList());
        Assert.AreEqual((news, 40, 18), (lines.Count(l => l.StartsWith("- New")), facts.Kept, facts.OverTheLimit));
    }

    [TestMethod]
    [DataRow(60, 0)]
    [DataRow(65, 5)]
    public void Build_WithNotesAdded_UpToSixtyFacts_AndItsDataSaysTheLimit(int written, int leftOut)
    {
        var many = string.Join("\n", Enumerable.Range(1, written).Select(i => $"- Fact {i} #12"));

        var text = Build(Saved(many), previous: new KnowledgeCardHeaderDto { AddedNoteIds = { Second } });

        Assert.AreEqual(60, KnowledgeUpdateRules.Part(text, KnowledgeCard.FactsHeading).Split('\n').Length);
        Assert.AreEqual(leftOut > 0, text.Contains($"{leftOut} facts left out: over the limit of 60"));
        StringAssert.Contains(Build(Saved(many)), $"{written - 40} facts left out: over the limit of 40");
    }

    [TestMethod]
    [DataRow("It was launched. #12", "It was launched (#12).")]
    [DataRow("It was launched. #12, #13", "It was launched (#12, #13).")]
    [DataRow("It was launched #12,#13", "It was launched (#12, #13)")]
    [DataRow("It was launched (#12, #13).", "It was launched (#12, #13).")]
    [DataRow("It was launched in 1984, according to #12", "It was launched in 1984, according to #12")]
    [DataRow("Salió en 1984, según #12", "Salió en 1984, según #12")]
    [DataRow("64 according to #12 and #13. #12, #13", "64 according to #12 and #13 (#12, #13).")]
    [DataRow("No citation here.", "No citation here.")]
    public void CitationsInBrackets_TheSameInEveryCard(string line, string expected) =>
        Assert.AreEqual(expected, KnowledgeCard.CitationsInBrackets(line));

    [TestMethod]
    public void TimelineLines_OnlyDatedEvents_WithTheirCitationsInBrackets()
    {
        var timeline = "- 1984-01-12: Launched in London #12, #13\n" +
                       "- **1986-04**: Bought by Amstrad. #14\n" +
                       "- 1996-late: The Aurora card appears #15\n" +
                       "- 1990-13-40: A date the AI got wrong #16\n" +
                       "- It allows a proper error handling #17\n" +
                       "None.";

        Assert.AreEqual("- 1984-01-12: Launched in London (#12, #13)\n" +
                        "- 1986-04: Bought by Amstrad (#14).\n" +
                        "- 1996: The Aurora card appears (#15)\n" +
                        "- 1990: A date the AI got wrong (#16)", KnowledgeCard.TimelineLines(timeline));
    }
}
