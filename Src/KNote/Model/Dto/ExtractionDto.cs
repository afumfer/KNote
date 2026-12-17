using System;
using System.Collections.Generic;
using System.Linq;

namespace KNote.Model.Dto;

// KNote Atlas, stage 5 (5.1, CU-33, K24-K32): an extraction of knowledge. A request in natural language, split in concepts (the AI,
// PlanExtraction), the notes that talk about them found by meaning and by words and widened one level (relations, suggested relations,
// citations), read and written with citations as a period summary (ExtractKnowledge) and saved as a note @KNoteExtraction. It is one more
// kind of the jobs of the summaries (EnumDocumentProcessKind.Extraction, DocumentProcessRequestDto.Extraction): the same queue, progress
// and cancellation.

/// <summary>How an extraction is written (K29): the instructions of each one go in the request of the task.</summary>
public enum EnumExtractionFormat
{
    Synthesis,
    StudyGuide,
    Catalog,
    Report,
    Timeline,
    StoryWithPhotos
}

/// <summary>How a note was found for an extraction (K26): by a search of a concept, or one level from a note found so.</summary>
public enum EnumExtractionReason
{
    Meaning,
    Keywords,
    // A relation of the people's (any type but KNote's), either direction.
    Relation,
    // A relation suggested by KNote (@Mentions, @Similar), either direction (stage 3b).
    Suggested,
    // Cited in the text of a note found (#123, with the repository's mark).
    Cited,
    // One of the notes a card of the knowledge base starts from (stage 5, K4): chosen by a person, always read.
    Start,
    // A source of a card of the knowledge base changed since it was written, read again to bring it up to date by parts (stage 5, K17).
    Changed
}

/// <summary>
/// What an extraction asks for (K25-K32): the request, its format and length, where to search (a folder and its subfolders, a period;
/// none: the whole repository) and where to save it (none: «KNote Summary»). Concepts null: the AI splits the request (PlanExtraction);
/// SourceNoteIds null: the notes found decide (K26); else the ones a person chose in «Review sources…», only for this extraction (K27).
/// Serializable, so that an action of the assistant can queue it (K33, stage 6).
/// </summary>
public class ExtractionRequestDto
{
    public string Request { get; set; }
    public EnumExtractionFormat Format { get; set; } = EnumExtractionFormat.Synthesis;
    public int Words { get; set; } = 1500;
    public Guid? SearchFolderId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public Guid? FolderId { get; set; }
    public List<ExtractionConceptDto> Concepts { get; set; }
    public List<Guid> SourceNoteIds { get; set; }
    // «Update» (K31, 5.2b): the note of the extraction brought up to date. Its text is replaced if nobody changed it; else a new note,
    // related to it, is created. Null: a new extraction.
    public Guid? UpdateNoteId { get; set; }
    // As the selection (T5): the update of the index is asked for in the background when it is searched.
    public bool BringIndexUpToDate { get; set; } = true;

    public override string ToString() =>
        $"«{Request}» {Format} {Words} words" + (SearchFolderId != null ? $", folder {SearchFolderId}" : "")
        + (From != null || To != null ? $", {From:yyyy-MM-dd}..{To:yyyy-MM-dd}" : "")
        + (Concepts != null ? $", {Concepts.Count} concepts" : "") + (SourceNoteIds != null ? $", {SourceNoteIds.Count} sources chosen" : "")
        + (UpdateNoteId != null ? $", update of {UpdateNoteId}" : "");
}

/// <summary>
/// The fields of the section «Extract knowledge» a user finds as they left them in a repository (5.2): its format, length, language,
/// model and folders; never the request nor the period, that are of each extraction.
/// </summary>
public class ExtractionParametersDto
{
    public EnumExtractionFormat Format { get; set; } = EnumExtractionFormat.Synthesis;
    public int Words { get; set; } = 1500;
    public string Language { get; set; }
    // The alias of the chat provider; empty: the repository's recommended model.
    public string ProviderAlias { get; set; }
    public Guid? SearchFolderId { get; set; }
    public Guid? FolderId { get; set; }
}

/// <summary>A concept of a request (K25): its name, the phrases searched by meaning and the words searched as they are written.</summary>
public class ExtractionConceptDto
{
    public string Name { get; set; }
    public List<string> Phrases { get; set; } = new();
    public List<string> Keywords { get; set; } = new();

    public override string ToString() => $"{Name}: {string.Join("; ", Phrases ?? new())} | {string.Join("; ", Keywords ?? new())}";
}

/// <summary>
/// A note found for an extraction (K26, K27): the concept and how it was found (its best way), its score, whether the selection leaves it
/// out (Decision, Reason: as in the summaries) and whether it is read (Included: not out, and among the first MaxSources).
/// </summary>
public class ExtractionSourceDto
{
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Topic { get; set; }
    public string FolderName { get; set; }
    public string Concept { get; set; }
    public EnumExtractionReason Reason { get; set; }
    public bool IsDirect { get; set; }
    // By meaning: its similarity. By words: the words. One level out: the note it comes from.
    public float? Similarity { get; set; }
    public string Keyword { get; set; }
    public int? FromNoteNumber { get; set; }
    // @Mentions or @Similar (Suggested).
    public string RelationType { get; set; }
    public double Score { get; set; }
    public EnumSelectionDecision Decision { get; set; }
    public string SelectionReason { get; set; }
    public bool Included { get; set; }
    // Of a note read (5.2b): the fingerprint of the note itself (PeriodNoteDto.SourceHash) and its date, for «Update» to say what changed
    // before it is asked for (the estimate doesn't carry what is read).
    public string Hash { get; set; }
    public DateTime ModificationDateTime { get; set; }
}

