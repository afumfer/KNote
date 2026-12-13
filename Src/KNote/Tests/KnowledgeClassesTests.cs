using KNote.Model.Core;

namespace KNote.Tests;

/// <summary>
/// The classes of the cards (KNote Atlas, stage 5, K1): read from the profile's section, compared without case or accents, the ones KNote
/// adds to the list of the attribute (never removing one) and as the profile writes them; and the values of a Tags Value.
/// </summary>
[TestClass]
public class KnowledgeClassesTests
{
    private const string Profile = """
        # Profile

        ## Purpose

        Retro computers, Not a class.

        ## Knowledge base classes

        <!-- One per line, or several separated by commas. -->
        - Computers
        - Manufacturers, Software houses
        * **People**
        computers
        1. Magazines

        ## Glossary

        - Spectrum
        """;

    [TestMethod]
    public void FromProfile_TheSectionOnly_EachOnce_InItsOrder()
    {
        CollectionAssert.AreEqual(new[] { "Computers", "Manufacturers", "Software houses", "People", "Magazines" },
            KnowledgeClasses.FromProfile(Profile));
    }

    [TestMethod]
    public void FromProfile_WithoutTheSection_None()
    {
        Assert.IsEmpty(KnowledgeClasses.FromProfile("# Profile\n\n## Purpose\n\nComputers"));
        Assert.IsEmpty(KnowledgeClasses.FromProfile(null!));
    }

    [TestMethod]
    public void FromProfile_TheHeadingWithoutCaseOrAccents_AndAtAnyLevel()
    {
        CollectionAssert.AreEqual(new[] { "Événements" }, KnowledgeClasses.FromProfile("### KNOWLEDGE BASE CLASSES:\r\nÉvénements\r\n"));
    }

    [TestMethod]
    public void Missing_OnlyTheOnesNotListed_WithoutCaseOrAccents()
    {
        CollectionAssert.AreEqual(new[] { "People" },
            KnowledgeClasses.Missing(new[] { "Computers", "People", "Éditeurs" }, new[] { "computers", "Editeurs", "Removed from the profile" }));
    }

    [TestMethod]
    public void AsInProfile_TheProfilesWayOfWritingWins_TheOthersAsWritten_EachOnce()
    {
        CollectionAssert.AreEqual(new[] { "Computers", "Board games", "People" },
            KnowledgeClasses.AsInProfile(new[] { "computers", " Board  games ", "COMPUTERS", "", "people" }, new[] { "Computers", "People" }));
    }

    [TestMethod]
    public void Clean_WithoutCommas_InOneLine_Cut()
    {
        Assert.AreEqual("Home computers", KnowledgeClasses.Clean(" Home,\ncomputers "));
        Assert.AreEqual(KnowledgeClasses.MaxLength, KnowledgeClasses.Clean(new string('x', 200)).Length);
    }

    [TestMethod]
    public void TagsValue_SplitJoinAndContains_ByTheWholeValue()
    {
        CollectionAssert.AreEqual(new[] { "A", "B c" }, TagsValueRules.Split(" A ,B c,, A"));
        Assert.AreEqual("A, B", TagsValueRules.Join(new[] { "A", " ", "B", "A" }));
        Assert.IsTrue(TagsValueRules.Contains("Home computers, Computers", "Computers"));
        Assert.IsFalse(TagsValueRules.Contains("Home computers", "Computers"));
        Assert.IsFalse(TagsValueRules.Contains("A", ""));
    }

    [TestMethod]
    public void TagsValue_LikePatterns_TheFirstTheMiddleAndTheLast_NoneWithAWildcard()
    {
        Assert.AreEqual(("Computers,%", "%, Computers,%", "%, Computers"), TagsValueRules.LikePatterns(" Computers "));
        Assert.AreEqual(((string)null!, (string)null!, (string)null!), TagsValueRules.LikePatterns("50%"));
        Assert.AreEqual(((string)null!, (string)null!, (string)null!), TagsValueRules.LikePatterns("a_b"));
        Assert.AreEqual(((string)null!, (string)null!, (string)null!), TagsValueRules.LikePatterns(""));
    }
}
