using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The runs of the summaries, translations and period summaries in the queue (T.3a, T24, T27, T30): the key of a run (the whole request),
/// how many a user can have and which one a window follows.
/// </summary>
[TestClass]
public class DocumentProcessRulesTests
{
    private static readonly Guid Document = Guid.NewGuid();

    private static DocumentProcessRequestDto Summary(string language = "English", EnumSummaryLength length = EnumSummaryLength.Medium) =>
        new() { ResourceId = Document, Kind = EnumDocumentProcessKind.Summarize, Language = language, Length = length };

    private static DocumentProcessRequestDto Period(string subject = "Work") => new()
    {
        Kind = EnumDocumentProcessKind.PeriodSummary,
        Period = new PeriodSummaryRequestDto
        {
            Selection = new NoteSelectionRequestDto { From = new DateTime(2026, 11, 1), To = new DateTime(2026, 11, 30) },
            Subject = subject, Words = 1000, ConceptAttributeIds = new() { Guid.Parse("00000000-0000-0000-0000-000000000002"), Guid.Parse("00000000-0000-0000-0000-000000000001") }
        }
    };

    [TestMethod]
    public void TheSameRequest_IsTheSameRun_AndAnyChangeIsAnother()
    {
        Assert.AreEqual(DocumentProcessRules.RunKey(Summary()), DocumentProcessRules.RunKey(Summary(" english ")), "without case or spaces");
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Summary()), DocumentProcessRules.RunKey(Summary("Spanish")), "another language");
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Summary()), DocumentProcessRules.RunKey(Summary(length: EnumSummaryLength.Long)));
        var translation = Summary();
        translation.Kind = EnumDocumentProcessKind.Translate;
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Summary()), DocumentProcessRules.RunKey(translation), "another kind");
        var model = Summary();
        model.ProviderAlias = "Other";
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Summary()), DocumentProcessRules.RunKey(model), "another model");
        var other = Summary();
        other.ResourceId = Guid.NewGuid();
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Summary()), DocumentProcessRules.RunKey(other), "another document");
    }

    [TestMethod]
    public void ATranslation_HasNoLength_AndAPeriodIsAllItsFields()
    {
        DocumentProcessRequestDto Translation(EnumSummaryLength length) =>
            new() { ResourceId = Document, Kind = EnumDocumentProcessKind.Translate, Language = "Spanish", Length = length };
        Assert.AreEqual(DocumentProcessRules.RunKey(Translation(EnumSummaryLength.Short)), DocumentProcessRules.RunKey(Translation(EnumSummaryLength.Long)));

        Assert.AreEqual(DocumentProcessRules.RunKey(Period()), DocumentProcessRules.RunKey(Period()));
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Period()), DocumentProcessRules.RunKey(Period("Home")));
        var reordered = Period();
        reordered.Period.ConceptAttributeIds.Reverse();
        Assert.AreEqual(DocumentProcessRules.RunKey(Period()), DocumentProcessRules.RunKey(reordered), "the attributes in any order");
        var later = Period();
        later.Period.Selection.To = new DateTime(2026, 12, 1);
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Period()), DocumentProcessRules.RunKey(later));
    }

    private static DocumentProcessRequestDto Extraction(Action<ExtractionRequestDto>? change = null)
    {
        var request = new DocumentProcessRequestDto
        {
            Kind = EnumDocumentProcessKind.Extraction,
            Extraction = new ExtractionRequestDto
            {
                Request = "The history of the CPC", Words = 800, From = new DateTime(2026, 1, 1),
                Concepts = new() { new() { Name = "CPC", Phrases = { "the computer" }, Keywords = { "Amstrad" } } },
                SourceNoteIds = new() { Guid.Parse("00000000-0000-0000-0000-000000000002"), Guid.Parse("00000000-0000-0000-0000-000000000001") }
            }
        };
        change?.Invoke(request.Extraction);
        return request;
    }

    [TestMethod]
    public void AnExtraction_IsAllItsFields_ItsConcepts_AndItsSourcesInAnyOrder()
    {
        var key = DocumentProcessRules.RunKey(Extraction());
        Assert.AreEqual(key, DocumentProcessRules.RunKey(Extraction(e => e.Request = " the history of the cpc ")), "without case or spaces");
        Assert.AreEqual(key, DocumentProcessRules.RunKey(Extraction(e => e.SourceNoteIds.Reverse())), "the sources in any order");
        foreach (var (change, what) in new (Action<ExtractionRequestDto>, string)[]
        {
            (e => e.Request = "Another", "another request"),
            (e => e.Format = EnumExtractionFormat.Timeline, "another format"),
            (e => e.Words = 1500, "other words"),
            (e => e.SearchFolderId = Guid.NewGuid(), "another folder to search"),
            (e => e.From = null, "another period"),
            (e => e.To = new DateTime(2026, 6, 30), "another end"),
            (e => e.FolderId = Guid.NewGuid(), "another folder to save it"),
            (e => e.Concepts = null, "the concepts asked to the AI"),
            (e => e.Concepts[0].Keywords.Add("Sinclair"), "another keyword"),
            (e => e.SourceNoteIds = null, "the sources not chosen")
        })
            Assert.AreNotEqual(key, DocumentProcessRules.RunKey(Extraction(change)), what);
    }

    [TestMethod]
    public void AnExtraction_NeedsItsRequest_AndItsWordsAreKeptBetweenTheLimits()
    {
        Assert.AreEqual("The request of the extraction is required.", DocumentProcessRules.ExtractionError(new DocumentProcessRequestDto { Kind = EnumDocumentProcessKind.Extraction }));
        Assert.AreEqual("The request of the extraction is required.", DocumentProcessRules.ExtractionError(null!));
        Assert.AreEqual(ExtractionPlanRules.RequestError("x"), DocumentProcessRules.ExtractionError(Extraction(e => e.Request = "x")));
        var tooLong = Extraction(e => e.Words = 100_000);
        Assert.IsNull(DocumentProcessRules.ExtractionError(tooLong));
        Assert.AreEqual(ExtractionDocument.MaxWords, tooLong.Extraction.Words);
    }

    [TestMethod]
    public void AUser_QueuesFiveAtMost()
    {
        Assert.IsTrue(DocumentProcessRules.CanQueue(4));
        Assert.IsFalse(DocumentProcessRules.CanQueue(DocumentProcessRules.MaxPerUser));
        Assert.AreEqual(2, DocumentProcessRules.Live(new[]
        {
            new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Queued },
            new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Reading },
            new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Completed },
            null!
        }));
    }

    [TestMethod]
    public void AWindow_FollowsTheRunGoingOnOfItsDocumentAndKind_OrTheLastOne()
    {
        var other = Guid.NewGuid();
        var finished = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Summarize, ResourceId = Document, Phase = EnumDocumentProcessPhase.Completed, NoteNumber = 1 };
        var older = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Summarize, ResourceId = Document, Phase = EnumDocumentProcessPhase.Completed, NoteNumber = 2 };
        var running = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Summarize, ResourceId = Document, Phase = EnumDocumentProcessPhase.Reading };
        var translation = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Translate, ResourceId = Document, Phase = EnumDocumentProcessPhase.Queued };
        var otherDocument = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Summarize, ResourceId = other, Phase = EnumDocumentProcessPhase.Queued };
        var period = new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.PeriodSummary, Phase = EnumDocumentProcessPhase.Completed };

        // The newest first.
        Assert.AreSame(finished, DocumentProcessRules.ForDocument(new[] { translation, finished, older }, Document, EnumDocumentProcessKind.Summarize));
        Assert.AreSame(running, DocumentProcessRules.ForDocument(new[] { finished, running, older }, Document, EnumDocumentProcessKind.Summarize));
        Assert.AreSame(translation, DocumentProcessRules.ForDocument(new[] { finished, translation }, Document, EnumDocumentProcessKind.Translate));
        Assert.IsNull(DocumentProcessRules.ForDocument(new[] { otherDocument, period }, Document, EnumDocumentProcessKind.Summarize));
        Assert.AreSame(period, DocumentProcessRules.ForPeriod(new[] { finished, period }));
        Assert.IsNull(DocumentProcessRules.ForPeriod(null!));
    }

    [TestMethod]
    public void ACard_ItsRunKeyIsTheCardAndWhetherItIsRewritten_AndItIsRequired()
    {
        var card = Guid.NewGuid();
        DocumentProcessRequestDto Write(Guid noteId, bool rewrite = false, string language = "English") => new()
        {
            Kind = EnumDocumentProcessKind.KnowledgeCard, Language = language, KnowledgeCard = new KnowledgeCardRequestDto { NoteId = noteId, Rewrite = rewrite }
        };

        Assert.AreEqual(DocumentProcessRules.RunKey(Write(card)), DocumentProcessRules.RunKey(Write(card)));
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Write(card)), DocumentProcessRules.RunKey(Write(card, language: "Spanish")),
            "the language of the app, if the settings have none");
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Write(card)), DocumentProcessRules.RunKey(Write(card, rewrite: true)));
        Assert.AreNotEqual(DocumentProcessRules.RunKey(Write(card)), DocumentProcessRules.RunKey(Write(Guid.NewGuid())));
        Assert.IsNull(DocumentProcessRules.KnowledgeCardError(Write(card)));
        Assert.IsNotNull(DocumentProcessRules.KnowledgeCardError(Write(Guid.Empty)));
        Assert.IsNotNull(DocumentProcessRules.KnowledgeCardError(new DocumentProcessRequestDto { Kind = EnumDocumentProcessKind.KnowledgeCard }));
    }
}
