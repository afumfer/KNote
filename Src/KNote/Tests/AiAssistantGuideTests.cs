using KNote.Ai;
using KNote.Ai.Resources;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The guide of the AI assistant (AiAssistantGuide): its groups say what can be done now from the tools offered, the role and
/// the provider, what is missing says why, and the Markdown of the help has all of it. That every tool is in the guide is checked
/// against KNoteAiTools in ServiceTests/AiAssistantGuideToolsTests.
/// </summary>
[TestClass]
public class AiAssistantGuideTests
{
    private static readonly string[] ReadTools =
        ["search_notes", "find_notes_about", "filter_notes", "get_note_details", "get_folder_tree", "get_note_items", "lookup_glossary",
         "get_tasks", "read_document", "view_document_pages", "view_note_images", "check_repository_hygiene"];

    private static AiAssistantGuideDto Build(IEnumerable<string>? tools = null, EnumRoles? role = EnumRoles.Admin, bool webSearch = true,
        string? repository = "Work") =>
        AiAssistantGuide.Build(tools ?? AiAssistantGuide.DescribedTools, role, webSearch, repository);

    private static AiAssistantGuideGroupDto Group(AiAssistantGuideDto guide, string id) => guide.Groups.Single(g => g.Id == id);

    [TestMethod]
    public void Build_WithEverything_AllTheGroupsAreAvailable_WithExamplesAndNoLimits()
    {
        var guide = Build();

        CollectionAssert.AreEqual(
            new[] { AiAssistantGuide.Find, AiAssistantGuide.Write, AiAssistantGuide.Tasks, AiAssistantGuide.Documents,
                    AiAssistantGuide.Knowledge, AiAssistantGuide.Hygiene, AiAssistantGuide.Internet },
            guide.Groups.Select(g => g.Id).ToArray());
        foreach (var group in guide.Groups)
        {
            Assert.IsTrue(group.Available, group.Id);
            Assert.AreEqual(0, group.Limits.Count, group.Id);
            Assert.AreEqual(group.Id == AiAssistantGuide.Internet ? 1 : 2, group.Examples.Count, $"{group.Id}: every example has its tool.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(group.Title), group.Id);
            Assert.IsFalse(string.IsNullOrWhiteSpace(group.Description), group.Id);
        }
    }

    [TestMethod]
    public void Build_WithoutTheSemanticIndex_FindSaysItSearchesByWords()
    {
        var guide = Build(AiAssistantGuide.DescribedTools.Where(t => t != "find_notes_about"));

        var find = Group(guide, AiAssistantGuide.Find);
        Assert.IsTrue(find.Available);
        CollectionAssert.AreEqual(new[] { AiTexts.AiAssistantGuide_LimitSearchByMeaning }, find.Limits);
    }

    [TestMethod]
    public void Build_WithoutTheActions_WhatChangesNotesIsNotAvailable_AndSaysTheRole()
    {
        var guide = Build(ReadTools, EnumRoles.Guest);

        var needsRole = string.Format(AiTexts.AiAssistantGuide_LimitChangesNeedRole, AiActionRules.MinRole);
        Assert.IsFalse(Group(guide, AiAssistantGuide.Write).Available);
        CollectionAssert.AreEqual(new[] { needsRole }, Group(guide, AiAssistantGuide.Write).Limits);
        Assert.IsFalse(Group(guide, AiAssistantGuide.Knowledge).Available);
        CollectionAssert.AreEqual(new[] { needsRole }, Group(guide, AiAssistantGuide.Knowledge).Limits);
        Assert.AreEqual(0, Group(guide, AiAssistantGuide.Write).Examples.Count, "Nothing to try that cannot be done.");
        // The tasks can still be read, and only that is offered to try.
        Assert.IsTrue(Group(guide, AiAssistantGuide.Tasks).Available);
        CollectionAssert.AreEqual(new[] { needsRole }, Group(guide, AiAssistantGuide.Tasks).Limits);
        CollectionAssert.AreEqual(new[] { AiTexts.AiAssistantGuide_TasksExample1 }, Group(guide, AiAssistantGuide.Tasks).Examples);
        // Nothing to start: not a limit of their own when nothing changes notes.
        Assert.AreEqual(0, Group(guide, AiAssistantGuide.Documents).Limits.Count);
        Assert.IsTrue(Group(guide, AiAssistantGuide.Find).Available);
        Assert.IsTrue(Group(guide, AiAssistantGuide.Hygiene).Available);
    }

    [TestMethod]
    [DataRow(EnumRoles.Staff, true)]
    [DataRow(EnumRoles.ProjectManager, false)]
    [DataRow(EnumRoles.Admin, false)]
    public void Build_TheFoldersNeedAProjectManager(EnumRoles role, bool told)
    {
        var write = Group(Build(role: role), AiAssistantGuide.Write);

        var limit = string.Format(AiTexts.AiAssistantGuide_LimitFoldersNeedRole, EnumRoles.ProjectManager);
        Assert.IsTrue(write.Available);
        Assert.AreEqual(told, write.Limits.Contains(limit));
    }

    [TestMethod]
    public void Build_AModelWithoutImages_AndAnApplicationThatCannotStartRuns_SayIt()
    {
        var tools = AiAssistantGuide.DescribedTools
            .Except(["view_note_images", "view_document_pages", AiActionRules.ProcessDocument, AiActionRules.ExtractKnowledge]);

        var guide = Build(tools);

        var documents = Group(guide, AiAssistantGuide.Documents);
        Assert.IsTrue(documents.Available, "It still reads documents.");
        CollectionAssert.AreEqual(new[] { AiTexts.AiAssistantGuide_LimitImages, AiTexts.AiAssistantGuide_LimitDocumentRuns }, documents.Limits);
        CollectionAssert.AreEqual(new[] { AiTexts.AiAssistantGuide_DocumentsExample1 }, documents.Examples, "No translation to try.");
        var knowledge = Group(guide, AiAssistantGuide.Knowledge);
        Assert.IsTrue(knowledge.Available, "It still proposes cards.");
        CollectionAssert.AreEqual(new[] { AiTexts.AiAssistantGuide_LimitExtractions }, knowledge.Limits);
        CollectionAssert.AreEqual(new[] { AiTexts.AiAssistantGuide_KnowledgeExample2 }, knowledge.Examples, "No extraction to try.");
    }

    [TestMethod]
    public void Build_AProviderThatDoesNotSearchTheInternet_SaysIt()
    {
        var internet = Group(Build(webSearch: false), AiAssistantGuide.Internet);

        Assert.IsFalse(internet.Available);
        CollectionAssert.AreEqual(new[] { AiTexts.AiAssistantGuide_LimitInternet }, internet.Limits);
        Assert.AreEqual(0, internet.Examples.Count);
        StringAssert.Contains(internet.Description, AiWebSearchRules.ToggleText);
    }

    [TestMethod]
    public void Build_NamesTheRepository_OrSpeaksOfYourRepositoryWithoutIt()
    {
        var named = Build(repository: "Work");
        var unnamed = Build(repository: null);

        Assert.AreEqual(AiTexts.AiAssistantGuide_About, named.About);
        Assert.AreEqual(string.Format(AiTexts.AiAssistantGuide_IntroRepository, "Work"), named.Intro);
        StringAssert.Contains(named.Markdown, string.Format(AiTexts.AiAssistantGuide_OutOfReach3Repository, "Work"));
        Assert.AreEqual(AiTexts.AiAssistantGuide_Intro, unnamed.Intro);
        StringAssert.Contains(unnamed.Markdown, AiTexts.AiAssistantGuide_OutOfReach3);
        Assert.IsFalse(unnamed.Markdown.Contains("«»"), "No empty name in quotes.");
    }

    [TestMethod]
    public void Markdown_HasEveryGroupWithItsExamplesAndLimits_WhatItAsksToConfirm_AndWhatItDoesNotDo()
    {
        var guide = Build(AiAssistantGuide.DescribedTools.Where(t => t != "find_notes_about"), webSearch: false);

        StringAssert.StartsWith(guide.Markdown, AiTexts.AiAssistantGuide_About, "What the assistant is comes first; the title is the window's.");
        StringAssert.Contains(guide.Markdown, string.Format(AiTexts.AiAssistantGuide_WorksWithRepository, "Work"));
        foreach (var group in guide.Groups)
        {
            StringAssert.Contains(guide.Markdown, "## " + (group.Available ? group.Title : string.Format(AiTexts.AiAssistantGuide_NotAvailableNow, group.Title)));
            foreach (var example in group.Examples)
                StringAssert.Contains(guide.Markdown, $"- *{example}*");
            foreach (var limit in group.Limits)
                StringAssert.Contains(guide.Markdown, "> " + limit);
        }
        StringAssert.Contains(guide.Markdown, "## " + AiTexts.AiAssistantGuide_ConfirmTitle);
        StringAssert.Contains(guide.Markdown, AiTexts.AiAssistantGuide_Confirm1);
        StringAssert.Contains(guide.Markdown, "## " + AiTexts.AiAssistantGuide_OutOfReachTitle);
        StringAssert.Contains(guide.Markdown, AiTexts.AiAssistantGuide_OutOfReach1);
        StringAssert.Contains(guide.Markdown, AiTexts.AiAssistantGuide_OutOfReach6);
    }
}
