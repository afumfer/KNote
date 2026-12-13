using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The document of an extraction of knowledge (KNote Atlas, stage 5, K28-K31): the hidden header with its request and the fingerprints
/// of its sources and of its text (read back; the text changed by a person is noticed), the data, the body and the parts of the AI with
/// KNote's headings, the concepts without sources written by KNote, the citations of notes not read without a link, the table of the
/// sources, the relations in the order they are cited and the original as the AI wrote it.
/// </summary>
[TestClass]
public class ExtractionDocumentTests
{
    private static readonly DateTime Date = new(2026, 12, 10, 9, 30, 0);

    private static ExtractionSaveDto Extraction(string mark = NoteCitationLinker.DefaultMark)
    {
        var games = new PeriodNoteDto { NoteId = Guid.NewGuid(), NoteNumber = 12, Topic = "Roland in the caves", FolderPath = @"Home\Retro", Text = "A game.", Score = 0.8 };
        var cpc = new PeriodNoteDto { NoteId = Guid.NewGuid(), NoteNumber = 40, Topic = "The CPC 464", FolderPath = @"Home\Retro", Text = "The computer.", Score = 0.7 };
        var m = NoteCitationLinker.NormalizeMark(mark);
        return new ExtractionSaveDto
        {
            Request = new ExtractionRequestDto { Request = "History of the Amstrad CPC", Format = EnumExtractionFormat.Timeline, Words = 800, From = new DateTime(2020, 1, 1) },
            Model = "qwen3.5:9b", Language = "English", Calls = 3, Seconds = 125,
            Body = $"The story of the CPC.\n\n## Timeline\n\n- 1984: the CPC 464 ({m}40).\n- 1985: Roland ({m}12), see also {m}77.",
            KeyPoints = $"- The CPC came first ({m}40).",
            NotFound = "The price is not said.",
            Contradictions = "",
            Prepared = new ExtractionPreparedDto
            {
                CitationMark = mark,
                Concepts = { new() { Name = "Amstrad CPC" }, new() { Name = "Prices" } },
                ConceptsWithoutSources = { "Prices" },
                Notes = { games, cpc },
                Sources =
                {
                    new() { NoteId = games.NoteId, NoteNumber = 12, Concept = "Amstrad CPC", Reason = EnumExtractionReason.Meaning, Similarity = 0.71f, Included = true },
                    new() { NoteId = cpc.NoteId, NoteNumber = 40, Concept = "Amstrad CPC", Reason = EnumExtractionReason.Cited, FromNoteNumber = 12, Included = true },
                    new() { NoteId = Guid.NewGuid(), NoteNumber = 50, Concept = "Amstrad CPC", Reason = EnumExtractionReason.Keywords, Keyword = "CPC" }
                },
                KNoteNotes = 2
            }
        };
    }

    [TestMethod]
    public void TheDocument_HasItsHeader_ItsData_AndItsParts()
    {
        var extraction = Extraction();

        var text = ExtractionDocument.Build(extraction, @"Home\Retro", Date);

        StringAssert.StartsWith(text, "<!-- knt-extraction {");
        StringAssert.Contains(text, "> Extraction of knowledge: «History of the Amstrad CPC»");
        StringAssert.Contains(text, "**Timeline**, about 800 words · folder **Home\\Retro** and its subfolders · from 2020-01-01");
        StringAssert.Contains(text, "2 notes read of 3 found (and 2 of KNote's own, never read) · qwen3.5:9b · 2026-12-10 · English");
        StringAssert.Contains(text, "3 calls to the model, 2 min · 1 citation not recognized: #⁠77");
        StringAssert.Contains(text, "#### Timeline", "the headings of the AI below KNote's");
        StringAssert.Contains(text, "see also #⁠77", "a note not read is not a link");
        StringAssert.Contains(text, "## Key points\n\n- The CPC came first (#40).");
        StringAssert.Contains(text, "## Not found\n\n- «Prices»: no note was found searching for it.\n\nThe price is not said.");
        StringAssert.Contains(text, $"## Contradictions\n\n{ExtractionDocument.NoContradictions}");
        StringAssert.Contains(text, "| #12 | Roland in the caves | Home\\Retro | Amstrad CPC | meaning 0.71 |");
        StringAssert.Contains(text, "| #40 | The CPC 464 | Home\\Retro | Amstrad CPC | cited by #12 |");
        Assert.IsFalse(text.Contains("#50"), "a source not read is not in the table");
    }

