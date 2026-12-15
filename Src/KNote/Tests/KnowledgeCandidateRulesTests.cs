using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>The candidates of the knowledge base (KNote Atlas, stage 5, 5.5a, K10): each detection and each reason to leave a subject out.</summary>
[TestClass]
public class KnowledgeCandidateRulesTests
{
    private static readonly Guid[] Folders = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();

    // Notes spread over the first folders, in turns; the topics given first.
    private static List<KnowledgeCandidateRules.Note> Notes(int count, int folders, params string[] topics) =>
        Enumerable.Range(0, count).Select(i => new KnowledgeCandidateRules.Note(Guid.NewGuid(), i + 1,
            i < topics.Length ? topics[i] : $"Note {i + 1}", Folders[i % folders], Folders[i % folders])).ToList();

    private static List<int> All(int count) => Enumerable.Range(0, count).ToList();

    private static KnowledgeCandidateRules.Found Found(string name, List<int> notes, int folders = 3,
        EnumKnowledgeCandidateSource source = EnumKnowledgeCandidateSource.Name, params string[] also) => new(name, also, source, notes, folders);

    private static string Text(string sentence) => $"We read that {sentence} and nothing more.";

    private static string[] Runs(string text) => KnowledgeNameCounter.Runs(text).ToArray();

    // a) The glossary.

    [TestMethod]
    [DataRow(8, 2, 1)]
    [DataRow(7, 2, 0)]
    [DataRow(8, 1, 0)]
    public void ATermOfTheGlossary_InEnoughNotes_OfEnoughFolders(int notes, int folders, int expected)
    {
        var term = new GlossaryTermDto { Term = "Psion", AlsoWrittenAs = ["Psion Ltd"] };

        var found = KnowledgeCandidateRules.Terms([(term, All(notes))], Notes(notes, folders, "x", "About the Psion"));

        Assert.HasCount(expected, found);
        if (expected > 0)
        {
            Assert.AreEqual(("Psion", "psion", EnumKnowledgeCandidateSource.Glossary, 2), (found[0].Name, found[0].Key, found[0].Source, found[0].Folders));
            CollectionAssert.AreEqual(new[] { 1, 7, 6, 5, 4, 3, 2, 0 }, found[0].Notes.ToArray(), "the one with it in its topic, then the last ones");
        }
    }

    // b) The names.

