using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Repository;

/// <summary>
/// The history of the notes and of the structure of the repository (KLogs, schema revision 11): one row per change, or per
/// session of changes (H5), with, if the change touched a note's own data, how the note was before (PreviousContent, the
/// version). The rows are written with the change, in its transaction, by the methods that make it (KLogWriteDto, see
/// IKntNoteRepository). PreviousContent is not in the EF model: only GetPreviousContentAsync reads it, never the lists.
/// </summary>
public interface IKntHistoryRepository : IDisposable
{
    /// <summary>The latest row of an entity (the last change: LastDateTime), without its version, or null.</summary>
    Task<Result<KLogDto>> GetLastAsync(string entityName, Guid entityId);

    /// <summary>The rows of an entity whose last change is since a time (a day of a background job), the newest first, without their versions.</summary>
    Task<Result<List<KLogDto>>> GetRowsSinceAsync(string entityName, Guid entityId, DateTime since);

    /// <summary>The rows of an entity, the newest first, without their versions.</summary>
    Task<Result<List<KLogDto>>> GetEntityHistoryAsync(string entityName, Guid entityId);

    /// <summary>The version a row keeps (JSON), or null if it has none.</summary>
    Task<Result<string>> GetPreviousContentAsync(Guid klogId);

    /// <summary>Empties the version of these rows (the retention): the rows stay.</summary>
    Task<Result> ClearPreviousContentAsync(List<Guid> klogIds);

    /// <summary>
    /// The entities deleted before a moment (their latest row is Deleted, older than it) that still keep some version: the trash
    /// to empty (H8).
    /// </summary>
    Task<Result<List<Guid>>> GetDeletedWithContentAsync(string entityName, DateTime deletedBefore);

    /// <summary>
    /// The entities with some version (a copy) of a row older than a moment: the ones whose versions the retention could empty (the
    /// daily purge of the history, C1, HistoryRules.CopiesToEmpty).
    /// </summary>
    Task<Result<List<Guid>>> GetEntitiesWithContentBeforeAsync(string entityName, DateTime before);

    /// <summary>
    /// The row Deleted of each entity whose latest row is its deletion and still keeps its last version (it can be recovered: the
    /// deleted notes, H24), the newest first, without the versions.
    /// </summary>
    Task<Result<List<KLogDto>>> GetDeletedAsync(string entityName);

    /// <summary>
    /// «Repository changes» (H28): a page of the rows whose last change (LastDateTime) is in [from, toExclusive), the newest first,
    /// without the versions, of these entities (null or empty: all), an action, a user and an origin (null: any); and how many.
    /// </summary>
    Task<Result<KLogPageDto>> GetChangesAsync(DateTime from, DateTime toExclusive, IReadOnlyCollection<string> entityNames,
        string actionType, string userName, string origin, int skip, int take);

    /// <summary>
    /// The rows of the notes whose session overlaps [from, toExclusive) (it began before its end and its last change is not before its
    /// start; toExclusive null: no end), the oldest first, without the versions: the notes changed in a period, also the ones changed
    /// again later (the period summary with the history, KNote Atlas 3a.3, A10).
    /// </summary>
    Task<Result<List<KLogDto>>> GetNotesChangedBetweenAsync(DateTime from, DateTime? toExclusive);

    /// <summary>The users of the rows of a period (of these entities; null or empty: all), in alphabetical order.</summary>
    Task<Result<List<string>>> GetChangeUserNamesAsync(DateTime from, DateTime toExclusive, IReadOnlyCollection<string> entityNames);

    /// <summary>
    /// Deletes the rows of an entity kind whose last change (LastDateTime) is older than a moment, and says how many: the rows of the
    /// background jobs past their retention (JobLogDays, T50). Never the rows of the notes (H7).
    /// </summary>
    Task<Result<int>> DeleteRowsBeforeAsync(string entityName, DateTime before);
    /// <summary>Empties every version of an entity.</summary>
    Task<Result> ClearEntityContentAsync(string entityName, Guid entityId);

    /// <summary>
    /// Writes a row of the history on its own, just after the change it notes: the structure of the repository, whose changes
    /// don't run in a transaction of their own (H10). The merge into the row of its session and its row are one transaction.
    /// </summary>
    Task<Result> WriteAsync(KLogWriteDto write);
}
