using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// AtlasJobProgress (KNote's background jobs, T.2b): the progress of the runs of KNote Atlas as the panel «Background jobs» shows it (done and
/// total, and the text of its window in one line), and why an update of the index started by KNote itself is there.
/// </summary>
[TestClass]
public class AtlasJobProgressTests
{
    [TestMethod]
    public void TheIndex_CountsItsNotes_AndSaysWhyKNoteStartedIt()
    {
        var progress = new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Indexing, NotesDone = 120, NotesTotal = 450 };

        var asked = AtlasJobProgress.Of(progress);
        var afterSummary = AtlasJobProgress.Of(progress, AtlasJobProgress.AfterNote(123));

        Assert.AreEqual((120, 450), (asked.Done, asked.Total));
        Assert.AreEqual(SemanticIndexTexts.Progress(progress), asked.Text);
        Assert.AreEqual($"For the note #123 just written · {SemanticIndexTexts.Progress(progress)}", afterSummary.Text);
        Assert.AreEqual("For the note just written", AtlasJobProgress.AfterNote(null));
    }

    [TestMethod]
    public void TheResources_CountWhatTheyProcess_OfEachKind()
    {
        var line = AtlasJobProgress.Of(new ResourceProcessingProgressDto
        {
            Phase = EnumResourceProcessingPhase.Processing, PhotosTotal = 4, PhotosDone = 4, DocumentsToReadTotal = 2, DocumentsReadDone = 1,
            PagesTotal = 10, PagesDone = 3, DocumentsTotal = 2
        });

        Assert.AreEqual((8, 18), (line.Done, line.Total));
    }

    [TestMethod]
    public void ATranslation_CountsItsPages_AndASummaryItsCalls_InOneLine()
    {
        var translation = AtlasJobProgress.Of(new DocumentProcessProgressDto
        {
            Kind = EnumDocumentProcessKind.Translate, Phase = EnumDocumentProcessPhase.Translating, FileName = "manual.pdf", Page = 41, PagesCount = 138
        });
        var summary = AtlasJobProgress.Of(new DocumentProcessProgressDto
        {
            Phase = EnumDocumentProcessPhase.Reading, FileName = "manual.pdf", CallsDone = 3, CallsTotal = 12
        });

        Assert.AreEqual((41, 138), (translation.Done, translation.Total));
        Assert.AreEqual((3, 12), (summary.Done, summary.Total));
        Assert.IsFalse(summary.Text.Contains('\n') || translation.Text.Contains('\n'), "one line in the list of the panel");
        Assert.AreEqual("a · b c", AtlasJobProgress.WithCause("a", "b\r\nc"));
    }
}
