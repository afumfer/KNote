using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// What could be tidied up in a repository (KNote Atlas, stage 6, L10-L12): the pairs from the mark of a possible duplicate, once each and
/// without the ones a person related; the folders with nothing or one note; and what the assistant is told.
/// </summary>
[TestClass]
public class HygieneRulesTests
{
    private static readonly Guid A = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = new("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = new("00000000-0000-0000-0000-00000000000c");

    private static NotePairDto Pair(Guid from, Guid to, double weight = 1) => new() { FromId = from, ToId = to, Weight = weight };

    [TestMethod]
    public void Duplicates_EachPairOnce_TheMostSimilarFirst_FromTheMark()
    {
        var pairs = HygieneRules.Duplicates([Pair(A, B, 0.95f), Pair(B, A, 0.97), Pair(A, C, 0.99), Pair(B, C, 0.949), Pair(A, A)], null!);

        CollectionAssert.AreEqual(new[] { (A, C, 0.99), (A, B, 0.97) }, pairs.Select(p => (p.FromId, p.ToId, p.Weight)).ToArray());
        Assert.HasCount(1, HygieneRules.Duplicates([Pair(A, B, 0.95f)], []), "the mark itself");
    }

    [TestMethod]
    public void Duplicates_NotTheOnesAPersonRelated_InEitherDirection() =>
        Assert.IsEmpty(HygieneRules.Duplicates([Pair(A, B)], [Pair(B, A)]));

    [TestMethod]
    public void Folders_EmptyOrWithOneNote_WithoutSubfolders_TheEmptyOnesFirst()
    {
        FolderInfoDto Folder(string name, Guid? parentId = null) => new() { FolderId = Guid.NewGuid(), Name = name, ParentId = parentId };
        var parent = Folder("Parent");
        var one = Folder("A one", parent.FolderId);
        var empty = Folder("Z empty", parent.FolderId);
        var two = Folder("Two");
        var excluded = Folder("KNote's");

        var folders = HygieneRules.AlmostEmptyFolders([parent, one, empty, two, excluded],
            new Dictionary<Guid, int> { [one.FolderId] = 1, [two.FolderId] = 2 }, new HashSet<Guid> { excluded.FolderId });

        CollectionAssert.AreEqual(new[] { "Z empty", "A one" }, folders.Select(f => f.Name).ToArray());
    }

    [TestMethod]
    public void TheLimits_AndWhatTheAssistantIsTold()
    {
        Assert.IsTrue(HygieneRules.IsShort(199));
        Assert.IsFalse(HygieneRules.IsShort(200));
        Assert.AreEqual(new DateTime(2026, 6, 18), HygieneRules.ForgottenBefore(new DateTime(2026, 12, 18)));
        StringAssert.Contains(HygieneRules.DuplicatesTitle(45, 20), "45 pairs");
        StringAssert.Contains(HygieneRules.DuplicatesTitle(45, 20), "the first 20");
        Assert.IsFalse(HygieneRules.ForgottenTitle(1, 1).Contains("the first"));
        StringAssert.Contains(HygieneRules.SuggestionsWarning(false, true), "is off");
        StringAssert.Contains(HygieneRules.SuggestionsWarning(true, false), "has not compared all the notes");
        Assert.IsNull(HygieneRules.SuggestionsWarning(true, true));
        StringAssert.Contains(HygieneRules.MissingFilesTitle(45, 20), "45 files");
        StringAssert.Contains(HygieneRules.FilesWarning(false, 0, 9), "could not be checked");
        StringAssert.Contains(HygieneRules.FilesWarning(true, 9, 9), "Not one");
        Assert.IsNull(HygieneRules.FilesWarning(true, 1, 1), "one file says nothing of the folder");
        Assert.IsNull(HygieneRules.FilesWarning(true, 8, 9));
    }
}
