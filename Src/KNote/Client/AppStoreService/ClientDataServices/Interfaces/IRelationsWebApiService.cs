using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

// KNote Atlas, stage 3b (api/relations): the relations KNote suggests between the notes.
public interface IRelationsWebApiService
{
    // The group «Suggested by KNote» of a note (any user). Errors not notified: the group shows them.
    Task<Result<NoteSuggestionsDto>> GetSuggestedAsync(Guid noteId, CancellationToken cancellationToken = default);
    // A suggestion confirmed as a relation of the person, on the pair of notes (Staff).
    Task<Result<TraceNoteDto>> ConfirmAsync(RelationConfirmDto request);
    // A suggestion dismissed, the whole pair of notes (Staff).
    Task<Result<bool>> DismissAsync(RelationPairDto pair);
}
