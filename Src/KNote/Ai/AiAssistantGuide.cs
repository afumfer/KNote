using System.Text;
using KNote.Ai.Resources;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Ai;

// The guide of the AI assistant (AiAssistantGuideDto): what it can do for the user, in groups with examples, what it asks to
// confirm and what it does not do. Worked out from the names of the tools of the moment (KNoteAiTools.GetToolsAsync), the role of
// the user and whether the provider searches the Internet: what is missing says why. Every tool of KNoteAiTools is in a group, and
// every tool of a group is one of them: a test fails otherwise (AiAssistantGuideToolsTests).
public static class AiAssistantGuide
{
    public const string Find = "find";
    public const string Write = "write";
    public const string Tasks = "tasks";
    public const string Documents = "documents";
    public const string Knowledge = "knowledge";
    public const string Hygiene = "hygiene";
    public const string Internet = "internet";

    private const string FindNotesAbout = "find_notes_about";
    private const string ViewNoteImages = "view_note_images";

    // The texts are read each time (the Server answers each request in its language): no text is kept here.
    private sealed record Group(string Id, string[] Tools, Func<string> Title, Func<string> Description, Example[] Examples);

    // An example is only shown with the tool it needs (null: the group's own availability is enough): the user is never offered
    // to ask for what cannot be done now.
    private sealed record Example(string Tool, Func<string> Text);

    private static readonly Group[] Catalog =
    [
        new(Find,
            ["search_notes", FindNotesAbout, "filter_notes", "get_note_details", "get_folder_tree", "get_note_items", "lookup_glossary"],
            () => AiTexts.AiAssistantGuide_FindTitle, () => AiTexts.AiAssistantGuide_FindDescription,
            [new("search_notes", () => AiTexts.AiAssistantGuide_FindExample1), new("get_note_details", () => AiTexts.AiAssistantGuide_FindExample2)]),
        new(Write,
            [AiActionRules.CreateNote, AiActionRules.CreateTask, AiActionRules.AppendToNote, AiActionRules.ReplaceNoteText,
             AiActionRules.MoveNote, AiActionRules.SetTags, AiActionRules.SetAttribute, AiActionRules.RelateNotes,
             AiActionRules.CreateFolder, AiActionRules.OpenNoteEditor, AiActionRules.AttachFile],
            () => AiTexts.AiAssistantGuide_WriteTitle, () => AiTexts.AiAssistantGuide_WriteDescription,
            [new(AiActionRules.CreateNote, () => AiTexts.AiAssistantGuide_WriteExample1), new(AiActionRules.SetTags, () => AiTexts.AiAssistantGuide_WriteExample2)]),
        new(Tasks,
            ["get_tasks", AiActionRules.AddTask, AiActionRules.AddAlarm, AiActionRules.AddEmailAlarm],
            () => AiTexts.AiAssistantGuide_TasksTitle, () => AiTexts.AiAssistantGuide_TasksDescription,
            [new("get_tasks", () => AiTexts.AiAssistantGuide_TasksExample1), new(AiActionRules.AddAlarm, () => AiTexts.AiAssistantGuide_TasksExample2)]),
        new(Documents,
            ["read_document", "view_document_pages", ViewNoteImages, AiActionRules.ProcessDocument],
            () => AiTexts.AiAssistantGuide_DocumentsTitle, () => AiTexts.AiAssistantGuide_DocumentsDescription,
            [new("read_document", () => AiTexts.AiAssistantGuide_DocumentsExample1), new(AiActionRules.ProcessDocument, () => AiTexts.AiAssistantGuide_DocumentsExample2)]),
        new(Knowledge,
            [AiActionRules.ExtractKnowledge, AiActionRules.ProposeCard],
            () => AiTexts.AiAssistantGuide_KnowledgeTitle, () => AiTexts.AiAssistantGuide_KnowledgeDescription,
            [new(AiActionRules.ExtractKnowledge, () => AiTexts.AiAssistantGuide_KnowledgeExample1), new(AiActionRules.ProposeCard, () => AiTexts.AiAssistantGuide_KnowledgeExample2)]),
        new(Hygiene,
            ["check_repository_hygiene"],
            () => AiTexts.AiAssistantGuide_HygieneTitle, () => AiTexts.AiAssistantGuide_HygieneDescription,
            [new(null, () => AiTexts.AiAssistantGuide_HygieneExample1), new(null, () => AiTexts.AiAssistantGuide_HygieneExample2)]),
        // Its tools are the provider's (AiWebSearch), only in a turn with the search turned on.
        new(Internet,
            [],
            () => AiTexts.AiAssistantGuide_InternetTitle, () => string.Format(AiTexts.AiAssistantGuide_InternetDescription, AiWebSearchRules.ToggleText),
            [new(null, () => AiTexts.AiAssistantGuide_InternetExample1)]),
    ];

    /// <summary>The tools of KNoteAiTools that the guide describes, for the test that keeps both lists the same.</summary>
    public static IEnumerable<string> DescribedTools => Catalog.SelectMany(g => g.Tools);