    [TestMethod]
    public void TheNames_AreRunsOfOneToThreeCapitalizedWords_ThatDontStartASentence()
    {
        CollectionAssert.AreEqual(new[] { "Clive Sinclair", "Cambridge" }, Runs("Yesterday we saw Clive Sinclair in Cambridge. Nobody else came."));
        CollectionAssert.AreEqual(Array.Empty<string>(), Runs("Motorola made it.\n- Intel too\n## History of the thing"), "they start a sentence, a line or a title");
        CollectionAssert.AreEqual(new[] { "MS-DOS", "Z80" }, Runs("it ran MS-DOS on a Z80"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Runs("we read Very Long Nice Title today"), "more than three words: a title");
        CollectionAssert.AreEqual(new[] { "Apple", "Commodore" }, Runs("both Apple, Commodore and others"), "a comma separates them");
    }

    [TestMethod]
    public void TheNames_WithoutEmptyWords_Dates_Capitals_CodeNorAddresses()
    {
        CollectionAssert.AreEqual(new[] { "Psion" }, Runs("dice que El Psion, en Enero o el Lunes, when The March came"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Runs("THE HISTORY OF MOTOROLA"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Runs("```\nit calls Console here\n```\nand `Console too` here, see www.Motorola.com or /docs/Intel/x"));
        CollectionAssert.AreEqual(new[] { "Motorola" }, Runs("see [the Motorola](https://site/Intel) page"));
    }

    [TestMethod]
    [DataRow(8, 3, 2, 1)]
    [DataRow(7, 3, 2, 0)]
    [DataRow(8, 2, 2, 0)]
    [DataRow(8, 3, 1, 0)]
    public void AName_InEnoughNotes_OfEnoughFolders_AndInSomeTopics(int count, int folders, int topics, int expected)
    {
        var notes = Notes(count, folders, Enumerable.Repeat("The motoróla story", topics).ToArray());
        var counter = new KnowledgeNameCounter();
        for (var i = 0; i < count; i++)
            counter.Add(i, Text(i == 0 ? "MOTOROLA won, MOTOROLA lost" : "Motorola won"));

        var found = KnowledgeCandidateRules.Names(counter, null, notes);

        Assert.HasCount(expected, found);
        if (expected > 0)
            Assert.AreEqual(("Motorola", 8), (found[0].Name, found[0].Notes.Count), "its most frequent form, each note once");
    }

    [TestMethod]
    public void AName_OfTheGlossary_IsNotANameRepeated()
    {
        var notes = Notes(9, 3, "Motorola", "Motorola");
        var counter = new KnowledgeNameCounter();
        for (var i = 0; i < notes.Count; i++)
            counter.Add(i, Text("Motorola won"));

        Assert.HasCount(1, KnowledgeCandidateRules.Names(counter, null, notes));
        Assert.IsEmpty(KnowledgeCandidateRules.Names(counter, [new GlossaryTermDto { Term = "Moto", AlsoWrittenAs = ["motorola"] }], notes));
    }

    [TestMethod]
    public void TheBranch_IsTheFolderOfTheSecondLevel_OrItself()
    {
        var (root, child, grandchild, deep) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var parents = new Dictionary<Guid, Guid?> { [root] = null, [child] = root, [grandchild] = child, [deep] = grandchild };

        Assert.AreEqual(child, KnowledgeCandidateRules.Branch(deep, parents));
        Assert.AreEqual(child, KnowledgeCandidateRules.Branch(child, parents));
        Assert.AreEqual(root, KnowledgeCandidateRules.Branch(root, parents));
        parents[root] = deep; // a loop in the data does not hang it
        Assert.AreNotEqual(Guid.Empty, KnowledgeCandidateRules.Branch(deep, parents));
    }

    // c) The groups.

    [TestMethod]
    public void AGroup_OfEnoughLinkedNotes_InEnoughFolders_NamedByItsMostLinkedNote()
    {
        var notes = Notes(12, 2, "a", "b", "The centre");
        // 0-4, a star around 2; 5-8, only four; 9 alone.
        (int, int, double)[] pairs = [(2, 0, 0.8), (1, 2, 0.75), (2, 3, 1), (4, 2, 0.9), (2, 0, 0.8), (5, 6, 0.9), (6, 7, 0.9), (7, 8, 0.9), (9, 9, 1), (4, 5, 0.74)];

        var group = KnowledgeCandidateRules.Groups(pairs, notes).Single();

        Assert.AreEqual(("The centre", EnumKnowledgeCandidateSource.Similar, 2), (group.Name, group.Source, group.Folders));
        CollectionAssert.AreEqual(new[] { 2, 0, 1, 3, 4 }, group.Notes.ToArray(), "by their links, then by number; 0.74 does not join the others");
        Assert.IsEmpty(KnowledgeCandidateRules.Groups(pairs, Notes(12, 1)), "all in one folder");
    }

    [TestMethod]
    public void AGroupTooBig_IsSplit_AskingForMoreSimilarity()
    {
        // Two chains of 25 notes joined by a weak link: 50 notes are not one subject.
        var notes = Notes(50, 2);
        var pairs = Enumerable.Range(0, 49).Select(i => (i, i + 1, i == 24 ? 0.76 : 0.9)).ToList();

        var groups = KnowledgeCandidateRules.Groups(pairs, notes);

        CollectionAssert.AreEqual(new[] { 25, 25 }, groups.Select(g => g.Notes.Count).ToArray());
        Assert.IsEmpty(KnowledgeCandidateRules.Groups(pairs.Select(p => (p.Item1, p.Item2, 1.0)), notes), "it can't be split: it is not a subject");
    }

    // What is left out, and the order.

    [TestMethod]
    public void WhatHasACard_WasDismissed_OrIsProposed_IsOut()
    {
        var notes = Notes(20, 3);
        var found = new[]
        {
            Found("Amstrad", All(8)), Found("Psion", All(9)), Found("Intel", All(10)), Found("QL", All(11), 3, EnumKnowledgeCandidateSource.Glossary, "Sinclair QL"),
            Found("Apple", All(12))
        };
        var cards = new[] { new KnowledgeCardInfoDto { Name = "AMSTRÁD" }, new KnowledgeCardInfoDto { Name = "Sinclair  QL" } };
        var dismissed = new[] { new KnowledgeDismissedItemDto { Key = "psion" } };
        var proposed = new[] { new KnowledgeCandidateDto { Key = "intel" } };

        var candidates = KnowledgeCandidateRules.Candidates(found, notes, cards, dismissed, proposed);

        Assert.AreEqual("Apple", candidates.Single().Name);
        Assert.AreEqual((12, 3, 12, KnowledgeCandidateRules.MaxSamples), (candidates[0].Notes, candidates[0].Folders, candidates[0].NoteIds.Count, candidates[0].Samples.Count));
        Assert.AreEqual((notes[0].NoteId, 1, "Note 1"), (candidates[0].Samples[0].NoteId, candidates[0].Samples[0].NoteNumber, candidates[0].Samples[0].Topic));
    }

    [TestMethod]
    [DataRow(5, false)]
    [DataRow(4, true)]
    public void WithHalfItsNotesSourcesOfACard_IsOut(int sources, bool kept)
    {
        var notes = Notes(10, 3);
        var card = new KnowledgeCardInfoDto
        {
            Name = "Other", Header = new KnowledgeCardHeaderDto { Sources = notes.Take(sources).Select(n => new ExtractionHeaderSourceDto { NoteId = n.NoteId }).ToList() }
        };

        Assert.HasCount(kept ? 1 : 0, KnowledgeCandidateRules.Candidates([Found("Apple", All(10))], notes, [card], null, null));
    }

    [TestMethod]
    public void AGroupDismissed_IsOut_WithAnotherNameToo_WhileItHasHalfItsNotes()
    {
        var notes = Notes(20, 3);
        var group = Found("First", All(6), 2, EnumKnowledgeCandidateSource.Similar);
        var dismissed = KnowledgeCandidateRules.Dismiss(null, KnowledgeCandidateRules.Candidates([group], notes, null, null, null).Single(), DateTime.Now);
        int Left(KnowledgeCandidateRules.Found found) => KnowledgeCandidateRules.Candidates([found], notes, null, dismissed.Items, null).Count;

        Assert.AreEqual(0, Left(Found("Another", [3, 4, 5, 6, 7, 8], 2, EnumKnowledgeCandidateSource.Similar)));
        Assert.AreEqual(0, Left(Found("Grown", All(20), 2, EnumKnowledgeCandidateSource.Similar)), "the whole group dismissed is in it");
        Assert.AreEqual(1, Left(Found("Another", [4, 5, 6, 7, 8, 9], 2, EnumKnowledgeCandidateSource.Similar)));
        Assert.AreEqual(1, Left(Found("A name", All(6))), "only the groups are compared by their notes");
    }

    [TestMethod]
    public void ByNotesTimesFolders_EachNameOnce_WithLimits()
    {
        var notes = Notes(60, 3);
        var names = Enumerable.Range(0, 20).Select(i => Found($"Name {i}", All(30 + i)));
        var terms = Enumerable.Range(0, 20).Select(i => Found($"Term {i}", All(8 + i), 2, EnumKnowledgeCandidateSource.Glossary));

        var candidates = KnowledgeCandidateRules.Candidates(names.Concat(terms).Append(Found("name 19", All(9))), notes, null, null, null);

        Assert.HasCount(KnowledgeCandidateRules.MaxCandidates, candidates);
        Assert.AreEqual(KnowledgeCandidateRules.MaxNames, candidates.Count(c => c.Source == EnumKnowledgeCandidateSource.Name), "they don't push out the rest");
        Assert.AreEqual("Name 19", candidates[0].Name);
        Assert.AreEqual("Term 19", candidates[KnowledgeCandidateRules.MaxNames].Name);
        Assert.AreEqual(candidates.Count, candidates.Select(c => c.Key).Distinct().Count());
    }

    [TestMethod]
    public void TheDismissed_TheLastFirst_EachOnce_AndTheOldestGo()
    {
        var full = new KnowledgeDismissedDto
        {
            Items = Enumerable.Range(0, KnowledgeCandidateRules.MaxDismissed).Select(i => new KnowledgeDismissedItemDto { Key = $"k{i}" }).ToList()
        };

        var more = KnowledgeCandidateRules.Dismiss(full, new KnowledgeCandidateDto { Key = "new", NoteIds = [Guid.NewGuid()] }, DateTime.Now);
        var again = KnowledgeCandidateRules.Dismiss(more, new KnowledgeCandidateDto { Key = "k5" }, DateTime.Now);

        Assert.AreEqual((KnowledgeCandidateRules.MaxDismissed, "new", "k998"), (more.Items.Count, more.Items[0].Key, more.Items[^1].Key));
        Assert.IsNull(more.Items[0].NoteIds, "only the ones of a group");
        Assert.AreEqual(("k5", 1), (again.Items[0].Key, again.Items.Count(i => i.Key == "k5")));
    }

    [TestMethod]
    public void TheLineOfTheJob()
    {
        Assert.IsNull(KnowledgeCandidateRules.Outcome(0));
        Assert.AreEqual("1 new candidate", KnowledgeCandidateRules.Outcome(1));
        Assert.AreEqual("2 cards written · 4 new candidates", KnowledgeMaintenanceRules.Outcome(2, 0, 0, 0, 4));
    }
}