    [TestMethod]
    public void TheHeader_IsReadBack_AndATextChangedByAPerson_IsNoticed()
    {
        var extraction = Extraction();
        var text = TextLineEndings.ToCrLf(ExtractionDocument.Build(extraction, null, Date));

        var header = ExtractionDocument.ReadHeader(text);

        Assert.IsNotNull(header);
        Assert.AreEqual(("History of the Amstrad CPC", EnumExtractionFormat.Timeline, 800, "qwen3.5:9b"), (header.Request, header.ExtractionFormat, header.Words, header.Model));
        Assert.AreEqual(new DateTime(2020, 1, 1), header.From);
        CollectionAssert.AreEqual(new[] { 12, 40 }, header.Sources.Select(s => s.NoteNumber).ToList());
        Assert.AreEqual(ExtractionSourceRules.Hash(extraction.Prepared.Notes[0]), header.Sources[0].Hash);
        Assert.IsTrue(ExtractionDocument.IsAsWritten(text), "with CR LF, as it is saved");
        Assert.IsFalse(ExtractionDocument.WithoutHeader(text).Contains("knt-extraction"));

        Assert.IsFalse(ExtractionDocument.IsAsWritten(text.Replace("- 1984", "- 1983")));
        Assert.IsTrue(ExtractionDocument.IsAsWritten(text + "\r\n\r\n"), "blank lines at the end don't count");
        Assert.IsNull(ExtractionDocument.ReadHeader("A note without header."));
        Assert.IsNull(ExtractionDocument.ReadHeader("<!-- knt-extraction {not json} -->"));
    }

    [TestMethod]
    public void TheRequest_InTheHeader_CanHaveAnything()
    {
        var extraction = Extraction();
        extraction.Request.Request = "What does «--> }» mean in <b>our</b> notes?";

        var header = ExtractionDocument.ReadHeader(ExtractionDocument.Build(extraction, null, Date));

        Assert.AreEqual(extraction.Request.Request, header?.Request);
    }

    [TestMethod]
    public void TheCitations_FollowTheMarkOfTheRepository()
    {
        var text = ExtractionDocument.Build(Extraction("KN#"), null, Date);

        StringAssert.Contains(text, "(KN#40)");
        StringAssert.Contains(text, "see also KN#⁠77");
        StringAssert.Contains(text, "| KN#40 | The CPC 464 |");
        StringAssert.Contains(text, "cited by KN#12");
    }

    [TestMethod]
    public void TheSources_InTheOrderTheyAreCited_AndTheOriginal()
    {
        var extraction = Extraction();

        var sources = ExtractionDocument.Sources(extraction);

        CollectionAssert.AreEqual(new[] { 40, 12 }, sources.Select(s => s.NoteNumber).ToList(), "#40 is cited first");
        Assert.AreEqual((1, 0.7), (sources[0].Order, sources[0].Weight));
        var original = ExtractionDocument.Original(extraction);
        StringAssert.StartsWith(original, "## Body\n\nThe story of the CPC.\n\n## Timeline");
        StringAssert.Contains(original, "## Not found\n\nThe price is not said.");
    }

