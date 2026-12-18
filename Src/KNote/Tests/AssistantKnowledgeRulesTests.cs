using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The knowledge base in the assistant (KNote Atlas, stage 6, L1-L5) without a repository: which cards come before the notes, the text the
/// assistant reads of a card and of an extraction, the line before a card and what it can't replace.
/// </summary>
[TestClass]
public class AssistantKnowledgeRulesTests
{
    private static KnowledgeCardInfoDto Card(bool written = true, string state = "Active", int sources = 3) => new()
    {
        NoteNumber = 871, Name = "Sinclair QL", State = state,
        Header = new KnowledgeCardHeaderDto
        {
            Date = written ? new DateTime(2026, 12, 13) : null,
            Sources = Enumerable.Range(1, sources).Select(n => new ExtractionHeaderSourceDto { NoteId = Guid.NewGuid(), NoteNumber = n }).ToList()
        }
    };

    [TestMethod]
    public void OnlyTheCardsWrittenAndNotArchivedComeFirst()
    {
        Assert.IsTrue(AssistantKnowledgeRules.ComesFirst(Card()));
        Assert.IsFalse(AssistantKnowledgeRules.ComesFirst(Card(written: false)));
        Assert.IsFalse(AssistantKnowledgeRules.ComesFirst(Card(state: KntConst.KnowledgeArchived)));
        Assert.IsFalse(AssistantKnowledgeRules.ComesFirst(null));
    }

    [TestMethod]
    [DataRow("sinclair", "Sinclair QL", true)]
    [DataRow("\"historia del QL\"", "Sinclair QL", true)]
    [DataRow("informatica", "Informática", true)]
    [DataRow("spectrum !sinclair", "Sinclair QL", false)]
    [DataRow("#871", "Sinclair QL", false)]
    [DataRow("a", "Sinclair", false)]
    [DataRow(null, "Sinclair", false)]
    public void ASearchByWordsNamesACard_IfOneOfItsWordsIsInTheName(string text, string name, bool expected) =>
        Assert.AreEqual(expected, AssistantKnowledgeRules.Names(text, name));

    [TestMethod]
    public void TheTextOfACard_WithoutItsHeaderNorItsMarks_WhatIsReadStays()
    {
        var text = KnowledgeCard.WithHeader(
            $"{KnowledgeCard.HelpComment}\n\n## Current state\n\nA computer of 1984 (#12).\n\n## Facts\n\n- It had a 68008 (#12). <!-- knt-fact {Guid.NewGuid()} -->\n\n" +
            $"## Contradictions\n\n- 1984 (#12) or 1985 (#13). {KnowledgeCard.ReviewedText} <!-- knt-contradiction ab12 -->\n\n{KnowledgeCard.PeopleNotesHeading}\n\n{KnowledgeCard.PeopleNotesHelp}\n\nMine.\n",
            Card().Header);

        var read = AssistantKnowledgeRules.TextToRead(KntConst.KnowledgeCardTag, text);

        Assert.IsFalse(read.Contains("<!--") || read.Contains("knt-"), read);
        StringAssert.Contains(read, "- It had a 68008 (#12).");
        StringAssert.Contains(read, KnowledgeCard.ReviewedText, "what was reviewed is worth knowing");
        StringAssert.EndsWith(read, "Mine.");
        Assert.AreEqual(text, AssistantKnowledgeRules.TextToRead("Info", text), "any other note, as it is");
        Assert.IsNull(AssistantKnowledgeRules.TextToRead(null, null));
    }

    [TestMethod]
    public void TheLineOfACard_SaysWhatChangedAndHowToCiteIt()
    {
        var upToDate = AssistantKnowledgeRules.CardNotice(Card(), new KnowledgeCardSourcesDto());
        Assert.AreEqual("[Knowledge card written on 2026-12-13 from 3 notes.]", upToDate);

        var card = Card(state: KntConst.KnowledgeArchived, sources: 20);
        card.EditedByHand = true;
        var changed = AssistantKnowledgeRules.CardNotice(card,
            new KnowledgeCardSourcesDto { Changed = Enumerable.Range(1, 12).ToList(), Deleted = { 13 } }, "KN#");
        StringAssert.Contains(changed, "from 20 notes · 12 of them changed since: KN#1, KN#2, KN#3, KN#4, KN#5, KN#6, KN#7, KN#8, KN#9, KN#10 and 2 more · " +
            "1 of them deleted since: KN#13 · edited by hand · archived");

        StringAssert.Contains(AssistantKnowledgeRules.CardNotice(Card(written: false), null), "not written yet");
        Assert.IsNull(AssistantKnowledgeRules.CardNotice(new KnowledgeCardInfoDto(), null), "without its header it is read as any note");

    }

    [TestMethod]
    public void WhatGoesAfterACard_SaysWhichNotesToRead_AndHowToCite()
    {
        var upToDate = AssistantKnowledgeRules.CardGuidance(Card(), new KnowledgeCardSourcesDto { Deleted = { 2 } }, "KN#");
        StringAssert.Contains(upToDate, "This card is enough to answer");
        StringAssert.Contains(upToDate, "(KN#871)");
        StringAssert.Contains(upToDate, "for example (KN#1).");

        var changed = AssistantKnowledgeRules.CardGuidance(Card(), new KnowledgeCardSourcesDto { Changed = { 2, 3 } });
        StringAssert.Contains(changed, "#2, #3 changed after the card was written");
        Assert.IsFalse(changed.Contains("enough"), changed);

        Assert.IsNull(AssistantKnowledgeRules.CardGuidance(Card(written: false), null));
        Assert.IsNull(AssistantKnowledgeRules.CardGuidance(new KnowledgeCardInfoDto(), null));
        StringAssert.Contains(AssistantKnowledgeRules.CardGuidance(Card(), null), "This card is enough", "its notes could not be looked at");
    }

    [TestMethod]
    public void OnlyTheTextOfCardsAndExtractionsCantBeReplaced()
    {
        StringAssert.Contains(AssistantKnowledgeRules.ReplaceError(KntConst.KnowledgeCardTag), "append_to_note");
        Assert.IsNotNull(AssistantKnowledgeRules.ReplaceError(KntConst.ExtractionTag));
        Assert.IsNull(AssistantKnowledgeRules.ReplaceError(KntConst.SummaryTag));
        Assert.IsNull(AssistantKnowledgeRules.ReplaceError(null));
    }
}
