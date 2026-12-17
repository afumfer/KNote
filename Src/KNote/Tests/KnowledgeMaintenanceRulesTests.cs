using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The maintenance of the knowledge base without the AI (KNote Atlas, stage 5, K14, K16, K19): the order of the cards, why one is due (never
/// written, no source left, a source deleted or changed by its fingerprint, «People's notes» changed), the new notes of its subject, and the
/// line of a run.
/// </summary>
[TestClass]
public class KnowledgeMaintenanceRulesTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly DateTime Written = new(2026, 12, 1, 3, 0, 0);

    private static KnowledgeCardInfoDto Card(int number, DateTime? date = null, string people = "p", params Guid[] sources) => new()
    {
        NoteId = Guid.NewGuid(), NoteNumber = number, Name = $"Card {number}", State = KntConst.KnowledgeActive,
        Header = new KnowledgeCardHeaderDto
        {
            Date = date, PeopleNotesHash = people,
            Sources = sources.Select((s, i) => new ExtractionHeaderSourceDto { NoteId = s, NoteNumber = 10 + i, Hash = $"h{i}" }).ToList()
        }
    };

    [TestMethod]
    public void Ordered_NeverWrittenFirst_ThenTheOldest_NeverEditedByHandArchivedOrSkipped()
    {
        var old = Card(1, Written);
        var recent = Card(2, Written.AddDays(3));
        var never = Card(3);
        var edited = Card(4); edited.EditedByHand = true;
        var archived = Card(5); archived.State = KntConst.KnowledgeArchived;
        var skipped = Card(6);
        var noHeader = Card(7); noHeader.Header = null;

        var ordered = KnowledgeMaintenanceRules.Ordered(new[] { recent, edited, old, archived, never, skipped, noHeader }, new[] { skipped.NoteId });

        CollectionAssert.AreEqual(new[] { 3, 1, 2 }, ordered.Select(c => c.NoteNumber).ToList());

        var failed = KnowledgeMaintenanceRules.Ordered(new[] { recent, old, never }, last: new[] { never.NoteId, old.NoteId });
        CollectionAssert.AreEqual(new[] { 2, 3, 1 }, failed.Select(c => c.NoteNumber).ToList(), "the ones that failed before, after the others");
    }

    [TestMethod]
    public void Due_ByWhatChanged_TheFingerprintAndNotTheDate()
    {
        var card = Card(1, Written, "p", A, B);
        var both = new HashSet<Guid> { A, B };

        Assert.AreEqual(EnumKnowledgeDueReason.NotWritten, KnowledgeMaintenanceRules.Due(Card(2), both, null, null).Reason);
        Assert.AreEqual(EnumKnowledgeDueReason.None, KnowledgeMaintenanceRules.Due(card, both, new Dictionary<Guid, string> { [A] = "h0" }, "p").Reason,
            "saved again without changing anything: the same fingerprint");

        var changed = KnowledgeMaintenanceRules.Due(card, both, new Dictionary<Guid, string> { [B] = "other" }, "p");
        Assert.AreEqual(EnumKnowledgeDueReason.SourceChanged, changed.Reason);
        CollectionAssert.AreEqual(new[] { 11 }, changed.Notes);

        var deleted = KnowledgeMaintenanceRules.Due(card, new HashSet<Guid> { B }, null, "p");
        Assert.AreEqual(EnumKnowledgeDueReason.SourceDeleted, deleted.Reason);
        CollectionAssert.AreEqual(new[] { 10 }, deleted.Notes);

        Assert.AreEqual(EnumKnowledgeDueReason.Archived, KnowledgeMaintenanceRules.Due(card, new HashSet<Guid>(), null, "p").Reason, "no source left");
        Assert.AreEqual(EnumKnowledgeDueReason.PeopleNotesChanged, KnowledgeMaintenanceRules.Due(card, both, null, "q").Reason);
        Assert.AreEqual(EnumKnowledgeDueReason.None, KnowledgeMaintenanceRules.Due(Card(3, Written, null, A), both, null, "q").Reason,
            "a card of 5.3a, without the fingerprint of «People's notes»");
    }

    [TestMethod]
    public void Candidates_TheSourcesWithAChangeSinceItWasWritten()
    {
        var card = Card(1, Written, "p", A, B);

        var byHistory = KnowledgeMaintenanceRules.Candidates(card, new HashSet<Guid> { B }, new Dictionary<Guid, DateTime> { [A] = Written.AddDays(-1) });
        var byDate = KnowledgeMaintenanceRules.Candidates(card, new HashSet<Guid>(), new Dictionary<Guid, DateTime> { [A] = Written.AddMinutes(1) });

        CollectionAssert.AreEqual(new[] { B }, byHistory);
        CollectionAssert.AreEqual(new[] { A }, byDate, "a change without history (3a)");
    }

    [TestMethod]
    public void NewNotes_FoundByItsSearch_NotRead_NotNoise_AndChangedSinceItWasWritten()
    {
        var card = Card(1, Written, "p", A);
        var fresh = Guid.NewGuid();
        var noise = Guid.NewGuid();
        var old = Guid.NewGuid();
        var found = new[]
        {
            new ExtractionSourceDto { NoteId = A, NoteNumber = 10 },
            new ExtractionSourceDto { NoteId = fresh, NoteNumber = 20 },
            new ExtractionSourceDto { NoteId = noise, NoteNumber = 21, Decision = EnumSelectionDecision.Out },
            new ExtractionSourceDto { NoteId = old, NoteNumber = 22 }
        };

        var news = KnowledgeMaintenanceRules.NewNotes(card, found, new HashSet<Guid> { A, fresh, noise });

        CollectionAssert.AreEqual(new[] { 20 }, news);
    }

    [TestMethod]
    public void Outcome_TheLineOfARun()
    {
        Assert.AreEqual("2 cards written · 1 updated · 1 archived", KnowledgeMaintenanceRules.Outcome(2, 1, 1, 0));
        Assert.AreEqual("1 card updated · 1 failed", KnowledgeMaintenanceRules.Outcome(0, 1, 0, 1));
        Assert.AreEqual("1 card archived", KnowledgeMaintenanceRules.Outcome(0, 0, 1, 0));
        Assert.AreEqual("", KnowledgeMaintenanceRules.Outcome(0, 0, 0, 0));
    }
}
