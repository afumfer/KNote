using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

/// <summary>The filters of the notes the user saved, in the session's repository.</summary>
public interface ISavedFilterWebApiService
{
    /// <summary>The user's filters, by name. Without notices: without them, the filter panel works as always.</summary>
    Task<Result<List<SavedNotesFilterDto>>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>A new one (without NoteId), its changes or, without Filter, only its name.</summary>
    Task<Result<SavedNotesFilterDto>> SaveAsync(SavedNotesFilterDto filter);

    Task<Result<bool>> DeleteAsync(Guid noteId);
}
