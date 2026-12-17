using System.Text.RegularExpressions;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// How an extraction of knowledge is read and written (KNote Atlas, stage 5, 5.1b, K28): the final answer split in its parts with
/// tolerance, what each call asks and the pieces of the notes.
/// </summary>
[TestClass]
public class ExtractionWritingRulesTests
{
    private static readonly List<ExtractionConceptDto> Concepts = new()
    {
        new() { Name = "Amstrad CPC" },
        new() { Name = "Prices" }
    };

    [TestMethod]
    public void TheFinalAnswer_IsSplitByItsHeadings()
    {
        var parts = ExtractionWritingRules.Split(
            "The body (#12).\n\n### A heading of the body\n\nMore.\n\n## Key points\n\n- One #12\n\n## Not found\n\n- The price\n\n## Contradictions\n\n- #12 and #13 differ");

        Assert.AreEqual("The body (#12).\n\n### A heading of the body\n\nMore.", parts.Body);
        Assert.AreEqual("- One #12", parts.KeyPoints);
        Assert.AreEqual("- The price", parts.NotFound);
        Assert.AreEqual("- #12 and #13 differ", parts.Contradictions);
    }

    [TestMethod]
    public void TheHeadings_AreReadWithTolerance()
    {
        var parts = ExtractionWritingRules.Split(
            "<think>Let me see.</think>\r\n## Body\r\nThe body.\r\n**Key points:**\r\n- One\r\n# NOT FOUND:\r\nThe price.\r\n#### contradictions\r\nTwo dates.\r\n## Key points\r\n- Two");

        Assert.AreEqual("The body.", parts.Body);
        Assert.AreEqual("- One\n- Two", parts.KeyPoints, "a part repeated is added");
        Assert.AreEqual("The price.", parts.NotFound);
        Assert.AreEqual("Two dates.", parts.Contradictions);
    }

    [TestMethod]
    public void WithoutHeadings_AllIsTheBody_AndAPartThatSaysNothing_IsEmpty()
    {
        var parts = ExtractionWritingRules.Split("Only a text.\n\n```\n## Key points\n```");
        Assert.AreEqual("Only a text.\n\n```\n## Key points\n```", parts.Body, "a heading in code is code");
        Assert.AreEqual(("", "", ""), (parts.KeyPoints, parts.NotFound, parts.Contradictions));

        foreach (var nothing in new[] { "None.", "Nothing.", "- none found", "N/A", "No contradictions found.", "nothing missing" })
        {
            var empty = ExtractionWritingRules.Split($"Text.\n## Not found\n{nothing}\n## Contradictions\n{nothing}");
            Assert.AreEqual(("", ""), (empty.NotFound, empty.Contradictions), nothing);
        }
        Assert.AreEqual("None of the notes says the price.", ExtractionWritingRules.Split("x\n## Not found\nNone of the notes says the price.").NotFound);
        Assert.AreEqual(new ExtractionWritingRules.Parts("", "", "", ""), ExtractionWritingRules.Split(null!));
    }

    [TestMethod]
    public void TheRequests_HaveTheRequest_TheConcepts_TheFormat_AndTheRepositorysMark()
    {
        var pieces = new List<SummaryPiece> { new("KN#12", "Topic: CPC") };
        var batch = ExtractionWritingRules.BatchRequest("The CPC\nand its price", Concepts, pieces, "KN#");
        StringAssert.StartsWith(batch, "Read these notes for the request «The CPC and its price» (concepts: «Amstrad CPC», «Prices»).");
        StringAssert.Contains(batch, "as KN#N with its number.");
        StringAssert.EndsWith(batch, "[KN#12]\nTopic: CPC");
        Assert.DoesNotContain("concepts:", ExtractionWritingRules.BatchRequest("x", Concepts.Take(1).ToList(), pieces), "one concept is the request");

        var join = ExtractionWritingRules.JoinRequest("The CPC", new[] { "a", "b" }, "KN#");
        StringAssert.Contains(join, "as KN#N.");
        StringAssert.EndsWith(join, "a" + LongDocumentRules.NotesSeparator + "b");

        var final = ExtractionWritingRules.FinalRequest("The CPC", EnumExtractionFormat.Timeline, 800, Concepts, new[] { "Prices" }, 3, new[] { "notes" }, " Spanish ", "KN#");
        StringAssert.StartsWith(final, "These are notes of the 3 notes read for the request «The CPC» (concepts: «Amstrad CPC», «Prices»).");
        StringAssert.Contains(final, ExtractionDocument.FormatInstructions(EnumExtractionFormat.Timeline) + " About 800 words");
        StringAssert.Contains(final, $"«{ExtractionDocument.KeyPointsHeading}»");
        StringAssert.Contains(final, $"«{ExtractionDocument.NotFoundHeading}»");
        StringAssert.Contains(final, $"«{ExtractionDocument.ContradictionsHeading}»");
        StringAssert.Contains(final, "searching for «Prices» found no note: if the notes you read don't say anything of it either, don't repeat it.");
        StringAssert.Contains(final, "as KN#N with its number, at the end of the sentence");
        StringAssert.EndsWith(final, "notes\n\nWrite it in Spanish.");
        StringAssert.EndsWith(ExtractionWritingRules.FinalRequest("x", EnumExtractionFormat.Synthesis, 0, Concepts, null!, 1, new[] { "n" }, null!),
            "Write it in the language of the request.");
        Assert.DoesNotContain("don't repeat", ExtractionWritingRules.FinalRequest("x", EnumExtractionFormat.Synthesis, 0, Concepts, new List<string>(), 1, new[] { "n" }, null!));
    }

