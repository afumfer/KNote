using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>A note type or a relation type of the system, as the people see it.</summary>
/// <param name="DescriptionKey">Its description, in KntTexts.</param>
/// <param name="ForPeople">People use it in their own notes (@Template, @IncludeCode...), so they can add it to a repository and choose
/// it; the others are only written by KNote.</param>
public sealed record SystemTypeInfo(string Name, string DescriptionKey, bool ForPeople = false)
{
    public string Description => KntTexts.ResourceManager.GetString(DescriptionKey);

    /// <summary>In English: the one the database keeps, which people never read.</summary>
    public string StoredDescription => KntTexts.ResourceManager.GetString(DescriptionKey, CultureInfo.InvariantCulture);
}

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

    public static string ReservedNameMessage => KntTexts.SystemTypes_ReservedName;
    public static string ProtectedTypeMessage => KntTexts.SystemTypes_ProtectedType;
    public static string ProtectedAttributeMessage => KntTexts.SystemTypes_ProtectedAttribute;
    public static string NotForPeopleMessage => KntTexts.SystemTypes_NotForPeople;

    public static IReadOnlyList<SystemTypeInfo> NoteTypes { get; } = new SystemTypeInfo[]
    {
        new(KntConst.TemplateTag, nameof(KntTexts.SystemTypes_Template), ForPeople: true),
        new(KntConst.CodeTag, nameof(KntTexts.SystemTypes_Code), ForPeople: true),
        new(KntConst.PromptTag, nameof(KntTexts.SystemTypes_Prompt), ForPeople: true),
        new(KntConst.AssistantTag, nameof(KntTexts.SystemTypes_Assistant), ForPeople: true),
        new(KntConst.ChatSessionsTag, nameof(KntTexts.SystemTypes_ChatSessions)),
        new(KntConst.ChatRoomTag, nameof(KntTexts.SystemTypes_ChatRoom)),
        new(KntConst.SavedFilterTag, nameof(KntTexts.SystemTypes_SavedFilter)),
        new(KntConst.SummaryTag, nameof(KntTexts.SystemTypes_Summary)),
        new(KntConst.TranslationTag, nameof(KntTexts.SystemTypes_Translation)),
        new(KntConst.ExtractionTag, nameof(KntTexts.SystemTypes_Extraction)),
        new(KntConst.KnowledgeCardTag, nameof(KntTexts.SystemTypes_KnowledgeCard)),
        new(KntConst.KnowledgeCatalogTag, nameof(KntTexts.SystemTypes_KnowledgeCatalog)),
        new(KntConst.ProfileTag, nameof(KntTexts.SystemTypes_Profile)),
        new(KntConst.GlossaryTag, nameof(KntTexts.SystemTypes_Glossary)),
        new(KntConst.TaskPromptTag, nameof(KntTexts.SystemTypes_TaskPrompt)),
        new(KntConst.RelevanceTag, nameof(KntTexts.SystemTypes_Relevance)),
        new(KntConst.TestQueriesTag, nameof(KntTexts.SystemTypes_TestQueries)),
        new(KntConst.SearchEvaluationTag, nameof(KntTexts.SystemTypes_SearchEvaluation))
    };

    public static IReadOnlyList<SystemTypeInfo> TraceNoteTypes { get; } = new SystemTypeInfo[]
    {
        new(KntConst.IncludeCode, nameof(KntTexts.SystemTypes_IncludeCode), ForPeople: true),
        new(KntConst.DerivedFromTraceNoteType, nameof(KntTexts.SystemTypes_DerivedFrom)),
        new(KntConst.MentionsTraceNoteType, nameof(KntTexts.SystemTypes_Mentions)),
        new(KntConst.SimilarTraceNoteType, nameof(KntTexts.SystemTypes_Similar)),
        new(KntConst.DismissedTraceNoteType, nameof(KntTexts.SystemTypes_Dismissed))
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
    public static string ShowNoteTypes => KntTexts.SystemTypes_ShowNoteTypes;
    public static string ShowTraceNoteTypes => KntTexts.SystemTypes_ShowTraceNoteTypes;
    public static string ShowAttributes => KntTexts.SystemTypes_ShowAttributes;
    public static string AddToRepository => KntTexts.SystemTypes_AddToRepository;
    public static string InRepositoryColumn => KntTexts.SystemTypes_InRepository;
    public static string TypesHelp => KntTexts.SystemTypes_Help;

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
        IsReservedName(name) ? string.Format(KntTexts.SystemTypes_RenameIt, description).TrimEnd() : description;

    #endregion
}
