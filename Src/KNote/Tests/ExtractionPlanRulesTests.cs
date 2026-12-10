using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The concepts of the request of an extraction (KNote Atlas, stage 5, K25): what PlanExtraction is asked, its answer read with tolerance
/// (lines, numbered or in bold, a list, a JSON array, a block of thinking), from 1 to 6 concepts without repeated ones, one concept with
/// the whole request if nothing can be read, and the variants of the glossary added by KNote.
/// </summary>
[TestClass]
public class ExtractionPlanRulesTests
{
    private const string Request = "History of the Amstrad CPC and the games we wrote for it";

    [TestMethod]
    public void TheAnswer_IsReadByItsLines()
    {
        var answer = "Concept: Amstrad CPC\nSearch: history of the Amstrad CPC; models of the CPC\nKeywords: Amstrad, CPC 464; CPC 6128\n\n" +
            "Concept: Our games\nSearch: games written for the CPC\nKeywords: Locomotive BASIC";

        var concepts = ExtractionPlanRules.Parse(answer, Request);

        Assert.HasCount(2, concepts);
        Assert.AreEqual("Amstrad CPC", concepts[0].Name);
        CollectionAssert.AreEqual(new[] { "history of the Amstrad CPC", "models of the CPC" }, concepts[0].Phrases);
        CollectionAssert.AreEqual(new[] { "Amstrad", "CPC 464", "CPC 6128" }, concepts[0].Keywords, "keywords also by commas");
        Assert.AreEqual("Our games", concepts[1].Name);
        CollectionAssert.AreEqual(new[] { "Locomotive BASIC" }, concepts[1].Keywords);
    }

    [TestMethod]
    public void TheAnswer_InBold_Numbered_InAList_OrWithThinking()
    {
        var answer = "<think>The user wants two things.</think>\n1. **Concept:** Amstrad CPC\n   - **Search:** the history of the CPC\n" +
            "   - **Keywords:** «Amstrad»; `CPC`\n2) Concept 2: Games\n- Search phrases: games for the CPC, written by us\n- Words: Roland";

        var concepts = ExtractionPlanRules.Parse(answer, Request);

        Assert.HasCount(2, concepts);
        Assert.AreEqual("Amstrad CPC", concepts[0].Name);
        CollectionAssert.AreEqual(new[] { "the history of the CPC" }, concepts[0].Phrases);
        CollectionAssert.AreEqual(new[] { "Amstrad", "CPC" }, concepts[0].Keywords);
        Assert.AreEqual("Games", concepts[1].Name);
        CollectionAssert.AreEqual(new[] { "games for the CPC, written by us" }, concepts[1].Phrases, "a phrase keeps its commas");
        CollectionAssert.AreEqual(new[] { "Roland" }, concepts[1].Keywords);
    }

    [TestMethod]
    public void TheAnswer_AsJson()
    {
        var answer = "```json\n[{\"name\": \"Amstrad CPC\", \"search\": [\"history of the CPC\"], \"keywords\": \"Amstrad, CPC\"}," +
            " {\"concept\": \"Games\", \"phrases\": \"games we wrote\"}]\n```";

        var concepts = ExtractionPlanRules.Parse(answer, Request);

        Assert.HasCount(2, concepts);
        CollectionAssert.AreEqual(new[] { "Amstrad", "CPC" }, concepts[0].Keywords);
        CollectionAssert.AreEqual(new[] { "games we wrote" }, concepts[1].Phrases);
    }

    [TestMethod]
    public void AtMostSixConcepts_WithoutRepeatedOnes_AndANameAndAPhraseAlways()
    {
        var answer = string.Join("\n", Enumerable.Range(1, 8).Select(i => $"Concept: Topic {i}\nKeywords: k{i}"))
            + "\nConcept: topic 1\nSearch: again\nSearch: x; y; z; w";

        var concepts = ExtractionPlanRules.Parse(answer, Request);

        Assert.HasCount(ExtractionPlanRules.MaxConcepts, concepts);
        Assert.AreEqual("Topic 1", concepts[0].Name);
        CollectionAssert.AreEqual(new[] { "Topic 1" }, concepts[0].Phrases, "without phrases, its name is searched by meaning");

        var phrasesOnly = ExtractionPlanRules.Parse("Search: the games of the CPC", Request);
        Assert.AreEqual("the games of the CPC", phrasesOnly.Single().Name, "without a name, its first phrase");

        var many = ExtractionPlanRules.Parse("Concept: A\nSearch: a; b; c; d\nKeywords: 1; 2; 3; 4; 5; 6; 2", Request).Single();
        Assert.HasCount(ExtractionPlanRules.MaxPhrases, many.Phrases);
        Assert.HasCount(ExtractionPlanRules.MaxKeywords, many.Keywords);
    }

    [TestMethod]
    public void NothingReadable_IsOneConcept_WithTheWholeRequest()
    {
        foreach (var answer in new[] { null, "", "I can't help with that.", "[not json" })
        {
            var concept = ExtractionPlanRules.Parse(answer, Request).Single();
            Assert.AreEqual(Request, concept.Name);
            CollectionAssert.AreEqual(new[] { Request }, concept.Phrases);
            Assert.IsEmpty(concept.Keywords);
        }
        Assert.AreEqual(ExtractionPlanRules.MaxNameLength, ExtractionPlanRules.Fallback(new string('a', 300)).Name.Length);
    }

    [TestMethod]
    public void TheGlossary_AddsItsVariants_ToTheConceptsThatNameIt()
    {
        var terms = new List<GlossaryTermDto>
        {
            new() { Row = 1, Term = "CPC", Meaning = "Amstrad CPC", AlsoWrittenAs = new() { "Amstrad CPC", "CPC464" } },
            new() { Row = 2, Term = "QL", Meaning = "Sinclair QL" }
        };
        var concepts = new List<ExtractionConceptDto>
        {
            new() { Name = "Games", Phrases = { "games for the cpc" }, Keywords = { "amstrad cpc" } },
            new() { Name = "Spectrum", Phrases = { "the ZX Spectrum" } }
        };

        var widened = ExtractionPlanRules.WithGlossary(concepts, terms);

        CollectionAssert.AreEqual(new[] { "amstrad cpc", "CPC", "CPC464" }, widened[0].Keywords, "without repeating one written otherwise");
        Assert.IsEmpty(widened[1].Keywords);
        Assert.IsEmpty(concepts[0].Keywords.Except(new[] { "amstrad cpc" }), "the concepts given do not change");
    }

    [TestMethod]
    public void ThePrompt_HasTheRequest_AndTheTermsOfTheGlossary()
    {
        var prompt = ExtractionPlanRules.Prompt(Request, new List<GlossaryTermDto> { new() { Term = "CPC", Meaning = "Amstrad CPC", AlsoWrittenAs = new() { "CPC464" } } });

        StringAssert.Contains(prompt, Request);
        StringAssert.Contains(prompt, "- CPC: Amstrad CPC (also written as CPC464)");
        StringAssert.Contains(prompt, "Concept: name");
        Assert.IsFalse(ExtractionPlanRules.Prompt(Request, new List<GlossaryTermDto>()).Contains("glossary"));
    }

    [TestMethod]
    public void TheRequest_IsRequired_AndNotTooLong()
    {
        Assert.IsNotNull(ExtractionPlanRules.RequestError(" a "));
        Assert.IsNotNull(ExtractionPlanRules.RequestError(new string('a', ExtractionPlanRules.MaxRequestLength + 1)));
        Assert.IsNull(ExtractionPlanRules.RequestError(Request));
    }
}