    [TestMethod]
    public void TheRequests_CiteWithoutANumberThatCouldBeANote_NotAsSubject_AndOnlyRealContradictions()
    {
        // The quality of the extractions: a small model copied the #123 of the example (and the note 123 existed), another one wrote
        // «#233 says…» in each sentence, and details that a note doesn't give were taken as contradictions.
        var pieces = new List<SummaryPiece> { new("#12", "Topic: CPC") };
        var requests = new[]
        {
            ExtractionWritingRules.BatchRequest("The CPC", Concepts, pieces),
            ExtractionWritingRules.JoinRequest("The CPC", new[] { "a" }),
            ExtractionWritingRules.FinalRequest("The CPC", EnumExtractionFormat.Synthesis, 800, Concepts, null!, 3, new[] { "notes" }, null!),
            PeriodSummaryRules.BatchRequest("Week", pieces)
        };
        foreach (var request in requests)
            Assert.IsFalse(Regex.IsMatch(request.Replace("[#12]", ""), @"#\d"), request);

        var final = requests[2];
        StringAssert.Contains(final, "a note is never the subject of a sentence (not «#N says that…» nor «According to #N, …»)");
        StringAssert.Contains(final, "two notes give different values for the same fact");
        StringAssert.Contains(final, "are not contradictions");
        // What the notes don't say has no note to cite, and doesn't go in the text (it was written there as a section about the notes).
        StringAssert.Contains(final, "as a list, without citations (no note says it)");
        StringAssert.Contains(final, "Cite the notes of what you say in parts 1, 2 and 4");
        StringAssert.Contains(final, "what they don't say goes in part 3, not in the text");
        StringAssert.Contains(requests[0], "where two notes give different values for the same fact");
    }

    [TestMethod]
    public void ThePlan_AsksForDistinctiveKeywords_AndTheWritingForATextAboutTheSubject()
    {
        StringAssert.Contains(AiTaskCatalog.PlanExtraction.DefaultInstructions, "Never general words that many notes have");
        StringAssert.Contains(AiTaskCatalog.ExtractKnowledge.DefaultInstructions, "with the citations at the end of the sentences, not a review of the notes");
    }

    [TestMethod]
    public void TheWords_AndThePieces()
    {
        Assert.AreEqual(ExtractionDocument.DefaultWords + ExtractionWritingRules.OtherPartsWords, ExtractionWritingRules.FinalWords(0));
        Assert.AreEqual(ExtractionDocument.MaxWords + ExtractionWritingRules.OtherPartsWords, ExtractionWritingRules.FinalWords(100_000));

        var note = new PeriodNoteDto { NoteNumber = 12, Topic = "CPC", FolderPath = "Home", Text = "The text.", Tasks = new() { "Buy the tape" } };
        var piece = ExtractionWritingRules.Pieces(new[] { note }, "KN#").Single();
        Assert.AreEqual("KN#12", piece.Label);
        StringAssert.Contains(piece.Text, "\nTasks:\n- Buy the tape");
        StringAssert.Contains(PeriodSummaryRules.PieceText(note), "\nTasks with activity in the period:\n- Buy the tape", "a period summary, as before");
    }
}
