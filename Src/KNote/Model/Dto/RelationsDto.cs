using System;
using System.Collections.Generic;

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
    // The mark of the citations (NOTE_CITATION_MARK) of the @Mentions kept: when it changes, they are all done again (a first pass).
    public string CitationMark { get; set; }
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

/// <summary>
/// A suggested relation of a note as the repository keeps it (KNote Atlas, stage 3b, B2: IKntTraceNoteRepository.GetSuggestedAsync), in
/// either direction, with the other note already resolved: its number and its topic.
/// </summary>
public class SuggestedRelationRowDto
{
    public Guid FromId { get; set; }
    public Guid ToId { get; set; }
    public int Order { get; set; }
    public double Weight { get; set; }
    // @Mentions or @Similar.
    public string TraceNoteTypeName { get; set; }
    public Guid OtherNoteId { get; set; }
    public int OtherNoteNumber { get; set; }
    public string OtherNoteTopic { get; set; }
}

/// <summary>
/// A line of the group «Suggested by KNote» (stage 3b, B10): another note and what KNote suggests of the pair, its two kinds in one line:
/// the mentions (this note cites it, it cites this note, or both) and the similarity.
/// </summary>
public class SuggestedRelationDto
{
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Topic { get; set; }
    // This note cites the other one (@Mentions from this note).
    public bool Cites { get; set; }
    // The other note cites this one (@Mentions to this note).
    public bool CitedBy { get; set; }
    // The times it is cited (from this note, or else to it).
    public int Times { get; set; }
    // Null: not similar (not among the similar notes kept or calculated).
    public double? Similarity { get; set; }
    // Only when the similar notes were calculated at the moment: the start of the most similar fragment.
    public string Fragment { get; set; }
}

/// <summary>
/// The group «Suggested by KNote» of a note (stage 3b, B9, B10): what is kept or, in a note pending (changed after the job went through it)
/// and with the job off, what is calculated at the moment.
/// </summary>
public class NoteSuggestionsDto
{
    // False: the group is not shown (without the job and without a semantic index, or a note of the system or of KNote).
    public bool Available { get; set; }
    // The job «Suggested relations» is on in the repository: without suggestions the group says «No suggestions».
    public bool JobOn { get; set; }
    // With the job on, calculated at the moment (the note is pending): «Not saved yet».
    public bool NotSavedYet { get; set; }
    // Why there are no similar notes, when there are none for a reason (not in the index yet, who brings it up to date...).
    public string SimilarNotice { get; set; }
    public List<SuggestedRelationDto> Relations { get; set; } = new();
}

/// <summary>
/// To confirm a suggestion (stage 3b, B11): the pair of notes, the direction of the relation of the person (Outgoing: from the note seen),
/// its type (null: without a type), its order and its weight. Mentions and Similarity: what was suggested, only for the line of the history.
/// </summary>
public class RelationConfirmDto
{
    public Guid NoteId { get; set; }
    public Guid OtherNoteId { get; set; }
    public bool Outgoing { get; set; } = true;
    public Guid? TraceNoteTypeId { get; set; }
    public int Order { get; set; }
    public double Weight { get; set; } = 1;
    public bool Mentions { get; set; }
    public double? Similarity { get; set; }
}

/// <summary>A pair of notes (stage 3b, B12: to dismiss a suggestion): the note seen and the other one.</summary>
public class RelationPairDto
{
    public Guid NoteId { get; set; }
    public Guid OtherNoteId { get; set; }
}

/// <summary>The kind of a line of the graph (stage 3b, B15): a relation of a person (solid), @DerivedFrom or a suggestion (dashed).</summary>
public enum EnumRelationGraphEdgeKind
{
    Person,
    DerivedFrom,
    Suggested
}

/// <summary>The arrow of a line of the graph: from FromKey to ToKey, both ways (two notes that cite each other) or none (similar).</summary>
public enum EnumRelationGraphArrow
{
    Forward,
    Both,
    None
}

/// <summary>
/// The graph of a note asked for (stage 3b, B15): its relations (Levels 1) or also the ones of its neighbours (Levels 2), with or without
/// the suggestions of KNote.
/// </summary>
public class RelationGraphRequest
{
    public Guid NoteId { get; set; }
    public int Levels { get; set; } = 1;
    public bool Suggested { get; set; } = true;
}

/// <summary>A note of the graph: Key is its node in the drawing (n0 the note in the centre); More, its relations left out («+N more»).</summary>
public class RelationGraphNodeDto
{
    public string Key { get; set; }
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Topic { get; set; }
    public int Level { get; set; }
    public int More { get; set; }
}

/// <summary>A line of the graph, between two of its notes, with its label (the type of the relation, or what KNote found).</summary>
public class RelationGraphEdgeDto
{
    public string FromKey { get; set; }
    public string ToKey { get; set; }
    public EnumRelationGraphEdgeKind Kind { get; set; }
    public EnumRelationGraphArrow Arrow { get; set; }
    public string Label { get; set; }
}

/// <summary>
/// The graph of a note (stage 3b, B15; drawn by RelationGraphRules.ToMermaid): at most RelationGraphRules.MaxNotes notes, the note first.
/// SuggestedNotice: why the suggestions of the note could not be read (the graph is drawn without them).
/// </summary>
public class RelationGraphDto
{
    public Guid NoteId { get; set; }
    public int Levels { get; set; }
    public bool Suggested { get; set; }
    public string SuggestedNotice { get; set; }
    public List<RelationGraphNodeDto> Nodes { get; set; } = new();
    public List<RelationGraphEdgeDto> Edges { get; set; } = new();
}
