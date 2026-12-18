using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>extract_knowledge and propose_card of the assistant (KNote Atlas, stage 6, 6.2, L6-L9), without a repository: what the model
/// writes, the line of the card, its estimate, and what the model is told when it is accepted.</summary>
[TestClass]
public class AiKnowledgeActionRulesTests
{
    [TestMethod]
    [DataRow(null, EnumExtractionFormat.Synthesis)]
    [DataRow("Study guide", EnumExtractionFormat.StudyGuide)]
    [DataRow("study_guide", EnumExtractionFormat.StudyGuide)]
    [DataRow("guía de estudio", EnumExtractionFormat.StudyGuide)]
    [DataRow("catálogo", EnumExtractionFormat.Catalog)]
    [DataRow("Report", EnumExtractionFormat.Report)]
    [DataRow("timeline", EnumExtractionFormat.Timeline)]
    [DataRow("story with photos", EnumExtractionFormat.StoryWithPhotos)]
    public void TheFormat_AsTheModelWritesIt(string? text, EnumExtractionFormat expected) =>
        Assert.AreEqual((expected, null), AiKnowledgeActionRules.Format(text));

    [TestMethod]
    public void AnUnknownFormat_SaysWhichThereAre() =>
        StringAssert.Contains(AiKnowledgeActionRules.Format("poem").Error, "timeline");

    [TestMethod]
    [DataRow("Cronología de Sinclair, de unas 800 palabras", 800)]
    [DataRow("A report of 2,000 words", 2000)]
    [DataRow("The 68008 and its 128 KB", 0)]
    [DataRow(null, 0)]
    public void TheWords_LeftInTheRequest(string? request, int expected) => Assert.AreEqual(expected, AiKnowledgeActionRules.Words(request));

    [TestMethod]
    public void TheLineOfAnExtraction_SaysWhatWasAskedFor()
    {
        var request = ExtractionSectionRules.Request("The  networks\nof the QL", EnumExtractionFormat.StudyGuide, 800, null, null, null, null);
        Assert.AreEqual("Extract knowledge: «The networks of the QL», study guide of about 800 words, in a new note",
            AiKnowledgeActionRules.ExtractionText(request, null, null));
        request.From = new DateTime(2025, 1, 1);
        Assert.AreEqual("Extract knowledge: «The networks of the QL», study guide of about 800 words, from the notes of QL\\Articles, modified from 2025-01-01, in Spanish, in a new note",
            AiKnowledgeActionRules.ExtractionText(request, @"QL\Articles", " Spanish "));
        request.To = new DateTime(2025, 6, 30);
        StringAssert.Contains(AiKnowledgeActionRules.ExtractionText(request, null, null), "modified from 2025-01-01 to 2025-06-30");
    }

    [TestMethod]
    public void AnExtraction_AlwaysHasItsCard_WithItsEstimate_AndOnlyStarts()
    {
        var action = new AiActionDto { Kind = AiActionRules.ExtractKnowledge, Text = "Extract knowledge: «X»", Content = "24 notes to read" };
        Assert.IsTrue(AiActionRules.NeedsCard(action.Kind, approved: true, onNewNote: false));
        Assert.IsFalse(AiActionRules.CanDontAskAgain([action]));
        StringAssert.Contains(AiActionRules.CardText(action), "24 notes to read");
        action.Status = EnumAiActionStatus.Done;
        StringAssert.StartsWith(AiActionRules.Line(action), "▶ Started:");
        StringAssert.StartsWith(AiActionRules.Outcome(action), AiKnowledgeActionRules.ExtractionStarted);
    }

    [TestMethod]
    public void TheCardOfAnExtraction_ListsTheFirstNotesItReads()
    {
        var prepared = new ExtractionPreparedDto { CitationMark = "^" };
        prepared.Sources.Add(new ExtractionSourceDto { NoteNumber = 549, Topic = "Viejo informático", Included = true });
        prepared.Sources.Add(new ExtractionSourceDto { NoteNumber = 513, Topic = "Out", Included = false });
        prepared.Sources.Add(new ExtractionSourceDto { NoteNumber = 491, Topic = new string('x', 80), Included = true });
        Assert.AreEqual($"Notes it reads: ^549 «Viejo informático», ^491 «{new string('x', 59)}…».", AiKnowledgeActionRules.NotesLine(prepared));

        for (var n = 1; n <= 12; n++)
            prepared.Sources.Add(new ExtractionSourceDto { NoteNumber = 1000 + n, Topic = $"N{n}", Included = true });
        StringAssert.EndsWith(AiKnowledgeActionRules.NotesLine(prepared), " and 4 more.");
        Assert.IsNull(AiKnowledgeActionRules.NotesLine(new ExtractionPreparedDto()));

        var estimate = new DocumentProcessEstimateDto { Kind = EnumDocumentProcessKind.Extraction, Notes = 14, Extraction = prepared };
        var detail = AiKnowledgeActionRules.ExtractionDetail(estimate, "Ollama");
        StringAssert.Contains(detail, "Notes it reads: ^549");
        StringAssert.EndsWith(detail, AiKnowledgeActionRules.RunsInBackground);
    }

    [TestMethod]
    public void ACardProposed_SaysItsNotes_AndThatItIsNotCreated()
    {
        Assert.AreEqual("Propose the knowledge card «Microdrives», from 2 notes: #12, #40", AiKnowledgeActionRules.CardText(" Microdrives ", [12, 40]));
        var action = new AiActionDto { Kind = AiActionRules.ProposeCard, Text = "Propose", Status = EnumAiActionStatus.Done };
        Assert.IsTrue(AiActionRules.NeedsCard(action.Kind, approved: false, onNewNote: false));
        StringAssert.Contains(AiActionRules.Outcome(action), "NOT created");
        StringAssert.StartsWith(AiActionRules.Line(action), "✔");
    }
}
