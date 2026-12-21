using KNote.Model;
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

    private static SavedExtractionDto Saved(bool asWritten = true, bool withHeader = true) => new()
    {
        NoteId = Guid.NewGuid(), NoteNumber = 864, Topic = "Sinclair QL", IsAsWritten = asWritten,
        Header = !withHeader ? null : new ExtractionHeaderDto
        {
            Request = " The history of the Sinclair QL ", ExtractionFormat = EnumExtractionFormat.Timeline, Words = 99_999,
            SearchFolderId = Guid.NewGuid(), From = new DateTime(2020, 1, 1, 10, 0, 0), FolderId = Guid.NewGuid(), Language = "Spanish ",
            Model = "qwen", Date = new DateTime(2026, 12, 12), Concepts = new() { new() { Name = "Sinclair QL", Keywords = { "QDOS" } } },
            Sources = { new() { NoteId = Guid.NewGuid(), NoteNumber = 196 }, new() { NoteId = Guid.NewGuid(), NoteNumber = 197 } }
        }
    };

    [TestMethod]
    public void TheUpdate_IsTheExtractionsOwnRequest_WithTheModelOfTheSection()
    {
        var saved = Saved();

        var request = ExtractionSectionRules.UpdateRequest(saved, "Paid")!;

        Assert.AreEqual(EnumDocumentProcessKind.Extraction, request.Kind);
        Assert.AreEqual("Paid", request.ProviderAlias);
        Assert.AreEqual("Spanish", request.Language);
        var extraction = request.Extraction;
        Assert.AreEqual(saved.NoteId, extraction.UpdateNoteId);
        Assert.AreEqual("The history of the Sinclair QL", extraction.Request);
        Assert.AreEqual(EnumExtractionFormat.Timeline, extraction.Format);
        Assert.AreEqual(ExtractionDocument.MaxWords, extraction.Words);
        Assert.AreEqual((saved.Header!.SearchFolderId, saved.Header.FolderId), (extraction.SearchFolderId, extraction.FolderId));
        Assert.AreEqual(new DateTime(2020, 1, 1), extraction.From);
        Assert.IsNull(extraction.To);
        Assert.AreSame(saved.Header.Concepts, extraction.Concepts, "not planned again");
        Assert.IsNull(extraction.SourceNoteIds, "the notes are searched again");

        saved.Header.Concepts = null;
        Assert.IsNull(ExtractionSectionRules.UpdateRequest(saved, null)!.Extraction.Concepts, "saved before 5.2b: planned again");
        var estimate = new DocumentProcessEstimateDto { Extraction = new ExtractionPreparedDto { Concepts = new() { new() { Name = "Planned for the estimate" } } } };
        Assert.AreSame(estimate.Extraction.Concepts, ExtractionSectionRules.UpdateRequest(saved, null, estimate)!.Extraction.Concepts,
            "the concepts of its estimate: not asked again for the run");
        Assert.IsNull(ExtractionSectionRules.UpdateRequest(Saved(withHeader: false), "Paid"), "without its header");
        Assert.AreNotEqual(DocumentProcessRules.RunKey(ExtractionSectionRules.UpdateRequest(Saved(), "Paid")!),
            DocumentProcessRules.RunKey(ExtractionSectionRules.UpdateRequest(Saved(), "Paid")!), "the update of another note is another run");
    }

    // The screens say the names in the language of the interface; the notes and the cards of the assistant, in English.
    [TestMethod]
    public void EveryFormat_AndKindOfResource_HasItsNameForTheScreens()
    {
        foreach (var format in ExtractionSectionRules.Formats)
            Assert.AreEqual(ExtractionDocument.FormatName(format), KntConst.ExtractionFormat[format]);
        foreach (var kind in Enum.GetValues<EnumResourceKind>())
            Assert.AreEqual(kind.ToString(), KntConst.ResourceKind[kind]);
    }

    [TestMethod]
    public void TheList_SaysWhatUpdateWillDo()
    {
        Assert.AreEqual("", ExtractionSectionRules.State(Saved()));
        Assert.AreEqual(ExtractionSectionRules.Edited, ExtractionSectionRules.State(Saved(asWritten: false)));
        Assert.AreEqual(ExtractionSectionRules.HeaderRemoved, ExtractionSectionRules.State(Saved(withHeader: false)));
        Assert.IsFalse(Saved(withHeader: false).CanUpdate);
        Assert.AreEqual("2", ExtractionSectionRules.SourcesText(Saved()));

        Assert.AreEqual(new DateTime(2026, 12, 12), Saved().Date, "the date of the extraction, not of the note");
    }

    // The estimate of an update: the notes it read, as the search finds them again now.
    private static DocumentProcessEstimateDto Found(SavedExtractionDto saved, int calls, double? seconds, params ExtractionSourceDto[] more)
    {
        var sources = saved.Header!.Sources.Select(s => new ExtractionSourceDto { NoteId = s.NoteId, NoteNumber = s.NoteNumber, Hash = s.Hash, Included = true }).ToList();
        sources.AddRange(more);
        return new DocumentProcessEstimateDto { Kind = EnumDocumentProcessKind.Extraction, Calls = calls, Seconds = seconds,
            Extraction = new ExtractionPreparedDto { Concepts = new() { new() { Name = "Planned now" } }, Sources = sources } };
    }

    [TestMethod]
    public void Update_AsksWithWhatChanged_WhatItTakes_AndWhatItDoesWithTheNote()
    {
        var saved = Saved();
        var same = Found(saved, 24, 360);
        Assert.IsTrue(ExtractionSectionRules.NothingChanged(saved, same));
        Assert.AreEqual("No source changed since 2026-12-12.\n\nWriting it takes 24 calls to gpt-6-luna, about " + SummaryTexts.Duration(360) + ".\n\n" +
            "Its text is replaced in #864; the current one stays in its History.\n\nWrite it again anyway?", ExtractionSectionRules.UpdateQuestion(saved, "gpt-6-luna", same));

        var changed = Found(saved, 1, null, new ExtractionSourceDto { NoteId = Guid.NewGuid(), NoteNumber = 870, Included = true },
            new ExtractionSourceDto { NoteId = Guid.NewGuid(), NoteNumber = 871, Included = false });
        changed.Extraction.Sources[0].Hash = "edited";
        changed.Extraction.Sources.RemoveAt(1);
        Assert.IsFalse(ExtractionSectionRules.NothingChanged(saved, changed));
        saved.IsAsWritten = false;
        var question = ExtractionSectionRules.UpdateQuestion(saved, "qwen", changed);
        StringAssert.StartsWith(question, "Since 2026-12-12: 1 new source, 1 changed, 1 no longer read.", "#871 was left out: not a source");
        StringAssert.Contains(question, "Writing it takes 1 call to qwen.");
        StringAssert.Contains(question, "#864 was edited after KNote wrote it: it is not changed, the update goes to a new note related to it.");
        StringAssert.EndsWith(question, "Update it?");

        saved.Header!.Concepts = null;
        StringAssert.Contains(ExtractionSectionRules.UpdateQuestion(saved, "qwen", Found(saved, 2, null)), ExtractionDocument.ConceptsAskedAgain);
        Assert.IsTrue(ExtractionSectionRules.NothingChanged(saved, Found(saved, 2, null)), "its concepts asked again, but the same notes found");
    }
}
