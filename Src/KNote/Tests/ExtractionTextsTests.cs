using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Jobs;

namespace KNote.Tests;

/// <summary>
/// What the apps say of an extraction of knowledge (KNote Atlas, stage 5, 5.1b): its estimate, its progress and its line in the panel
/// «Background jobs».
/// </summary>
[TestClass]
public class ExtractionTextsTests
{
    [TestMethod]
    public void TheEstimate_SaysItsConcepts_TheNotesRead_AndWhyNotByMeaning()
    {
        var estimate = new DocumentProcessEstimateDto
        {
            Kind = EnumDocumentProcessKind.Extraction, Notes = 60, Characters = 120_000, Calls = 9, Model = "qwen3.5:9b", IsPaid = true, JobsAhead = 1,
            Extraction = new ExtractionPreparedDto
            {
                Concepts = { new() { Name = "Amstrad CPC" }, new() { Name = "Prices" } },
                Sources = Enumerable.Range(0, 70).Select(_ => new ExtractionSourceDto()).ToList(),
                OverTheLimit = 10, ConceptsWithoutSources = { "Prices" }, MeaningNotUsed = "The repository has no semantic index."
            }
        };

        CollectionAssert.AreEqual(new[]
        {
            "Concepts: «Amstrad CPC», «Prices».",
            "Searched only by words: The repository has no semantic index.",
            $"60 notes to read of 70 found (10 left out by the limit of 60), {120_000:N0} characters: 9 calls to the model.",
            "Searching for «Prices» found no note.",
            "qwen3.5:9b: no time yet, its first period summary or extraction will say its pace.",
            "The notes are sent to OpenAI, which charges for it.",
            SummaryTexts.JobsAhead(1)
        }, SummaryTexts.EstimateLines(estimate, "OpenAI"));

        estimate.Extraction.MeaningNotUsed = null;
        estimate.Extraction.IndexBeingUpdated = true;
        estimate.Seconds = 600;
        var lines = SummaryTexts.EstimateLines(estimate, "OpenAI");
        CollectionAssert.Contains(lines, "The search index is being updated: the newest changes may not be found yet.");
        CollectionAssert.Contains(lines, "About 10 min with qwen3.5:9b.");
    }

    [TestMethod]
    public void TheProgress_AndThePanelOfJobs_SayItIsAnExtraction()
    {
        DocumentProcessProgressDto Progress(EnumDocumentProcessPhase phase) =>
            new() { Kind = EnumDocumentProcessKind.Extraction, FileName = "The CPC", Phase = phase, CallsDone = 2, CallsTotal = 5, NoteNumber = 42 };

        Assert.AreEqual("Finding the notes about the request", SummaryTexts.Progress(Progress(EnumDocumentProcessPhase.FindingSources)));
        Assert.AreEqual("Preparing", SummaryTexts.Progress(Progress(EnumDocumentProcessPhase.Preparing)));
        Assert.AreEqual("Reading the notes: 2 of 5", SummaryTexts.Progress(Progress(EnumDocumentProcessPhase.Reading)));
        Assert.AreEqual("Writing the extraction", SummaryTexts.Progress(Progress(EnumDocumentProcessPhase.Writing)));
        Assert.AreEqual("Done: the extraction is in the note #42.", SummaryTexts.Progress(Progress(EnumDocumentProcessPhase.Completed)));
        Assert.AreEqual(SummaryTexts.ExtractionTitle, SummaryTexts.TitleOf(EnumDocumentProcessKind.Extraction));
        Assert.AreEqual(SummaryTexts.ExtractionRunning, SummaryTexts.RunningOf(EnumDocumentProcessKind.Extraction));

        Assert.AreEqual("Extraction «The CPC»: note #42", KntAtlasOutcomes.Of(Progress(EnumDocumentProcessPhase.Completed)).Message);
    }
}
