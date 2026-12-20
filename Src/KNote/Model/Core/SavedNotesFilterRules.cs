using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The saved filters of the notes filter panel, common to both apps: which criteria are saved (the ones of the panel), how they are kept in
/// the description of their note, when the panel has changes to save, and the texts people see.
/// </summary>
public static class SavedNotesFilterRules
{
    public const int MaxNameLength = 100;

    #region Texts of the panel

    public static string Label => KntTexts.SavedNotesFilter_SavedFilters;
    public static string NoFilters => KntTexts.SavedNotesFilter_NoSavedFilters;
    public static string Save => KntTexts.SavedNotesFilter_Save;
    public static string SaveAsNew => KntTexts.SavedNotesFilter_SaveAsNew;
    public static string Rename => KntTexts.SavedNotesFilter_Rename;
    public static string Delete => KntTexts.SavedNotesFilter_Delete;

    public static string ListHelp => KntTexts.SavedNotesFilter_YourSavedFiltersInThisRepository;
    public static string SaveHelp => KntTexts.SavedNotesFilter_SaveTheChangesInTheFilter;
    public static string SaveAsNewHelp => KntTexts.SavedNotesFilter_SaveTheCriteriaOfThisPanel;
    public static string MoreHelp => KntTexts.SavedNotesFilter_RenameOrDeleteTheFilterChosen;

    public static string NewTitle => KntTexts.SavedNotesFilter_NewSavedFilter;
    public static string NewHelp => KntTexts.SavedNotesFilter_OnlyYouSeeItInBoth;
    public static string RenameTitle => KntTexts.SavedNotesFilter_RenameFilter;

    public static string NameRequired => KntTexts.SavedNotesFilter_TheNameOfTheFilterIs;
    public static string NotFound => KntTexts.SavedNotesFilter_TheSavedFilterDoesNotExist;

    public static string NameTooLong => string.Format(KntTexts.SavedNotesFilter_TheNameOfTheFilterCan, MaxNameLength);

    public static string NameInUse(string name) => string.Format(KntTexts.SavedNotesFilter_YouAlreadyHaveAFilterCalled, name);

    public static string DeleteQuestion(string name) => string.Format(KntTexts.SavedNotesFilter_AreYouSureYouWantTo, name);

    /// <summary>The name in the list, with a mark while the panel has changes that are not saved.</summary>
    public static string ListName(string name, bool changed) => changed ? $"{name} *" : name;

    /// <summary>Why a filter just chosen was not applied; null if it has all its criteria.</summary>
    public static string MissingNotice(SavedNotesFilterDto saved) =>
        saved.MissingCriteria?.Count > 0
            ? Missing(saved.Name, string.Join(", ", saved.MissingCriteria))
            : null;

    private static string Missing(string name, string missing) =>
        string.Format(KntTexts.SavedNotesFilter_TheFilterHasNotBeenApplied, name, missing);

    /// <summary>A filter with «Talks about…» in a repository that cannot search by meaning.</summary>
    public static string MeaningNotice(string name) =>
        string.Format(KntTexts.SavedNotesFilter_TheFilterHasATextIn, name);

    #endregion

    #region Names