    /// <summary>
    /// The guide for a conversation. toolNames: the tools offered now (KNoteAiTools.GetToolsAsync); role: the user's in the repository
    /// (null if unknown); supportsWebSearch: whether the provider of the conversation can search the Internet.
    /// </summary>
    public static AiAssistantGuideDto Build(IEnumerable<string> toolNames, EnumRoles? role, bool supportsWebSearch, string repositoryName)
    {
        var tools = new HashSet<string>(toolNames ?? []);
        var guide = new AiAssistantGuideDto
        {
            RepositoryName = repositoryName,
            Title = AiTexts.AiAssistantGuide_Title,
            About = AiTexts.AiAssistantGuide_About,
            Intro = string.IsNullOrWhiteSpace(repositoryName)
                ? AiTexts.AiAssistantGuide_Intro
                : string.Format(AiTexts.AiAssistantGuide_IntroRepository, repositoryName),
            Footer = AiTexts.AiAssistantGuide_Footer,
            MoreLink = AiTexts.AiAssistantGuide_MoreLink
        };

        foreach (var group in Catalog)
        {
            var available = group.Id == Internet ? supportsWebSearch : group.Tools.Any(tools.Contains);
            guide.Groups.Add(new AiAssistantGuideGroupDto
            {
                Id = group.Id,
                Title = group.Title(),
                Description = group.Description(),
                Available = available,
                Examples = group.Examples.Where(e => available && (e.Tool == null || tools.Contains(e.Tool))).Select(e => e.Text()).ToList(),
                Limits = LimitsOf(group.Id, tools, role, supportsWebSearch).ToList()
            });
        }

        guide.Markdown = ToMarkdown(guide);
        return guide;
    }

    // What of a group cannot be done now, only what the user could change or should know: a glossary without terms or a
    // conversation without files are not a limit.
    private static IEnumerable<string> LimitsOf(string groupId, HashSet<string> tools, EnumRoles? role, bool supportsWebSearch)
    {
        // Without the actions (a role below MinRole) nothing that changes notes is offered.
        var canAct = tools.Contains(AiActionRules.CreateNote);
        switch (groupId)
        {
            case Find:
                if (!tools.Contains(FindNotesAbout))
                    yield return AiTexts.AiAssistantGuide_LimitSearchByMeaning;
                break;
            case Write:
                if (!canAct)
                    yield return string.Format(AiTexts.AiAssistantGuide_LimitChangesNeedRole, AiActionRules.MinRole);
                else if (role is EnumRoles r && r < AiActionRules.MinRoleOf(AiActionRules.CreateFolder))
                    yield return string.Format(AiTexts.AiAssistantGuide_LimitFoldersNeedRole, AiActionRules.MinRoleOf(AiActionRules.CreateFolder));
                break;
            case Tasks:
                if (!canAct)
                    yield return string.Format(AiTexts.AiAssistantGuide_LimitChangesNeedRole, AiActionRules.MinRole);
                break;
            case Documents:
                if (!tools.Contains(ViewNoteImages))
                    yield return AiTexts.AiAssistantGuide_LimitImages;
                if (canAct && !tools.Contains(AiActionRules.ProcessDocument))
                    yield return AiTexts.AiAssistantGuide_LimitDocumentRuns;
                break;
            case Knowledge:
                if (!canAct)
                    yield return string.Format(AiTexts.AiAssistantGuide_LimitChangesNeedRole, AiActionRules.MinRole);
                else if (!tools.Contains(AiActionRules.ExtractKnowledge))
                    yield return AiTexts.AiAssistantGuide_LimitExtractions;
                break;
            case Internet:
                if (!supportsWebSearch)
                    yield return AiTexts.AiAssistantGuide_LimitInternet;
                break;
        }
    }

    // The whole guide, for the help window (whose title is Title): the groups, what needs the user's answer and what is out of reach.
    private static string ToMarkdown(AiAssistantGuideDto guide)
    {
        var md = new StringBuilder();
        md.AppendLine(guide.About).AppendLine();
        md.AppendLine(string.IsNullOrWhiteSpace(guide.RepositoryName)
            ? AiTexts.AiAssistantGuide_WorksWith
            : string.Format(AiTexts.AiAssistantGuide_WorksWithRepository, guide.RepositoryName)).AppendLine();

        foreach (var group in guide.Groups)
        {
            md.Append("## ").AppendLine(group.Available ? group.Title : string.Format(AiTexts.AiAssistantGuide_NotAvailableNow, group.Title))
                .AppendLine();
            md.AppendLine(group.Description).AppendLine();
            foreach (var example in group.Examples)
                md.Append("- *").Append(example).AppendLine("*");
            md.AppendLine();
            foreach (var limit in group.Limits)
                md.Append("> ").AppendLine(limit).AppendLine();
        }

        md.Append("## ").AppendLine(AiTexts.AiAssistantGuide_ConfirmTitle).AppendLine();
        foreach (var line in new[]
                 {
                     AiTexts.AiAssistantGuide_Confirm1, AiTexts.AiAssistantGuide_Confirm2, AiTexts.AiAssistantGuide_Confirm3,
                     AiTexts.AiAssistantGuide_Confirm4
                 })
            md.Append("- ").AppendLine(line);
        md.AppendLine();

        md.Append("## ").AppendLine(AiTexts.AiAssistantGuide_OutOfReachTitle).AppendLine();
        foreach (var line in new[]
                 {
                     AiTexts.AiAssistantGuide_OutOfReach1, AiTexts.AiAssistantGuide_OutOfReach2,
                     string.IsNullOrWhiteSpace(guide.RepositoryName)
                         ? AiTexts.AiAssistantGuide_OutOfReach3
                         : string.Format(AiTexts.AiAssistantGuide_OutOfReach3Repository, guide.RepositoryName),
                     AiTexts.AiAssistantGuide_OutOfReach4, AiTexts.AiAssistantGuide_OutOfReach5, AiTexts.AiAssistantGuide_OutOfReach6
                 })
            md.Append("- ").AppendLine(line);

        return md.ToString();
    }
}
