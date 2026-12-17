using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// How much a card reads (KNote Atlas, stage 5, 5.3a): the notes found only by words after the others; of a long note, its beginning and
/// the paragraphs that name the subject, with «[…]» where something was left out; a short note whole.
/// </summary>
[TestClass]
public class KnowledgeReadingRulesTests
{
    private static ExtractionSourceDto Source(int number, EnumExtractionReason reason) => new() { NoteId = Guid.NewGuid(), NoteNumber = number, Reason = reason };

    [TestMethod]
    public void Ordered_TheStartFirst_ThenTheOthers_ThenTheOnesOnlyByWords_EachInItsOrder()
    {
        var sources = new[]
        {
            Source(1, EnumExtractionReason.Keywords), Source(2, EnumExtractionReason.Meaning), Source(3, EnumExtractionReason.Keywords),
            Source(4, EnumExtractionReason.Start), Source(5, EnumExtractionReason.Cited), Source(6, EnumExtractionReason.Relation)
        };

        CollectionAssert.AreEqual(new[] { 4, 2, 5, 6, 1, 3 }, KnowledgeReadingRules.Ordered(sources).Select(s => s.NoteNumber).ToList());
    }

    [TestMethod]
    public void Passages_AShortNoteWhole()
    {
        Assert.AreEqual("Short text about the QL.", KnowledgeReadingRules.Passages("Short text about the QL.", new[] { "QL" }));
        Assert.AreEqual("", KnowledgeReadingRules.Passages(null!, null!));
    }

    [TestMethod]
    public void Passages_OfALongNote_ItsBeginningAndTheParagraphsThatNameTheSubject_WithoutCaseOrAccents()
    {
        var filler = string.Join("\n\n", Enumerable.Range(0, 60).Select(i => $"Paragraph {i} about the Motorola 6800 family and its history. " + new string('x', 400)));
        var text = $"The history of Motorola.\n\n{filler}\n\nThe Sinclair QL used the 68008.\n\n{filler}\n\nEl SINCLAIR QL llegó a España.\n\nThe end.";

        var read = KnowledgeReadingRules.Passages(text, new[] { "Sinclair QL", "QL" }, 6_000);

        Assert.IsTrue(read.Length <= 6_000, $"{read.Length}");
        StringAssert.StartsWith(read, "The history of Motorola.");
        StringAssert.Contains(read, "The Sinclair QL used the 68008.");
        StringAssert.Contains(read, "El SINCLAIR QL llegó a España.");
        StringAssert.Contains(read, $"\n\n{KnowledgeReadingRules.Gap}\n\nThe Sinclair QL used the 68008.");
        StringAssert.EndsWith(read, KnowledgeReadingRules.Gap, "the end was left out");
        Assert.IsFalse(read.Contains("Paragraph 59 about"));
    }

    [TestMethod]
    public void Passages_AVeryLongParagraph_CutAtASpace()
    {
        var text = new string('a', 2_000) + " " + string.Join(" ", Enumerable.Repeat("word", 5_000));

        var read = KnowledgeReadingRules.Passages(text, new[] { "Sinclair QL" }, 3_000);

        Assert.IsTrue(read.Length <= 3_000, $"{read.Length}");
        StringAssert.EndsWith(read, " …", "a paragraph cut at a space");
    }

    [TestMethod]
    public void Size_TheTextTasksAndResources()
    {
        Assert.AreEqual(10, KnowledgeReadingRules.Size(new PeriodNoteDto { Text = "12345", Tasks = { "12" }, Resources = { "123" } }));
        Assert.AreEqual(0, KnowledgeReadingRules.Size(null!));
    }
}
