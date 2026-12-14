using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;

namespace KNote.Tests;

/// <summary>
/// The section «Knowledge base» of KNote Atlas (5.4a), the same in both apps: the cards grouped as the catalog, their texts, «Write now»
/// and «Update now», when a card can't be written, the line of the job, the notes to start from and the request of the queue.
/// </summary>
[TestClass]
public class KnowledgeSectionRulesTests
{
    private static KnowledgeCardInfoDto Card(string name, int number, string[]? classes = null, bool written = false, bool edited = false,
        bool archived = false) => new()
    {
        NoteId = Guid.NewGuid(),
        NoteNumber = number,
        Name = name,
        Classes = (classes ?? Array.Empty<string>()).ToList(),
        State = archived ? KntConst.KnowledgeArchived : KntConst.KnowledgeActive,
        EditedByHand = edited,
        Header = new KnowledgeCardHeaderDto
        {
            Name = name,
            Date = written ? new DateTime(2026, 12, 14, 16, 45, 0) : null,
            Model = written ? "claude-haiku-5-5" : null,
            Sources = written ? new List<ExtractionHeaderSourceDto> { new() { NoteNumber = 12 } } : new()
        }
    };

    [TestMethod]
    public void Rows_AsTheCatalog_TheProfileFirst_ACardInEachOfItsClasses_ArchivedLast()
    {
        var psion = Card("Psion", 3, new[] { "software houses", "Manufacturers" }, written: true);
        var ql = Card("Sinclair QL", 1, new[] { "Computers" }, written: true);
        var minerva = Card("Minerva", 2, new[] { "Operating systems" });
        var microdrives = Card("Microdrives", 4);
        var old = Card("QL World", 5, new[] { "Magazines" }, archived: true);

        var rows = KnowledgeSectionRules.Rows(new[] { psion, ql, minerva, microdrives, old },
            new[] { "Computers", "Manufacturers", "Software houses" });

        CollectionAssert.AreEqual(
            new[] { "Computers:Sinclair QL", "Manufacturers:Psion", "Software houses:Psion", "Operating systems:Minerva",
                "Without class:Microdrives", "Archived:QL World" },
            rows.Select(r => $"{r.Group}:{r.Card.Name}").ToArray());
    }

    [TestMethod]
    public void Summary_TheCards_AndTheOnesToLookAt()
    {
        Assert.AreEqual(KnowledgeSectionRules.NoCards, KnowledgeSectionRules.Summary(null!));
        var summary = KnowledgeSectionRules.Summary(new[]
        {
            Card("A", 1, written: true), Card("B", 2), Card("C", 3, written: true, edited: true), Card("D", 4, archived: true)
        });

        Assert.AreEqual("4 cards · 1 archived · 1 not written yet · 1 edited by hand", summary);
    }

    [TestMethod]
    public void TheTexts_OfACard_WrittenOrNot()
    {
        var written = Card("Sinclair QL", 1, new[] { "Computers", "Platforms" }, written: true, edited: true);
        var empty = Card("Minerva", 2);

        Assert.AreEqual("Computers, Platforms", KnowledgeSectionRules.Classes(written));
        Assert.AreEqual("2026-12-14 16:45", KnowledgeSectionRules.Written(written));
        Assert.AreEqual("Not yet", KnowledgeSectionRules.Written(empty));
        Assert.AreEqual("claude-haiku-5-5", KnowledgeSectionRules.Model(written));
        Assert.AreEqual("", KnowledgeSectionRules.Model(empty));
        Assert.AreEqual("Edited by hand", KnowledgeSectionRules.Mark(written));
        Assert.AreEqual("Not written yet", KnowledgeSectionRules.Mark(empty));
        Assert.AreEqual("Archived", KnowledgeSectionRules.Mark(Card("Old", 3, written: true, archived: true)));
        Assert.AreEqual(KnowledgeSectionRules.UpdateNow, KnowledgeSectionRules.WriteLabel(written));
        Assert.AreEqual(KnowledgeSectionRules.WriteNow, KnowledgeSectionRules.WriteLabel(empty));
    }

    [TestMethod]
    public void WriteError_Archived_OrEditedByHandWithoutRewrite()
    {
        var edited = Card("Sinclair QL", 1, written: true, edited: true);
        var archived = Card("QL World", 2, written: true, archived: true);

        Assert.AreEqual(KnowledgeSectionRules.ChooseACard, KnowledgeSectionRules.WriteError(null!, false));
        StringAssert.Contains(KnowledgeSectionRules.WriteError(archived, true), "is archived");
        StringAssert.Contains(KnowledgeSectionRules.WriteError(edited, false), "edited by hand");
        Assert.IsNull(KnowledgeSectionRules.WriteError(edited, true));
        Assert.IsNull(KnowledgeSectionRules.WriteError(Card("Minerva", 3), false));
        StringAssert.Contains(KnowledgeSectionRules.RewriteQuestion(edited), "The changes made by hand");
        Assert.IsFalse(KnowledgeSectionRules.RewriteQuestion(Card("Minerva", 3, written: true)).Contains("by hand"));
    }