    public static string NormalizeName(string name) => string.Join(' ', (name ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>What is wrong with a name; null if nothing.</summary>
    public static string NameError(string name)
    {
        var normalized = NormalizeName(name);
        return normalized.Length == 0 ? NameRequired : normalized.Length > MaxNameLength ? NameTooLong : null;
    }

    /// <summary>The same, also if another of the user's filters has it already (the window of the name, before saving).</summary>
    public static string NameError(string name, IEnumerable<SavedNotesFilterDto> filters, Guid noteId) =>
        NameError(name) ?? (filters.Any(f => f.NoteId != noteId && SameName(f.Name, name)) ? NameInUse(NormalizeName(name)) : null);

    public static bool SameName(string a, string b) => string.Equals(NormalizeName(a), NormalizeName(b), StringComparison.CurrentCultureIgnoreCase);

    #endregion

    #region Criteria

    /// <summary>A copy of a filter with only the criteria of the panel (not its page, its order or what KNote adds to it).</summary>
    public static NotesFilterDto Criteria(NotesFilterDto filter) => new()
    {
        Topic = TextOrNull(filter?.Topic),
        Description = TextOrNull(filter?.Description),
        SearchInNoteTasks = filter?.SearchInNoteTasks ?? false,
        SearchInResources = filter?.SearchInResources ?? false,
        Tags = TextOrNull(filter?.Tags),
        NoteTypeId = filter?.NoteTypeId,
        FolderId = filter?.FolderId,
        IncludeChildFolders = filter?.FolderId != null && filter.IncludeChildFolders,
        ModifiedFrom = filter?.ModifiedFrom?.Date,
        ModifiedTo = filter?.ModifiedTo?.Date,
        AttributesFilter = (filter?.AttributesFilter ?? new())
            .Select(a => new AtrFilterDto { AtrId = a.AtrId, AtrName = a.AtrName, Value = a.Value }).ToList(),
        MeaningText = TextOrNull(filter?.MeaningText)?.Trim()
    };

    /// <summary>Whether two filters have the same criteria in the panel.</summary>
    public static bool SameCriteria(NotesFilterDto a, NotesFilterDto b)
    {
        static string Key(NotesFilterDto filter)
        {
            var stored = ToStored(Criteria(filter), null, null);
            // Their names are only to be read.
            foreach (var attribute in stored.Attributes ?? new())
                attribute.Name = null;
            return JsonSerializer.Serialize(stored, JsonOptions);
        }
        return Key(a) == Key(b);
    }

    /// <summary>Whether the panel has something to save in the filter chosen: other criteria, or the ones it no longer has.</summary>
    public static bool IsChanged(SavedNotesFilterDto saved, NotesFilterDto panel) =>
        saved != null && (saved.MissingCriteria?.Count > 0 || !SameCriteria(saved.Filter, panel));

    #endregion

    #region The description of its note

    /// <summary>
    /// The criteria as the description of their note: JSON in a block of code, that people can read too. The names of the folder, the note
    /// type and the attributes are only to say which one it was if it no longer exists.
    /// </summary>
    public static string Write(NotesFilterDto filter, string folderName, string noteTypeName) =>
        $"```json\r\n{JsonSerializer.Serialize(ToStored(Criteria(filter), folderName, noteTypeName), JsonOptions)}\r\n```\r\n";

    /// <summary>The criteria of the description of a note; null if they cannot be read (a person changed it).</summary>
    public static StoredNotesFilter Read(string description)
    {
        var start = description?.IndexOf('{') ?? -1;
        var end = description?.LastIndexOf('}') ?? -1;
        if (start < 0 || end < start)
            return null;
        try
        {
            return JsonSerializer.Deserialize<StoredNotesFilter>(description.AsSpan(start, end - start + 1), JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        WriteIndented = true,
        NewLine = "\r\n",
        // The accents as they are; what has a meaning in HTML and in Markdown code (<, &, `...) stays escaped.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    private static StoredNotesFilter ToStored(NotesFilterDto criteria, string folderName, string noteTypeName) => new()
    {
        Topic = criteria.Topic,
        Description = criteria.Description,
        SearchInNoteTasks = criteria.SearchInNoteTasks,
        SearchInResources = criteria.SearchInResources,
        Tags = criteria.Tags,
        NoteTypeId = criteria.NoteTypeId,
        NoteTypeName = criteria.NoteTypeId == null ? null : noteTypeName,
        FolderId = criteria.FolderId,
        FolderName = criteria.FolderId == null ? null : folderName,
        IncludeSubfolders = criteria.IncludeChildFolders,
        ModifiedFrom = ToDateOnly(criteria.ModifiedFrom),
        ModifiedTo = ToDateOnly(criteria.ModifiedTo),
        Attributes = criteria.AttributesFilter.Count == 0
            ? null
            : criteria.AttributesFilter.Select(a => new StoredAttributeFilter { AttributeId = a.AtrId, Name = a.AtrName, Value = a.Value }).ToList(),
        TalksAbout = criteria.MeaningText
    };

    private static DateOnly? ToDateOnly(DateTime? date) => date == null ? null : DateOnly.FromDateTime(date.Value);

    private static string TextOrNull(string text) => string.IsNullOrWhiteSpace(text) ? null : text;

    #endregion
}

/// <summary>The criteria of a saved filter as they are kept in its note (SavedNotesFilterRules.Write/Read).</summary>
public sealed class StoredNotesFilter
{
    public string Topic { get; set; }
    public string Description { get; set; }
    public bool SearchInNoteTasks { get; set; }
    public bool SearchInResources { get; set; }
    public string Tags { get; set; }
    public Guid? NoteTypeId { get; set; }
    public string NoteTypeName { get; set; }
    public Guid? FolderId { get; set; }
    public string FolderName { get; set; }
    public bool IncludeSubfolders { get; set; }
    public DateOnly? ModifiedFrom { get; set; }
    public DateOnly? ModifiedTo { get; set; }
    public List<StoredAttributeFilter> Attributes { get; set; }
    public string TalksAbout { get; set; }

    /// <summary>
    /// The filter for the panel. What no longer exists in the repository is left out of it and told in MissingCriteria; the folder and the
    /// attributes have the name they have now.
    /// </summary>
    /// <param name="folders">The names of the folders, by their id.</param>
    /// <param name="noteTypes">The names of the note types, by their id.</param>
    /// <param name="attributes">The names of the attributes, by their id.</param>
    public SavedNotesFilterDto ToSavedFilter(Guid noteId, string name, IReadOnlyDictionary<Guid, string> folders,
        IReadOnlyDictionary<Guid, string> noteTypes, IReadOnlyDictionary<Guid, string> attributes)
    {
        var saved = new SavedNotesFilterDto { NoteId = noteId, Name = name };
        var filter = new NotesFilterDto
        {
            Topic = Topic,
            Description = Description,
            SearchInNoteTasks = SearchInNoteTasks,
            SearchInResources = SearchInResources,
            Tags = Tags,
            ModifiedFrom = ModifiedFrom?.ToDateTime(TimeOnly.MinValue),
            ModifiedTo = ModifiedTo?.ToDateTime(TimeOnly.MinValue),
            MeaningText = TalksAbout
        };

        if (FolderId is { } folderId)
        {
            if (folders.TryGetValue(folderId, out var folderName))
            {
                filter.FolderId = folderId;
                filter.IncludeChildFolders = IncludeSubfolders;
                saved.FolderName = folderName;
            }
            else
                saved.MissingCriteria.Add(string.Format(KntTexts.SavedNotesFilter_TheFolder, FolderName));
        }

        if (NoteTypeId is { } noteTypeId)
        {
            if (noteTypes.TryGetValue(noteTypeId, out var noteTypeName))
            {
                filter.NoteTypeId = noteTypeId;
                saved.NoteTypeName = noteTypeName;
            }
            else
                saved.MissingCriteria.Add(string.Format(KntTexts.SavedNotesFilter_TheNoteType, NoteTypeName));
        }

        foreach (var attribute in Attributes ?? new())
        {
            if (attributes.TryGetValue(attribute.AttributeId, out var attributeName))
                filter.AttributesFilter.Add(new AtrFilterDto { AtrId = attribute.AttributeId, AtrName = attributeName, Value = attribute.Value });
            else
                saved.MissingCriteria.Add(string.Format(KntTexts.SavedNotesFilter_TheAttribute, attribute.Name));
        }

        saved.Filter = SavedNotesFilterRules.Criteria(filter);
        return saved;
    }
}

public sealed class StoredAttributeFilter
{
    public Guid AttributeId { get; set; }
    public string Name { get; set; }
    public string Value { get; set; }
}
