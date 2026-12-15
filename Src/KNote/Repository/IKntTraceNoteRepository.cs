using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Repository;

public interface IKntTraceNoteRepository : IDisposable
{
    // excludedTypeIds: without the relations of these types (KNote Atlas, stage 3b, B2: the suggested ones, out of the readings of always).
    Task<Result<List<TraceNoteDto>>> GetAllByFromIdAsync(Guid fromId, IReadOnlyCollection<Guid> excludedTypeIds = null);
    Task<Result<List<TraceNoteDto>>> GetAllByToIdAsync(Guid toId, IReadOnlyCollection<Guid> excludedTypeIds = null);
    Task<Result<TraceNoteDto>> GetAsync(Guid id);
    // With the rows of the history of its two notes (KntHistory), in the same transaction (H10). Without them, as always.
    Task<Result<TraceNoteDto>> AddAsync(TraceNoteDto entity, IReadOnlyList<KLogWriteDto> history = null);
    Task<Result<TraceNoteDto>> UpdateAsync(TraceNoteDto entity, IReadOnlyList<KLogWriteDto> history = null);
    Task<Result> DeleteAsync(Guid id, IReadOnlyList<KLogWriteDto> history = null);

    /// <summary>
    /// KNote Atlas, stage 3b (B7): the relations of a type going out of a note replaced by these ones (their FromId and type are the ones
    /// given), in one transaction, without the history (they are KNote's). A relation to a note that no longer exists is not written.
    /// </summary>
    Task<Result> ReplaceSuggestedAsync(Guid fromId, Guid traceNoteTypeId, IReadOnlyList<TraceNoteDto> traceNotes);

    /// <summary>KNote Atlas, stage 3b (B7): every relation of a type deleted, without the history (the @Similar of another semantic index).
    /// Entity: how many.</summary>
    Task<Result<int>> DeleteAllOfTypeAsync(Guid traceNoteTypeId);

    /// <summary>
    /// KNote Atlas, stage 5 (K10): the pairs of notes linked, for the groups of similar notes: the relations of this type (@Similar; null, none)
    /// with this weight or more, and the ones of the people (without a type, or of one that is not of KNote: kNoteTypeIds), that weigh 1.
    /// </summary>
    Task<Result<List<NotePairDto>>> GetLinkedPairsAsync(Guid? similarTypeId, double minWeight, IReadOnlyCollection<Guid> kNoteTypeIds);

    /// <summary>
    /// KNote Atlas, stage 3b (B2, B13): the suggested relations of a note (of the types given: @Mentions, @Similar), in both directions,
    /// with the other note resolved (its number and topic) and the name of their type, without the pairs that have a relation of another
    /// type or without a type (of a person, @DerivedFrom, dismissed).
    /// </summary>
    Task<Result<List<SuggestedRelationRowDto>>> GetSuggestedAsync(Guid noteId, IReadOnlyCollection<Guid> suggestedTypeIds);

    /// <summary>
    /// KNote Atlas, stage 3b (B11, B12): a relation added in place of the relations of some types between its two notes (in both
    /// directions), in one transaction, with the rows of the history given (none: not noted).
    /// </summary>
    Task<Result<TraceNoteDto>> AddReplacingAsync(TraceNoteDto entity, IReadOnlyCollection<Guid> replacedTypeIds,
        IReadOnlyList<KLogWriteDto> history = null);
}
