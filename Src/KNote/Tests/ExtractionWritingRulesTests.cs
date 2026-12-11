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
        StringAssert.Contains(batch, "as KN#123.");
        StringAssert.EndsWith(batch, "[KN#12]\nTopic: CPC");
        Assert.DoesNotContain("concepts:", ExtractionWritingRules.BatchRequest("x", Concepts.Take(1).ToList(), pieces), "one concept is the request");

        var join = ExtractionWritingRules.JoinRequest("The CPC", new[] { "a", "b" }, "KN#");
        StringAssert.Contains(join, "as KN#123.");
        StringAssert.EndsWith(join, "a" + LongDocumentRules.NotesSeparator + "b");

        var final = ExtractionWritingRules.FinalRequest("The CPC", EnumExtractionFormat.Timeline, 800, Concepts, new[] { "Prices" }, 3, new[] { "notes" }, " Spanish ", "KN#");
        StringAssert.StartsWith(final, "These are notes of the 3 notes read for the request «The CPC» (concepts: «Amstrad CPC», «Prices»).");
        StringAssert.Contains(final, ExtractionDocument.FormatInstructions(EnumExtractionFormat.Timeline) + " About 800 words");
        StringAssert.Contains(final, $"«{ExtractionDocument.KeyPointsHeading}»");
        StringAssert.Contains(final, $"«{ExtractionDocument.NotFoundHeading}»");
        StringAssert.Contains(final, $"«{ExtractionDocument.ContradictionsHeading}»");
        StringAssert.Contains(final, "searching for «Prices» found no note: if the notes you read don't say anything of it either, don't repeat it.");
        StringAssert.Contains(final, "as KN#123.");
        StringAssert.EndsWith(final, "notes\n\nWrite it in Spanish.");
        StringAssert.EndsWith(ExtractionWritingRules.FinalRequest("x", EnumExtractionFormat.Synthesis, 0, Concepts, null!, 1, new[] { "n" }, null!),
            "Write it in the language of the request.");
        Assert.DoesNotContain("don't repeat", ExtractionWritingRules.FinalRequest("x", EnumExtractionFormat.Synthesis, 0, Concepts, new List<string>(), 1, new[] { "n" }, null!));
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
