using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The notes of an extraction (KNote Atlas, stage 5, K26, K27): the score by meaning, by words and both; one level out, by the factor of
/// each way; a note found several ways, its best one (a search before one level out) with a bonus for each other concept; at most 60
/// read, the selection deciding (out, never) or the choice of «Review sources…» (also an out one); the concepts without sources; why each
/// one is a source, with the repository's mark.
/// </summary>
[TestClass]
public class ExtractionSourceRulesTests
{
    private static readonly Guid A = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = new("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = new("00000000-0000-0000-0000-00000000000c");

    [TestMethod]
    public void TheScore_ByMeaning_ByWords_AndBoth()
    {
        Assert.AreEqual(0.71, ExtractionSourceRules.DirectScore(0.71f, false), 0.001);
        Assert.AreEqual(ExtractionSourceRules.KeywordsScore, ExtractionSourceRules.DirectScore(null, true));
        Assert.AreEqual(0.6, ExtractionSourceRules.DirectScore(0.46f, true), 0.001, "the best, and the bonus of both");
        Assert.AreEqual(0.36, ExtractionSourceRules.WidenedScore(0.6, EnumExtractionReason.Relation), 0.001);
        Assert.AreEqual(0.3, ExtractionSourceRules.WidenedScore(0.6, EnumExtractionReason.Suggested), 0.001);
    }

    // 6.2: the search of always finds a keyword anywhere in a word; the extraction keeps a note only if it has the whole words (or plurals).
    [TestMethod]
    [DataRow("Diseñó un dirigible con armadura", "dirigible", true)]
    [DataRow("Dos DIRIGIBLES", "dirigible", true)]
    [DataRow("Los zepelines alemanes", "zepelín", true)]
    [DataRow("Entrada y salida redirigible", "dirigible", false)]
    [DataRow("Sinclair issued an apology to buyers", "Apolo", false)]
    [DataRow("El <b>Programa Apolo</b> de la NASA", "apolo", true)]
    [DataRow("Las misiones Apolo.", "apolo", true)]
    [DataRow("La revolución francesa", "Revolucion Francesa", true)]
    [DataRow("La Revolución\r\n  francesa", "revolución francesa", true)]
    [DataRow("Una revolución en la escena QL francesa", "revolución francesa", false)]
    [DataRow("Within games like Lunar", "luna", false)]
    [DataRow("El tema Luna de Windows XP", "luna", true)]
    [DataRow("", "luna", false)]
    [DataRow("La luna", " \"!\" ", false)]
    public void AKeyword_IsInTheText_AsWholeWords(string text, string keyword, bool expected) =>
        Assert.AreEqual(expected, ExtractionSourceRules.HasTheWords(text, keyword));

    [TestMethod]
    [DataRow("Apolo", "Apolo")]
    [DataRow("  revolución   francesa ", "\"revolución francesa\"")]
    [DataRow("\"misión lunar\"", "\"misión lunar\"")]
    [DataRow("!Apolo", "Apolo")]
    [DataRow(" \" ", null)]
    public void AKeyword_OfSeveralWords_IsSearchedAsAPhrase(string keyword, string? expected) =>
        Assert.AreEqual(expected, ExtractionSourceRules.KeywordSearch(keyword));

    [TestMethod]
    public void AConcept_JoinsItsSearches_AtMost30OfEach()
    {
        var byMeaning = Enumerable.Range(1, 40).Select(i => (Guid.NewGuid(), 0.9f - i * 0.01f)).Append((A, 0.5f)).ToList();
        var byWords = new List<(Guid, string)> { (A, "CPC"), (B, "Amstrad") };

        var found = ExtractionSourceRules.OfConcept("Amstrad", byMeaning, byWords);

        Assert.HasCount(ExtractionSourceRules.MaxPerSearch + 2, found, "30 by meaning (A is the 41st) and 2 by words");
        var a = found.Single(f => f.NoteId == A);
        Assert.AreEqual((EnumExtractionReason.Keywords, "CPC", ExtractionSourceRules.KeywordsScore), (a.Reason, a.Keyword, a.Score));
        Assert.IsTrue(found.Take(30).All(f => f.Reason == EnumExtractionReason.Meaning), "the best first");
        Assert.HasCount(ExtractionSourceRules.MaxWidenedFrom, ExtractionSourceRules.WidenFrom(found));
    }

    [TestMethod]
    public void ANoteFoundSeveralWays_KeepsItsBestWay_TheSearchesFirst()
    {
        var found = new List<ExtractionSourceRules.Found>
        {
            new(A, "Games", EnumExtractionReason.Relation, 0.9, FromNoteId: B),
            new(A, "Amstrad", EnumExtractionReason.Meaning, 0.5, 0.5f),
            new(A, "Games", EnumExtractionReason.Keywords, 0.5, Keyword: "Roland"),
            new(A, "People", EnumExtractionReason.Meaning, 0.48, 0.48f),
            new(B, "Amstrad", EnumExtractionReason.Meaning, 0.8, 0.8f),
            new(C, "Amstrad", EnumExtractionReason.Cited, 0.48, FromNoteId: B)
        };

        var merged = ExtractionSourceRules.Merge(found, new Dictionary<Guid, int> { [A] = 3, [B] = 2, [C] = 1 });

        CollectionAssert.AreEqual(new[] { B, A, C }, merged.Select(f => f.NoteId).ToList());
        var a = merged[1];
        Assert.AreEqual(("Amstrad", EnumExtractionReason.Meaning), (a.Concept, a.Reason), "a search before a relation, the first concept by name in a tie");
        Assert.AreEqual(0.5 + 2 * ExtractionSourceRules.ConceptBonus, a.Score, 0.001, "found by the searches of two other concepts");
        Assert.IsFalse(merged[2].IsDirect);
    }

    [TestMethod]
    public void AtMost60AreRead_TheOutOnesNever_UnlessChosen()
    {
        var sources = Enumerable.Range(1, 70).Select(i => new ExtractionSourceDto
        {
            NoteId = Guid.NewGuid(), NoteNumber = i, Concept = i <= 3 ? "Games" : "Amstrad",
            Decision = i == 2 ? EnumSelectionDecision.Out : i == 3 ? EnumSelectionDecision.Doubtful : EnumSelectionDecision.In
        }).ToList();

        var overTheLimit = ExtractionSourceRules.Include(sources, null);

        Assert.AreEqual(9, overTheLimit, "69 wanted, 60 read");
        Assert.IsFalse(sources[1].Included, "out");
        Assert.IsTrue(sources[2].Included, "a doubtful one is read, as in the summaries");
        Assert.AreEqual(60, sources.Count(s => s.Included));

        var chosen = new HashSet<Guid> { sources[1].NoteId, sources[69].NoteId };
        Assert.AreEqual(0, ExtractionSourceRules.Include(sources, chosen));
        CollectionAssert.AreEqual(chosen.ToList(), sources.Where(s => s.Included).Select(s => s.NoteId).ToList(), "the person decides");

        var concepts = new[] { new ExtractionConceptDto { Name = "Games" }, new ExtractionConceptDto { Name = "Amstrad" }, new ExtractionConceptDto { Name = "People" } };
        CollectionAssert.AreEqual(new[] { "People" }, ExtractionSourceRules.WithoutSources(concepts, sources));
    }

    [TestMethod]
    public void WhyANoteIsASource_WithTheMarkOfTheRepository()
    {
        Assert.AreEqual("meaning 0.71", ExtractionSourceRules.ReasonText(new() { Reason = EnumExtractionReason.Meaning, Similarity = 0.7149f }));
        Assert.AreEqual("meaning 0.50 and keywords «CPC»",
            ExtractionSourceRules.ReasonText(new() { Reason = EnumExtractionReason.Meaning, Similarity = 0.5f, Keyword = "CPC" }));
        Assert.AreEqual("keywords «CPC 464»", ExtractionSourceRules.ReasonText(new() { Reason = EnumExtractionReason.Keywords, Keyword = "CPC 464" }));
        Assert.AreEqual("cited by KN#12", ExtractionSourceRules.ReasonText(new() { Reason = EnumExtractionReason.Cited, FromNoteNumber = 12 }, "KN#"));
        Assert.AreEqual("related to #12", ExtractionSourceRules.ReasonText(new() { Reason = EnumExtractionReason.Relation, FromNoteNumber = 12 }));
        Assert.AreEqual("similar to #40", ExtractionSourceRules.ReasonText(new()
        {
            Reason = EnumExtractionReason.Suggested, FromNoteNumber = 40, RelationType = KntConst.SimilarTraceNoteType
        }));
        Assert.AreEqual("mentions or is mentioned by #40", ExtractionSourceRules.ReasonText(new()
        {
            Reason = EnumExtractionReason.Suggested, FromNoteNumber = 40, RelationType = KntConst.MentionsTraceNoteType
        }));
    }

    [TestMethod]
    public void TheFingerprint_OfANoteRead_ChangesWithItsTasksAndResources()
    {
        var note = new PeriodNoteDto { Topic = "Games", Text = "Roland in the caves.", Tasks = { "Port it" } };
        var hash = ExtractionSourceRules.Hash(note);

        Assert.AreEqual(hash, ExtractionSourceRules.Hash(new PeriodNoteDto { Topic = " Games ", Text = "Roland in the caves.", Tasks = { "Port it" } }));
        note.Tasks[0] = "Port it to the PCW";
        Assert.AreNotEqual(hash, ExtractionSourceRules.Hash(note));
        Assert.AreEqual("Fragment of manual.pdf, p. 3: text", ExtractionSourceRules.FragmentText("manual.pdf", 3, " text "));
        StringAssert.EndsWith(ExtractionSourceRules.FragmentText("a.txt", null, new string('x', 2000)), "x…");
    }
}
