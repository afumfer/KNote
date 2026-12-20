using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;

namespace KNote.Model;

/// <summary>A note type or a relation type of the system, as the people see it.</summary>
/// <param name="ForPeople">People use it in their own notes (@Template, @IncludeCode...), so they can add it to a repository and choose
/// it; the others are only written by KNote.</param>
public sealed record SystemTypeInfo(string Name, string Description, bool ForPeople = false);

/// <summary>A type of the system in the list of a repository: one it has, or one people can add to it (InRepository false).</summary>
public sealed record SystemTypeRow(string Name, string Description, bool InRepository)
{
    public bool CanAdd => !InRepository;
}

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
        new(KntConst.SavedFilterTag, "Filters of the notes saved by their users."),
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

    #region The lists of the two apps

    // Texts of the part of the types of the system, under the list of the people's.
    public const string ShowTypes = "Show system types";
    public const string ShowAttributes = "Show the attributes of the system types";
    public const string AddToRepository = "Add to this repository";
    public const string InRepositoryColumn = "In this repository";
    public const string TypesHelp = "KNote uses these types, so they cannot be changed. You can add the ones for your own notes.";

    /// <summary>The types people manage: all but the ones of the catalog.</summary>
    public static List<NoteTypeDto> OfPeople(IEnumerable<NoteTypeDto> types) => types.Where(t => FindNoteType(t.Name) == null).ToList();

    /// <inheritdoc cref="OfPeople(IEnumerable{NoteTypeDto})"/>
    public static List<TraceNoteTypeDto> OfPeople(IEnumerable<TraceNoteTypeDto> types) => types.Where(t => FindTraceNoteType(t.Name) == null).ToList();

    /// <summary>All of them, the ones of the system at the end (the filters).</summary>
    public static List<NoteTypeDto> PeopleFirst(IEnumerable<NoteTypeDto> types) => types.OrderBy(t => FindNoteType(t.Name) != null).ToList();

    /// <summary>
    /// The types people choose for a note: theirs and, at the end, the ones of the system for them (@Template...); the one it has now is
    /// always there.
    /// </summary>
    public static List<NoteTypeDto> Offered(IEnumerable<NoteTypeDto> types, Guid? currentId = null) =>
        PeopleFirst(types.Where(t => FindNoteType(t.Name) is null or { ForPeople: true } || t.NoteTypeId == currentId));

    /// <summary>As Offered of the note types, for the relations (@IncludeCode at the end).</summary>
    public static List<TraceNoteTypeDto> Offered(IEnumerable<TraceNoteTypeDto> types, Guid? currentId = null) =>
        types.Where(t => FindTraceNoteType(t.Name) is null or { ForPeople: true } || t.TraceNoteTypeId == currentId)
            .OrderBy(t => FindTraceNoteType(t.Name) != null).ToList();

    /// <summary>The types of the system of a repository, in the order of the catalog, with the ones people can add to it.</summary>
    public static List<SystemTypeRow> Rows(IEnumerable<NoteTypeDto> types) => Rows(NoteTypes, types.Select(t => t.Name));

    /// <inheritdoc cref="Rows(IEnumerable{NoteTypeDto})"/>
    public static List<SystemTypeRow> Rows(IEnumerable<TraceNoteTypeDto> types) => Rows(TraceNoteTypes, types.Select(t => t.Name));

    private static List<SystemTypeRow> Rows(IReadOnlyList<SystemTypeInfo> catalog, IEnumerable<string> names)
    {
        var existing = names.ToHashSet();
        return catalog.Where(t => t.ForPeople || existing.Contains(t.Name))
            .Select(t => new SystemTypeRow(t.Name, t.Description, existing.Contains(t.Name))).ToList();
    }

    /// <summary>The description of a type of the people in their list: one whose name is now reserved says what to do with it.</summary>
    public static string ListDescription(string name, string description) =>
        IsReservedName(name) ? $"Reserved name: rename it without '@'. {description}".TrimEnd() : description;

    #endregion
}
