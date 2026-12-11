using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The section «Extract knowledge» of the two apps (KNote Atlas, stage 5, 5.2): the request it sends, what it checks before, «Review
/// sources…» (why each note, how many will be read, the choice) and the run it follows.
/// </summary>
[TestClass]
public class ExtractionSectionRulesTests
{
    private static ExtractionSourceDto Source(int number, bool included, EnumSelectionDecision decision = EnumSelectionDecision.In) => new()
    {
        NoteId = Guid.NewGuid(), NoteNumber = number, Concept = "Backups", Reason = EnumExtractionReason.Keywords, Keyword = "backup",
        IsDirect = true, Included = included, Decision = decision, SelectionReason = decision == EnumSelectionDecision.Out ? "In the trash folder" : null
    };

    [TestMethod]
    public void TheRequest_HasTheFields_TrimmedAndClamped_AndTheEstimate()
    {
        var concepts = new List<ExtractionConceptDto> { new() { Name = "Backups" } };
        var chosen = new List<Guid> { Guid.NewGuid() };
        var folder = Guid.NewGuid();

        var request = ExtractionSectionRules.Request("  How are the backups made? ", EnumExtractionFormat.Catalog, 10, folder,
            new DateTime(2026, 1, 1, 10, 30, 0), null, null, concepts, chosen);

        Assert.AreEqual(("How are the backups made?", EnumExtractionFormat.Catalog, ExtractionDocument.MinWords), (request.Request, request.Format, request.Words));
        Assert.AreEqual((folder, new DateTime(2026, 1, 1)), (request.SearchFolderId!.Value, request.From!.Value));
        Assert.IsNull(request.To);
        Assert.IsNull(request.FolderId, "«KNote Summary»");
        Assert.AreSame(concepts, request.Concepts);
        Assert.AreSame(chosen, request.SourceNoteIds);
    }

    [TestMethod]
    public void TheFields_NeedARequest_AndAPeriodThatDoesNotEndBeforeItStarts()
    {
        Assert.AreEqual("Write what you want to extract.", ExtractionSectionRules.Error(" ", null, null));
        Assert.AreEqual("The period ends before it starts.", ExtractionSectionRules.Error("Backups", new DateTime(2026, 2, 1), new DateTime(2026, 1, 1)));
        Assert.IsNull(ExtractionSectionRules.Error("Backups", new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)));
        Assert.IsNull(ExtractionSectionRules.Error("Backups", new DateTime(2026, 2, 1), null), "only from");
    }

    [TestMethod]
    public void TheReviewReason_SaysHowItWasFound_AndWhyItIsNotRead()
    {
        Assert.AreEqual("keywords «backup»", ExtractionSectionRules.ReviewReason(Source(1, true)));
        Assert.AreEqual("keywords «backup». Left out: In the trash folder", ExtractionSectionRules.ReviewReason(Source(2, false, EnumSelectionDecision.Out)));
        Assert.AreEqual($"keywords «backup». Left out by the limit of {ExtractionSourceRules.MaxSources}", ExtractionSectionRules.ReviewReason(Source(3, false)));
        var cited = new ExtractionSourceDto { Reason = EnumExtractionReason.Cited, FromNoteNumber = 12, Included = true };
        Assert.AreEqual("cited by KN#12", ExtractionSectionRules.ReviewReason(cited, "KN#"), "with the repository's mark");
    }

    [TestMethod]
    public void TheChoice_IsNullAsKNoteDecides_ElseTheNotesChecked_InTheirOrder()
    {
        var sources = new List<ExtractionSourceDto> { Source(1, true), Source(2, true), Source(3, false, EnumSelectionDecision.Out) };

        Assert.IsNull(ExtractionSectionRules.Chosen(sources, s => s.Included));
        CollectionAssert.AreEqual(new[] { sources[0].NoteId, sources[2].NoteId },
            ExtractionSectionRules.Chosen(sources, s => s != sources[1]));
        CollectionAssert.AreEqual(Array.Empty<Guid>(), ExtractionSectionRules.Chosen(sources, _ => false), "none: none read");
    }

    [TestMethod]
    public void TheCount_SaysHowManyWillBeRead_TheLimit_AndKNotesOwnNotes()
    {
        Assert.AreEqual("2 of 3 notes found will be read.", ExtractionSectionRules.ReviewCountText(2, 3, 0));
        Assert.AreEqual($"{ExtractionSourceRules.MaxSources} of 70 notes found will be read (at most {ExtractionSourceRules.MaxSources}: the first ones of the list); KNote's own notes found, never read: 1.",
            ExtractionSectionRules.ReviewCountText(65, 70, 1));
        Assert.AreEqual("Sources reviewed: 4 notes will be read, as you chose.", ExtractionSectionRules.ReviewedText(4));
    }

    [TestMethod]
    public void TheSectionFollows_TheExtractionGoingOn_OrElseTheLastOne()
    {
        var period = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.PeriodSummary, Phase = EnumDocumentProcessPhase.Reading };
        var finished = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Extraction, Phase = EnumDocumentProcessPhase.Completed };
        var running = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Extraction, Phase = EnumDocumentProcessPhase.Writing };

        Assert.AreSame(running, DocumentProcessRules.ForExtraction(new[] { period, finished, running }));
        Assert.AreSame(finished, DocumentProcessRules.ForExtraction(new[] { period, finished }));
        Assert.IsNull(DocumentProcessRules.ForExtraction(new[] { period }));
        Assert.IsNull(DocumentProcessRules.ForExtraction(null!));
        Assert.AreSame(period, DocumentProcessRules.ForPeriod(new[] { running, period }), "the period summary does not follow an extraction");
    }
}
