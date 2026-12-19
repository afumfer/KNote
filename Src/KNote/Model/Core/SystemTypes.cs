using System;
using System.Collections.Generic;
using System.Linq;

namespace KNote.Model;

/// <summary>A note type or a relation type of the system, as the people see it.</summary>
/// <param name="ForPeople">People use it in their own notes (@Template, @IncludeCode...), so they can add it to a repository and choose
/// it; the others are only written by KNote.</param>
public sealed record SystemTypeInfo(string Name, string Description, bool ForPeople = false);

/// <summary>
/// The types of the system: the note types and the relation types whose name starts with '@'. That mark is reserved: people never create,
/// change or delete them, and never give a type of their own such a name. The catalog has all the ones KNote knows, with the description
/// people read (always this one, whatever the database keeps).
/// Not to be confused with KntConst.IsSystemNoteType, about the notes: the ones out of the index, the assistant, the citations... A summary
/// or a template is of a type of the system and is searched as any other note.
/// </summary>
public static class SystemTypes
{
    public const char Mark = '@';

    public const string ReservedNameMessage = "The names that start with '@' are reserved for the types of the system.";
    public const string ProtectedTypeMessage = "This type is of the system: it cannot be created, changed or deleted.";
    public const string ProtectedAttributeMessage = "The attributes of the types of the system cannot be created, changed or deleted.";
    public const string NotForPeopleMessage = "This type cannot be added: KNote creates it when it needs it.";

    public static IReadOnlyList<SystemTypeInfo> NoteTypes { get; } = new SystemTypeInfo[]
    {
        new(KntConst.TemplateTag, "Text templates to insert in other notes.", ForPeople: true),
        new(KntConst.CodeTag, "Code snippets and scripts to reuse in other notes.", ForPeople: true),
        new(KntConst.PromptTag, "Instructions to reuse with the AI assistant.", ForPeople: true),
        new(KntConst.AssistantTag, "Ready-made AI requests to run from a note.", ForPeople: true),
        new(KntConst.ChatSessionsTag, "Saved conversations with the AI assistant."),
        new(KntConst.ChatRoomTag, "Conversations of the chat room."),
        new(KntConst.SummaryTag, "Summaries written by KNote."),
        new(KntConst.TranslationTag, "Translations written by KNote."),
        new(KntConst.ExtractionTag, "Documents KNote writes with what your notes say about a subject."),
        new(KntConst.KnowledgeCardTag, "Knowledge base cards, one for each subject."),
        new(KntConst.KnowledgeCatalogTag, "The index of the knowledge base."),
        new(KntConst.ProfileTag, "What this repository is about, to guide the AI."),
        new(KntConst.GlossaryTag, "The terms of this repository and their meaning."),
        new(KntConst.TaskPromptTag, "Your own instructions for the AI tasks."),
        new(KntConst.RelevanceTag, "Your corrections to the notes chosen for the summaries."),
        new(KntConst.TestQueriesTag, "Test searches used to measure the search quality."),
        new(KntConst.SearchEvaluationTag, "Reports on the search quality.")
    };

    public static IReadOnlyList<SystemTypeInfo> TraceNoteTypes { get; } = new SystemTypeInfo[]
    {
        new(KntConst.IncludeCode, "The script of a note includes the code of the other note.", ForPeople: true),
        new(KntConst.DerivedFromTraceNoteType, "The note was written by KNote from the other note."),
        new(KntConst.MentionsTraceNoteType, "The note cites the other note. Found by KNote."),
        new(KntConst.SimilarTraceNoteType, "The two notes have similar content. Found by KNote."),
        new(KntConst.DismissedTraceNoteType, "A suggestion of KNote that you dismissed.")
    };

    /// <summary>A name people cannot give to a type of their own.</summary>
    public static bool IsReservedName(string name) => name != null && name.TrimStart().StartsWith(Mark);

    /// <summary>The type of the system with that name; null for a type of the people, also one that already started with '@'.</summary>
    public static SystemTypeInfo FindNoteType(string name) => NoteTypes.FirstOrDefault(t => t.Name == name);

    /// <inheritdoc cref="FindNoteType"/>
    public static SystemTypeInfo FindTraceNoteType(string name) => TraceNoteTypes.FirstOrDefault(t => t.Name == name);

    /// <summary>
    /// Why people cannot save a type; null if they can. A type of theirs that already started with '@' (created before the mark was
    /// reserved) can only be given another name.
    /// </summary>
    /// <param name="nameBefore">The name it has now; null for a new one.</param>
    /// <param name="find">FindNoteType or FindTraceNoteType.</param>
    public static string ReasonNotToSave(string nameBefore, string name, Func<string, SystemTypeInfo> find)
    {
        if (find(nameBefore) != null || find(name) != null)
            return ProtectedTypeMessage;
        return IsReservedName(name) ? ReservedNameMessage : null;
    }
}
