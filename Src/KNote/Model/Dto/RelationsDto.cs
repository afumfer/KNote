using System;

namespace KNote.Model.Dto;

/// <summary>
/// Where the job «Suggested relations» is in a repository (KNote Atlas, stage 3b, B7, B25): AI_RELATIONS_STATE, in SystemValues (scope AI,
/// protected), written only by the job, never noted. The changes of the notes are seen up to ChangesSeenUntil (looked at again from 5 minutes
/// before: RelationSuggestionRules.ChangesMargin); the rotation goes through every note by its number from Cursor; the first pass goes
/// through all of them before the changes are looked at; the similar notes come from the index IndexKey (another one: they are made again).
/// </summary>
public class RelationsStateDto
{
    public DateTime? ChangesSeenUntil { get; set; }
    // The number of the last note the rotation did.
    public int Cursor { get; set; }
    public bool FirstPassDone { get; set; }
    public DateTime? FirstPassStarted { get; set; }
    // The index (RepositoryAiModelsDto.GetIndexKey) of the @Similar kept; null: none kept.
    public string IndexKey { get; set; }
}

/// <summary>What a run of the suggested relations did (KNote Atlas, stage 3b): how many notes and what changed in their suggestions.</summary>
public class RelationsProgressDto
{
    public int NotesDone { get; set; }
    public int NotesTotal { get; set; }
    public int MentionsAdded { get; set; }
    public int MentionsRemoved { get; set; }
    public int SimilarAdded { get; set; }
    public int SimilarRemoved { get; set; }
    public int Errors { get; set; }
    public string LastError { get; set; }
    // Without a semantic index of the repository's model only the mentions are made.
    public bool WithoutIndex { get; set; }
    // It stopped before its end (it yielded to a person or was canceled): the rest, in the next run.
    public bool Stopped { get; set; }
    // There were more changed notes than its limit: the rest, in the next run.
    public bool MoreChanged { get; set; }
    public bool IndexChanged { get; set; }
    public bool Finished { get; set; }
    public string Message { get; set; }
}
