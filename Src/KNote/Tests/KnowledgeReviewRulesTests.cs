using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// «To review» of the section «Knowledge base» (KnowledgeReviewRules, 5.4b) and «Keep as edited» of a card (KnowledgeCard.IsEditKept, K7).
/// </summary>
[TestClass]
public class KnowledgeReviewRulesTests
{
    private static KnowledgeReviewItemDto Item(EnumKnowledgeReviewKind kind, string text = null, params int[] notes) => new()
    {
        NoteId = Guid.NewGuid(), NoteNumber = 874, Name = "Minerva", Kind = kind, Text = text, Hash = text == null ? null : "h",
        Notes = notes.ToList(), Since = kind == EnumKnowledgeReviewKind.ArchiveProposal ? new DateTime(2025, 11, 2) : null
    };

    [TestMethod]
    public void Summary_HowManyOfEachKind()
    {
        Assert.AreEqual(KnowledgeReviewRules.NothingToReview, KnowledgeReviewRules.Summary([]));
        Assert.AreEqual("2 contradictions · 1 card edited by hand · 1 proposal to archive", KnowledgeReviewRules.Summary(
        [
            Item(EnumKnowledgeReviewKind.ArchiveProposal), Item(EnumKnowledgeReviewKind.Contradiction, "a"),
            Item(EnumKnowledgeReviewKind.EditedByHand), Item(EnumKnowledgeReviewKind.Contradiction, "b")
        ]));
    }

    [TestMethod]
    public void EachKind_ItsDetail_ItsNotes_AndItsActions()
    {
        var contradiction = Item(EnumKnowledgeReviewKind.Contradiction, "25 £ (#590) or 40 £ (#612).", 590, 612, 590);
        var edited = Item(EnumKnowledgeReviewKind.EditedByHand);
        var proposal = Item(EnumKnowledgeReviewKind.ArchiveProposal);

        Assert.AreEqual("#874 Minerva", KnowledgeReviewRules.Card(contradiction));
        Assert.AreEqual("25 £ (#590) or 40 £ (#612).", KnowledgeReviewRules.Detail(contradiction));
        CollectionAssert.AreEqual(new[] { 590, 612 }, KnowledgeReviewRules.Notes(contradiction));
        StringAssert.Contains(KnowledgeReviewRules.Detail(proposal), "since 2025-11-02");
        StringAssert.Contains(KnowledgeReviewRules.Detail(edited), KnowledgeReviewRules.KeepEdited);
        Assert.AreEqual(0, KnowledgeReviewRules.Notes(edited).Count);

        Assert.IsTrue(KnowledgeReviewRules.CanMarkReviewed(contradiction));
        Assert.IsFalse(KnowledgeReviewRules.CanMarkReviewed(edited));
        Assert.IsTrue(KnowledgeReviewRules.CanRewriteOrKeepEdited(edited));
        Assert.IsFalse(KnowledgeReviewRules.CanRewriteOrKeepEdited(proposal));
        Assert.IsTrue(KnowledgeReviewRules.CanArchiveOrKeep(proposal));
        Assert.IsFalse(KnowledgeReviewRules.CanArchiveOrKeep(null));
    }

    [TestMethod]
    public void Same_TheItemInTheListReadAgain()
    {
        var item = Item(EnumKnowledgeReviewKind.Contradiction, "a");
        var copy = new KnowledgeReviewItemDto { NoteId = item.NoteId, Kind = item.Kind, Hash = item.Hash };

        Assert.AreSame(copy, KnowledgeReviewRules.Same([Item(EnumKnowledgeReviewKind.EditedByHand), copy], item));
        Assert.IsNull(KnowledgeReviewRules.Same([Item(EnumKnowledgeReviewKind.EditedByHand)], item));
    }

    [TestMethod]
    public void KeepAsEdited_HoldsWhileTheTextIsTheSame()
    {
        var card = KnowledgeCard.WithHeader("## Current state\n\nWritten by KNote.\n", new KnowledgeCardHeaderDto { Name = "Minerva", SystemHash = "x" });
        Assert.IsFalse(KnowledgeCard.IsEditKept(card), "nothing kept yet");

        var kept = KnowledgeCard.WithHeader(card, new KnowledgeCardHeaderDto { Name = "Minerva", SystemHash = "x", KeptEditHash = KnowledgeCard.EditHash(card) });

        Assert.IsTrue(KnowledgeCard.IsEditKept(kept));
        Assert.IsTrue(KnowledgeCard.IsEditKept(kept.Replace("\n", "\r\n")), "line ends don't count");
        Assert.IsFalse(KnowledgeCard.IsEditKept(kept.Replace("Written by KNote.", "Edited again.")));
    }

    [TestMethod]
    public void TheMark_OfACardKeptAsEdited()
    {
        var card = new KnowledgeCardInfoDto { Name = "Minerva", Header = new KnowledgeCardHeaderDto { Date = DateTime.Now }, EditedByHand = true };
        Assert.AreEqual("Edited by hand", KnowledgeSectionRules.Mark(card));

        card.EditKept = true;

        Assert.AreEqual("Edited by hand (kept)", KnowledgeSectionRules.Mark(card));
    }
}