    [TestMethod]
    public void NothingWritten_TheFormats_TheTopic_AndTheWords()
    {
        var extraction = Extraction();
        extraction.KeyPoints = " ";
        extraction.NotFound = null;
        extraction.Prepared.ConceptsWithoutSources.Clear();

        var text = ExtractionDocument.Build(extraction, null, Date);

        StringAssert.Contains(text, $"## Key points\n\n{ExtractionDocument.NothingWritten}");
        StringAssert.Contains(text, $"## Not found\n\n{ExtractionDocument.NothingNotFound}");
        Assert.AreEqual("Study guide", ExtractionDocument.FormatName(EnumExtractionFormat.StudyGuide));
        Assert.AreEqual("Story with photos", ExtractionDocument.FormatName(EnumExtractionFormat.StoryWithPhotos));
        foreach (var format in Enum.GetValues<EnumExtractionFormat>())
            Assert.IsFalse(string.IsNullOrWhiteSpace(ExtractionDocument.FormatInstructions(format)));
        Assert.AreEqual("A request in two lines", ExtractionDocument.Topic("A request\r\nin  two lines"));
        Assert.AreEqual(ExtractionDocument.MaxTopicLength, ExtractionDocument.Topic(new string('a', 300)).Length);
        Assert.AreEqual(ExtractionDocument.DefaultWords, ExtractionDocument.ClampWords(0));
        Assert.AreEqual(ExtractionDocument.MaxWords, ExtractionDocument.ClampWords(100000));
        Assert.AreEqual(ExtractionDocument.MinWords, ExtractionDocument.ClampWords(10));
    }

    [TestMethod]
    public void TheHeader_KeepsTheConcepts_ForTheUpdate()
    {
        var header = ExtractionDocument.ReadHeader(ExtractionDocument.Build(Extraction(), null, Date))!;

        CollectionAssert.AreEqual(new[] { "Amstrad CPC", "Prices" }, header.Concepts!.Select(c => c.Name).ToList());
        Assert.IsNull(ExtractionDocument.ReadHeader("<!-- knt-extraction {\"request\":\"Old\"} -->\nText")!.Concepts, "the ones saved before 5.2b");
    }

    [TestMethod]
    public void TheChanges_TheNewSources_TheChanged_AndTheOnesNoLongerRead()
    {
        var extraction = Extraction();
        var games = extraction.Prepared.Notes[0];
        var cpc = extraction.Prepared.Notes[1];
        var gone = Guid.NewGuid();
        var previous = new ExtractionHeaderDto
        {
            Date = new DateTime(2026, 12, 1),
            Concepts = new() { new() { Name = "Amstrad CPC" } },
            Sources =
            {
                new() { NoteId = games.NoteId, NoteNumber = 12, Hash = ExtractionSourceRules.Hash(games) },
                new() { NoteId = cpc.NoteId, NoteNumber = 40, Hash = "another" },
                new() { NoteId = gone, NoteNumber = 9 }
            }
        };

        var changes = ExtractionDocument.Changes(previous, extraction.Prepared.Notes);

        Assert.AreEqual("## Changes since 2026-12-01\n\n- Changed since then: #40 «The CPC 464».\n- No longer read: #9.", changes);

        previous.Sources.RemoveAll(s => s.NoteId == games.NoteId);
        StringAssert.Contains(ExtractionDocument.Changes(previous, extraction.Prepared.Notes, "KN#"), "- New sources: KN#12 «Roland in the caves».");

        var same = new ExtractionHeaderDto
        {
            Date = new DateTime(2026, 12, 1),
            Concepts = new() { new() { Name = "Amstrad CPC" } },
            Sources = extraction.Prepared.Notes.Select(n => new ExtractionHeaderSourceDto { NoteId = n.NoteId, NoteNumber = n.NoteNumber, Hash = ExtractionSourceRules.Hash(n) }).ToList()
        };
        Assert.AreEqual("## Changes since 2026-12-01\n\nNo source changed: the same notes are read, as they were.", ExtractionDocument.Changes(same, extraction.Prepared.Notes));
    }

