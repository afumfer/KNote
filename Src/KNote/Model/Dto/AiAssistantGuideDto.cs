using System.Collections.Generic;

namespace KNote.Model.Dto;

/// <summary>
/// What the AI assistant can do for the user, what it asks to confirm and what it does not do (KNote.Ai/AiAssistantGuide), in the
/// language of the interface: the welcome of an empty conversation (Intro, the groups and their examples) and the help of both apps
/// (Markdown). It is worked out from the tools of the moment, so it says what is not available now and why.
/// </summary>
public class AiAssistantGuideDto
{
    public string RepositoryName { get; set; }

    // "What the assistant can do": the title of the help.
    public string Title { get; set; }

    // What the assistant is, first in the welcome and in the guide: a general-purpose chat with the AI models configured in KNote,
    // that also works with the notes of the repository.
    public string About { get; set; }

    // "I work with the notes of the repository «X». Try, for example:"
    public string Intro { get; set; }

    // One line under the examples: changes are proposed and the user accepts them.
    public string Footer { get; set; }

    // The link of the welcome to the whole guide: "What can it do, and what not?"
    public string MoreLink { get; set; }

    public List<AiAssistantGuideGroupDto> Groups { get; set; } = new();

    // The whole guide, for the help window of each app.
    public string Markdown { get; set; }
}

/// <summary>A kind of thing the assistant does, with examples the user can start from.</summary>
public class AiAssistantGuideGroupDto
{
    // Stable name of the group, for its icon in each app: AiAssistantGuide.Find, Write...
    public string Id { get; set; }

    public string Title { get; set; }

    public string Description { get; set; }

    // False when nothing of the group can be done now; Limits says why.
    public bool Available { get; set; }

    public List<string> Examples { get; set; } = new();

    // What of the group cannot be done now, and why (the semantic index is not ready, the model does not see images...).
    public List<string> Limits { get; set; } = new();
}
