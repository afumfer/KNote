using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Service.Interfaces;

/// <summary>
/// The filters of the notes the current user (IKntService.UserIdentityName) saved to use them again, persisted as notes: one note of the
/// NoteType KntConst.SavedFilterTag per filter, in the folder KntConst.SavedFiltersFolderName, with its criteria in the description
/// (SavedNotesFilterRules) and a NoteTask that links it to its user. The note type and the folder are created with the first filter saved.
/// </summary>
public interface IKntSavedFilterService
{
    /// <summary>The user's filters, by name.</summary>
    Task<Result<List<SavedNotesFilterDto>>> GetAllAsync();

    /// <summary>
    /// Creates a filter (NoteId == Guid.Empty) or updates it; without Filter, only its name. A user can't have two with the same name.
    /// Returns it as saved.
    /// </summary>
    Task<Result<SavedNotesFilterDto>> SaveAsync(SavedNotesFilterDto filter);

    Task<Result> DeleteAsync(Guid noteId);
}