/// <summary>An extraction ready to be read: its concepts, the notes found and, of the ones that are read, what the AI reads.</summary>
public class ExtractionPreparedDto
{
    public List<ExtractionConceptDto> Concepts { get; set; } = new();
    public List<ExtractionSourceDto> Sources { get; set; } = new();
    // The notes read, in the order of Sources: their data, folder, cleaned text, tasks and resources (and the fragments of their
    // documents about the concepts), as a period summary reads them.
    public List<PeriodNoteDto> Notes { get; set; } = new();
    // The concepts whose search found no note (K28: «Not found», written by KNote).
    public List<string> ConceptsWithoutSources { get; set; } = new();
    // KNote's own notes found (never read) and the ones left out by the limit of sources.
    public int KNoteNotes { get; set; }
    public int OverTheLimit { get; set; }
    // Why the notes were not searched by meaning (the repository has no semantic index, or this installation not its model): only by
    // words. Null: they were.
    public string MeaningNotUsed { get; set; }
    public bool IndexBeingUpdated { get; set; }
    public string IndexMaintainedBy { get; set; }
    public string CitationMark { get; set; } = NoteCitationLinker.DefaultMark;

    public IEnumerable<ExtractionSourceDto> Included => Sources.Where(s => s.Included);
}

/// <summary>An extraction to keep in a new note (K28, K30): what the AI wrote, by parts and as it wrote it, and what was read.</summary>
public class ExtractionSaveDto
{
    public ExtractionRequestDto Request { get; set; } = new();
    public string Model { get; set; }
    public string Language { get; set; }
    public string Body { get; set; }
    public string KeyPoints { get; set; }
    public string NotFound { get; set; }
    public string Contradictions { get; set; }
    public ExtractionPreparedDto Prepared { get; set; } = new();
    public int Calls { get; set; }
    // To keep the pace of the model (as a period summary: the same engine).
    public int CharactersRead { get; set; }
    public double Seconds { get; set; }

    // Without the texts: the log of the commands writes the parameter.
    public override string ToString() =>
        $"«{Request?.Request}», {Model}, {Prepared?.Notes?.Count ?? 0} notes, {Calls} calls, {Body?.Length ?? 0} characters";
}

/// <summary>
/// The hidden header of the note of an extraction (K30, <!-- knt-extraction {...} -->): its request, the model, the date, the notes
/// read with their fingerprint, and the fingerprint of the text KNote wrote. «Update» (K31, 5.2) searches again with it, and replaces
/// the text only if nobody changed it.
/// </summary>
public class ExtractionHeaderDto
{
    // 2 (5.2b): the fingerprint of each source is the one of the note itself (PeriodNoteDto.SourceHash); in 1 it had the fragments of
    // its documents, that change with the concepts, so «Update» decides by the date of the note whether it changed.
    public const int CurrentFormat = 2;

    public int Format { get; set; } = CurrentFormat;
    public string Request { get; set; }
    public EnumExtractionFormat ExtractionFormat { get; set; }
    public int Words { get; set; }
    public Guid? SearchFolderId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public Guid? FolderId { get; set; }
    public string Language { get; set; }
    public string Model { get; set; }
    public DateTime Date { get; set; }
    // The concepts it searched for (5.2b): «Update» searches for them again, without asking the AI. Null in the ones saved before.
    public List<ExtractionConceptDto> Concepts { get; set; }
    public List<ExtractionHeaderSourceDto> Sources { get; set; } = new();
    public string TextHash { get; set; }
}

/// <summary>
/// A saved extraction of the repository (K35, 5.2b, «Saved extractions»): its note and its header, read each time (nothing else keeps
/// the list). Header null: a person removed it, and it can't be updated. IsAsWritten: its text is still the one KNote wrote («Update»
/// replaces it; else it creates a new note).
/// </summary>
public class SavedExtractionDto
{
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Topic { get; set; }
    public Guid FolderId { get; set; }
    public DateTime ModificationDateTime { get; set; }
    public ExtractionHeaderDto Header { get; set; }
    public bool IsAsWritten { get; set; }

    public bool CanUpdate => Header != null && !string.IsNullOrWhiteSpace(Header.Request);
    public DateTime Date => Header?.Date ?? ModificationDateTime;

    public override string ToString() => $"#{NoteNumber} «{Topic}»{(Header == null ? ", without header" : IsAsWritten ? "" : ", edited")}";
}

/// <summary>A note read by an extraction, with the fingerprint of what was read of it (NoteRelevanceRules.ContentHash).</summary>
public class ExtractionHeaderSourceDto
{
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Hash { get; set; }
}