    [TestMethod]
    public void AnUpdate_SaysItsChanges_AfterTheData_AndTheNoteChangedByAPerson()
    {
        var extraction = Extraction();
        var previous = ExtractionDocument.ReadHeader(ExtractionDocument.Build(extraction, null, new DateTime(2026, 12, 1)))!;

        var replaced = ExtractionDocument.Build(extraction, null, Date, new ExtractionDocument.UpdateOf(previous));
        var text = ExtractionDocument.WithoutHeader(replaced);
        Assert.IsTrue(text.IndexOf("> Extraction of knowledge") < text.IndexOf("## Changes since 2026-12-01"), "after the data");
        Assert.IsTrue(text.IndexOf("## Changes since 2026-12-01") < text.IndexOf("The story of the CPC."), "before the body");
        StringAssert.Contains(text, "No source changed");
        Assert.IsFalse(text.Contains("Update of"), "the same note");
        Assert.IsTrue(ExtractionDocument.IsAsWritten(replaced));
        Assert.AreEqual(Date, ExtractionDocument.ReadHeader(replaced)!.Date);

        var newNote = ExtractionDocument.Build(extraction, null, Date, new ExtractionDocument.UpdateOf(previous, 864));
        StringAssert.Contains(newNote, "> Update of #864, that was changed after KNote wrote it: it was not touched.");
        Assert.IsFalse(ExtractionDocument.Build(extraction, null, Date).Contains(ExtractionDocument.ChangesHeading), "a new extraction has no changes");
    }

    [TestMethod]
    public void TheOriginal_IsFoundByItsDescription()
    {
        Assert.IsTrue(ExtractionDocument.IsOriginal(new ResourceDto { Description = ExtractionDocument.OriginalDescription("qwen", Date) }));
        Assert.IsFalse(ExtractionDocument.IsOriginal(new ResourceDto { Description = "A photo of the CPC." }));
        Assert.IsFalse(ExtractionDocument.IsOriginal(new ResourceDto()));
    }

    [TestMethod]
    public void AChangedNote_IsTheNoteItself_NotTheFragmentsOfItsDocuments_OrByItsDateInAnOldHeader()
    {
        var note = new PeriodNoteDto { NoteId = Guid.NewGuid(), NoteNumber = 753, Topic = "01 Introduccion", Text = "The book.",
            ModificationDateTime = new DateTime(2026, 11, 13), Resources = { "book.pdf: the manual" } };
        note.SourceHash = ExtractionSourceRules.Hash(note);
        var header = ExtractionDocument.ReadHeader(ExtractionDocument.Build(new ExtractionSaveDto
        {
            Request = new() { Request = "The QL" }, Model = "m", Body = "Text.",
            Prepared = new() { Concepts = { new() { Name = "QL" } }, Notes = { note } }
        }, null, new DateTime(2026, 12, 12)))!;
        Assert.AreEqual(ExtractionHeaderDto.CurrentFormat, header.Format);

        // Other concepts, other fragments of its documents: the same note.
        note.Resources.Add("Fragment of book.pdf, p. 12: the 68008");
        StringAssert.Contains(ExtractionDocument.Changes(header, new[] { note }), "No source changed");

        // The note changed: its fingerprint.
        var changed = new PeriodNoteDto { NoteId = note.NoteId, NoteNumber = 753, Topic = "01 Introduccion", Text = "The book, read again.",
            ModificationDateTime = new DateTime(2026, 12, 13), Resources = { "book.pdf: the manual" } };
        changed.SourceHash = ExtractionSourceRules.Hash(changed);
        StringAssert.Contains(ExtractionDocument.Changes(header, new[] { changed }), "- Changed since then: #753 «01 Introduccion».");

        // A header of format 1 (its fingerprints had the fragments): by the date of the note.
        header.Format = 1;
        header.Sources[0].Hash = "with fragments";
        StringAssert.Contains(ExtractionDocument.Changes(header, new[] { note }), "No source changed", "not modified since");
        StringAssert.Contains(ExtractionDocument.Changes(header, new[] { changed }), "- Changed since then: #753");

        // Without the concepts (saved before 5.2b): asked to the AI again, and it is said.
        Assert.IsFalse(ExtractionDocument.Changes(header, new[] { note }).Contains(ExtractionDocument.ConceptsAskedAgain));
        header.Concepts = null;
        StringAssert.Contains(ExtractionDocument.Changes(header, new[] { note }), ExtractionDocument.ConceptsAskedAgain);
    }
}
