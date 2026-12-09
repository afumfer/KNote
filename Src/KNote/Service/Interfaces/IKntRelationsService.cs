using System;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Service.Interfaces;

/// <summary>
/// The relations KNote suggests between the notes (KNote Atlas, stage 3b): @Mentions (a note cites another one with #123) and @Similar
/// (similar notes of the semantic index), kept apart from the relations of the people (B2), calculated by the job «Suggested relations»
/// (RelationsMaintenance). See KntRelationsMaintainer.
/// </summary>
public interface IKntRelationsService
{
    /// <summary>
    /// A run of the job «Suggested relations» (B6, B7): the changed notes and the next ones of the rotation, their suggestions calculated
    /// again and written only if they change. Only with the job on and its lease held by this installation. Staff.
    /// </summary>
    Task<Result<RelationsProgressDto>> MaintainAsync(RelationsMaintainRequest request);

    /// <summary>
    /// B9, B10: the group «Suggested by KNote» of a note: what the job keeps or, in a note pending (changed after the job went through it)
    /// and with the job off, what is calculated at the moment (NotSavedYet). Without the pairs related by a person or dismissed. Guest.
    /// </summary>
    Task<Result<NoteSuggestionsDto>> GetSuggestedAsync(Guid noteId, CancellationToken cancellationToken = default);

    /// <summary>
    /// B15: the graph of a note (RelationGraphRules): its relations (Levels 1) or also the ones of its neighbours (Levels 2), with or
    /// without the suggestions of KNote; at most RelationGraphRules.MaxNotes notes, never a note of the system. Guest.
    /// </summary>
    Task<Result<RelationGraphDto>> GetGraphAsync(RelationGraphRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// B11: a suggestion confirmed, on the pair of notes: a relation of the person (of the type chosen, or none) in place of the
    /// suggestions of the pair, noted in the two notes. Entity: the relation added. Staff.
    /// </summary>
    Task<Result<TraceNoteDto>> ConfirmAsync(RelationConfirmDto request);

    /// <summary>B12: a suggestion dismissed, the whole pair of notes: KNote does not suggest it again. Not noted. Staff.</summary>
    Task<Result> DismissAsync(RelationPairDto pair);
}

/// <summary>What is asked to a run of the suggested relations (IKntRelationsService.MaintainAsync).</summary>
public class RelationsMaintainRequest
{
    // B7: 100 notes for each run (the job's MaxItems), 25 of them of the rotation.
    public int MaxNotes { get; set; } = RelationSuggestionRules.DefaultMaxNotes;
    public IProgress<RelationsProgressDto> Progress { get; set; }
    public CancellationToken CancellationToken { get; set; }

    public override string ToString() => $"MaxNotes: {MaxNotes}";
}