    [TestMethod]
    public void JobLine_OffWithWhoTurnsItOn_OnWithItsLastRun()
    {
        var off = KnowledgeSectionRules.JobLine(null!);
        var on = KnowledgeSectionRules.JobLine(new JobScheduledDto
        {
            Kind = JobKinds.KnowledgeMaintenance, RunsHere = true, Settings = new JobSettingsDto { Kind = JobKinds.KnowledgeMaintenance, Enabled = true },
            LastRun = new JobRunDto { Started = new DateTime(2026, 12, 14, 2, 0, 0, DateTimeKind.Utc), Result = EnumJobRunResult.Done, Message = "1 card updated" }
        });

        StringAssert.Contains(off, "is off");
        StringAssert.Contains(off, "An Admin turns it on in Background jobs");
        StringAssert.Contains(on, "is on · last run: ");
        StringAssert.Contains(on, "Done: 1 card updated");
        Assert.IsNotNull(KnowledgeSectionRules.JobRow(new[] { new JobScheduledDto { Kind = JobKinds.HistoryPurge }, new JobScheduledDto { Kind = JobKinds.KnowledgeMaintenance } }));
    }

    [TestMethod]
    public void StartNotes_ByTheirNumbers_OrWhyNot()
    {
        CollectionAssert.AreEqual(new[] { 12, 34, 56 }, KnowledgeSectionRules.StartNotes(" #12, #34 56;#12 ").Numbers);
        Assert.AreEqual(0, KnowledgeSectionRules.StartNotes("  ").Numbers.Count);
        Assert.IsNull(KnowledgeSectionRules.StartNotes("").Error);
        var wrong = KnowledgeSectionRules.StartNotes("#12, QL");
        Assert.AreEqual(0, wrong.Numbers.Count);
        StringAssert.Contains(wrong.Error, "«QL»");
    }

    [TestMethod]
    public void WriteRequest_AKnowledgeCardOfTheQueue_AndTheRunFollowed()
    {
        var card = Card("Sinclair QL", 1, written: true);

        var request = KnowledgeSectionRules.WriteRequest(card, rewrite: true, providerAlias: " ");
        var older = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.KnowledgeCard, Phase = EnumDocumentProcessPhase.Completed };
        var running = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.KnowledgeCard, Phase = EnumDocumentProcessPhase.Reading };
        var extraction = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Extraction, Phase = EnumDocumentProcessPhase.Reading };

        Assert.AreEqual(EnumDocumentProcessKind.KnowledgeCard, request.Kind);
        Assert.AreEqual(card.NoteId, request.KnowledgeCard.NoteId);
        Assert.IsTrue(request.KnowledgeCard.Rewrite);
        Assert.IsNull(request.ProviderAlias, "the recommended model");
        Assert.IsNull(DocumentProcessRules.KnowledgeCardError(request));
        Assert.AreSame(running, KnowledgeSectionRules.ForCards(new[] { extraction, older, running }));
    }

    [TestMethod]
    public void WriteQuestion_TheActionAndWhatItTakes()
    {
        var card = Card("Sinclair QL", 1, written: true);
        var estimate = new DocumentProcessEstimateDto
        {
            Kind = EnumDocumentProcessKind.KnowledgeCard, Notes = 2, Characters = 900, Calls = 2, Model = "claude-haiku-5-5", Seconds = 58, IsPaid = true
        };

        var update = KnowledgeSectionRules.WriteQuestion(card, false, estimate, "Anthropic");
        var rewrite = KnowledgeSectionRules.WriteQuestion(card, true, estimate, "Anthropic");
        var onlyTheCard = KnowledgeSectionRules.WriteQuestion(card, false, new DocumentProcessEstimateDto { Kind = EnumDocumentProcessKind.KnowledgeCard, Calls = 1, Model = "m" }, null);

        StringAssert.StartsWith(update, "Update now: «Sinclair QL»?");
        StringAssert.Contains(update, "2 notes to read, 900 characters: 2 calls to the model.");
        StringAssert.Contains(update, "with claude-haiku-5-5");
        StringAssert.Contains(update, "sent to Anthropic");
        StringAssert.StartsWith(rewrite, "Rewrite «Sinclair QL» from all its notes?");
        StringAssert.Contains(onlyTheCard, "No note to read: 1 call to the model.");
        Assert.AreEqual(KnowledgeSectionRules.Rewrite, KnowledgeSectionRules.WriteTitle(card, true));
        Assert.AreEqual(KnowledgeSectionRules.UpdateNow, KnowledgeSectionRules.WriteTitle(card, false));
    }
}
