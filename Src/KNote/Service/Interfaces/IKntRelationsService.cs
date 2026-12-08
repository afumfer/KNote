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
