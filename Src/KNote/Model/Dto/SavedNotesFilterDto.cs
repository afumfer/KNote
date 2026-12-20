using System;
using System.Collections.Generic;

namespace KNote.Model.Dto;

/// <summary>A filter of the notes a user saved with a name (IKntSavedFilterService): only its user sees it in the filter panel.</summary>
public class SavedNotesFilterDto
{
    /// <summary>The note that keeps it; Guid.Empty for a new one.</summary>
    public Guid NoteId { get; set; }

    public string Name { get; set; }

    /// <summary>Its criteria (the ones of the panel, SavedNotesFilterRules.Criteria). To save one, null: only the name changes.</summary>
    public NotesFilterDto Filter { get; set; }

    /// <summary>The name, now, of the folder of the filter.</summary>
    public string FolderName { get; set; }

    /// <summary>The name, now, of its note type.</summary>
    public string NoteTypeName { get; set; }

    /// <summary>
    /// The criteria it was saved with whose folder, note type or attribute no longer exists, to tell the user (e.g. «the folder Invoices»).
    /// They are not in Filter, so it would give more notes: the panel does not apply it by itself.
    /// </summary>
    public List<string> MissingCriteria { get; set; } = new();
}
