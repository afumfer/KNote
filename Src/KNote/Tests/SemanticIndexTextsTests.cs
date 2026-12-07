using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// What the two apps say of the semantic index (SemanticIndexTexts) and the key of an index (RepositoryAiModelsDto.GetIndexKey).
/// </summary>
[TestClass]
public class SemanticIndexTextsTests
{
    [TestMethod]
    [DataRow(0.2, "1 s")]
    [DataRow(42, "42 s")]
    [DataRow(125, "2 min 05 s")]
    [DataRow(3725, "1 h 02 min")]
    public void Duration(double seconds, string expected)
    {
        Assert.AreEqual(expected, SemanticIndexTexts.Duration(seconds));
    }

    [TestMethod]
    public void Progress_ByPhase()
    {
        Assert.AreEqual("Queued (position 2): one index is created at a time.",
            SemanticIndexTexts.Progress(new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Queued, QueuePosition = 2 }));
        Assert.AreEqual("Rebuilding: 3 of 10 notes · about 2 min 00 s left",
            SemanticIndexTexts.Progress(new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Indexing, Rebuild = true, NotesDone = 3, NotesTotal = 10, RemainingSeconds = 120 }));
        Assert.AreEqual("Failed: No model.",
            SemanticIndexTexts.Progress(new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Failed, Message = "No model." }));
    }

    [TestMethod]
    public void RunConfirmation_SaysHowManyNotes_HowLong_AndWhetherTheModelIsPaid()
    {
        var status = new SemanticIndexStatusDto
        {
            EmbeddingModel = "text-embedding-3-small", IndexKey = "text-embedding-3-small", TotalNotes = 120, PendingNotes = 30, NotesPerMinute = 60
        };

        var update = SemanticIndexTexts.RunConfirmation(status, rebuild: false, paidModel: true);
        var rebuild = SemanticIndexTexts.RunConfirmation(status, rebuild: true, paidModel: false);

        StringAssert.Contains(update, "30 notes with the model text-embedding-3-small. It should take about 30 s.");
        StringAssert.Contains(update, "paid model");
        StringAssert.Contains(rebuild, "calculates again the meaning of 120 notes");
        Assert.IsFalse(rebuild.Contains("paid"));
    }

    [TestMethod]
    public void IndexKey_IsTheModel_WithTheDimensionsWhenAskedFor()
    {
        Assert.IsNull(new RepositoryAiModelsDto().GetIndexKey());
        Assert.AreEqual("qwen3-embedding:4b", new RepositoryAiModelsDto { EmbeddingModel = " qwen3-embedding:4b " }.GetIndexKey());
        Assert.AreEqual("qwen3-embedding:4b@1024", new RepositoryAiModelsDto { EmbeddingModel = "qwen3-embedding:4b", EmbeddingDimensions = 1024 }.GetIndexKey());
    }

    [TestMethod]
    public void TheSearchByMeaning_NeedsAnIndexWithNotes_AndTheModel()
    {
        Assert.IsFalse(SemanticIndexTexts.CanSearch(null!));
        Assert.IsFalse(SemanticIndexTexts.CanSearch(new SemanticIndexStatusDto { IndexedNotes = 0, EmbeddingModelAvailable = true }));
        Assert.IsFalse(SemanticIndexTexts.CanSearch(new SemanticIndexStatusDto { IndexedNotes = 5, EmbeddingModelAvailable = false }));
        Assert.IsTrue(SemanticIndexTexts.CanSearch(new SemanticIndexStatusDto { IndexedNotes = 5, EmbeddingModelAvailable = true }));
    }

    [TestMethod]
    public void PendingInSearch_SaysHowManyNotes()
    {
        StringAssert.StartsWith(SemanticIndexTexts.PendingInSearch(1), "1 note is not up to date");
        StringAssert.StartsWith(SemanticIndexTexts.PendingInSearch(7), "7 notes are not up to date");
    }

    // J6, T5, T14: the search asks for the quick update only for the notes it can bring up to date.
    [TestMethod]
    public void TheQuickUpdate_IsAskedFor_OnlyWithNotesItCanBringUpToDate()
    {
        Assert.IsFalse(SemanticIndexTexts.NeedsRefresh(0, 0, 0));
        Assert.IsTrue(SemanticIndexTexts.NeedsRefresh(3, 1, 1));
        Assert.IsFalse(SemanticIndexTexts.NeedsRefresh(2, 1, 1), "one waits for the full indexing, the other has no file here");
        Assert.IsFalse(SemanticIndexTexts.NeedsRefresh(2, 2, 0));
    }

    [TestMethod]
    public void TheNotice_SaysTheNotesAreBeingBroughtUpToDate()
    {
        StringAssert.Contains(SemanticIndexTexts.PendingInSearch(2, 0, 0, canRunIndex: true, beingUpdated: true),
            "They are being brought up to date in the background: «Search again» when it ends.");
        StringAssert.Contains(SemanticIndexTexts.PendingInSearch(1, 0, 0, canRunIndex: true, beingUpdated: true), "It is being brought");
        StringAssert.Contains(SemanticIndexTexts.PendingInSearch(3, 1, 0, canRunIndex: true, beingUpdated: true), "The others are being brought");
        Assert.IsFalse(SemanticIndexTexts.PendingInSearch(2, 0, 0, canRunIndex: true).Contains("background"));
    }

    [TestMethod]
    public void WithTheMaintenanceOfTheIndex_TheNoticeSaysWhoBringsThemUpToDate_WithoutTheFullIndexingNorTheAdmin()
    {
        var text = SemanticIndexTexts.PendingInSearch(5, 2, 1, canRunIndex: false, maintainedBy: "the Server");

        Assert.AreEqual("4 notes are not up to date in the semantic index: they may be missing from the results or found by their previous content. "
            + "The index maintenance (the Server) brings them up to date: search again in a few minutes. "
            + "Besides, 1 note has documents whose file is not in this installation.", text);
        StringAssert.Contains(SemanticIndexTexts.PendingInSearch(1, 0, 0, canRunIndex: true, maintainedBy: "this computer"), "brings it up to date");
        StringAssert.Contains(SemanticIndexTexts.NoteMaintained("another computer: PC-2, ana"), "(another computer: PC-2, ana)");
        StringAssert.Contains(SemanticIndexTexts.NoteNotIndexedMaintained("the Server"), "not in the semantic index yet");
        StringAssert.Contains(NoteRelevanceRules.CountText(new NoteSelectionResultDto { IndexMaintainedBy = "the Server" }),
            SemanticIndexTexts.SelectionMaintained("the Server"));
    }
}
