using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace KNote.Model.Dto;

// The knowledge base of KNote Atlas (stage 5, K1-K8, K15, K36): its cards are notes @KNoteKnowledge in the folder «KNote Knowledge
// Base», with their classes and their state as attributes and what KNote needs to write them again in a hidden header. A card is
// written as one more kind of the jobs of the summaries (EnumDocumentProcessKind.KnowledgeCard, DocumentProcessRequestDto.KnowledgeCard).

/// <summary>
/// The settings of the knowledge base (K36, AI/AI_KNOWLEDGE_SETTINGS): the language of the cards (empty: the language of the notes), their
/// words and the most notes a card reads. Only ProjectManager saves them. The classes come from the profile, not from here.
/// </summary>
public class KnowledgeSettingsDto
{
    public const int MinWords = 300;
    public const int MaxWords = 1500;
    public const int DefaultWords = 600;
    public const int MinSources = 5;
    public const int MaxSourcesLimit = 40;

    public string Language { get; set; }
    public int Words { get; set; } = DefaultWords;
    public int MaxSources { get; set; } = MaxSourcesLimit;

    public override string ToString() =>
        $"language {(string.IsNullOrWhiteSpace(Language) ? "of the notes" : Language.Trim())}, {Words} words, at most {MaxSources} sources";
}

/// <summary>A new card (K1, K8): its name (unique among the cards), its classes and, if any, the notes to start from.</summary>
public class KnowledgeCardNewDto
{
    public string Name { get; set; }
    public List<string> Classes { get; set; } = new();
    public List<Guid> StartNoteIds { get; set; } = new();
    // The notes to start from by their numbers, as a person writes them in the apps (5.4): turned into ids by the command.
    public List<int> StartNoteNumbers { get; set; } = new();

    public override string ToString() =>
        $"«{Name}» [{string.Join(", ", Classes ?? new())}], {(StartNoteIds?.Count ?? 0) + (StartNoteNumbers?.Count ?? 0)} notes to start from";
}

/// <summary>
/// The hidden header of a card (K4, «&lt;!-- knt-knowledge {...} --&gt;»): its name and the notes to start from (its search), the notes it
/// read with their fingerprints (K16), the fingerprint of the part KNote wrote (K7: if it is not the one of the text, a person edited it),
/// the model, the date and the language it was written with (no date: never written) and the contradictions reviewed (K18).
/// </summary>
public class KnowledgeCardHeaderDto
{
    public const int CurrentFormat = 1;

    public int Format { get; set; } = CurrentFormat;
    public string Name { get; set; }
    public List<Guid> StartNoteIds { get; set; } = new();
    public List<ExtractionHeaderSourceDto> Sources { get; set; } = new();
    public string SystemHash { get; set; }
    public string Model { get; set; }
    public DateTime? Date { get; set; }
    public string Language { get; set; }
    public List<string> ReviewedContradictions { get; set; } = new();
    // The fingerprint of «People's notes» when it was written (K16: if it changes, the card is brought up to date); null in a card of 5.3a.
    public string PeopleNotesHash { get; set; }
    // When a person chose «Keep» for its proposal to archive it (K19): not proposed again for KnowledgeUpdateRules.ArchiveAfterMonths.
    public DateTime? KeptDate { get; set; }
    // «Keep as edited» (K7, 5.4b): the fingerprint of the part KNote writes as the person left it. While it is the same, the card edited by
    // hand is not in «To review»; edited again, it is. «Rewrite» drops it (the card is KNote's again).
    public string KeptEditHash { get; set; }
    // The notes people added later («Add to a card…», 5.5c), and the ones of them not read yet: the next writing reads them.
    public List<Guid> AddedNoteIds { get; set; } = new();
    public List<Guid> PendingNoteIds { get; set; } = new();
    // When its notes were read, before writing it (minutes, with a local model): what changed meanwhile was not read. Null in a card
    // written before 5.7.
    public DateTime? ReadDate { get; set; }

    /// <summary>Since when a change of its notes is new for the card; null, never written.</summary>
    [JsonIgnore]
    public DateTime? ReadSince => Date == null ? null : ReadDate ?? Date;
}

/// <summary>
/// A card of the knowledge base, as the lists and the catalog see it: its note, its name (the topic of the note), its classes and its
/// state (its attributes), its header (null if it can't be read) and whether a person edited the part KNote wrote (K7).
/// </summary>
public class KnowledgeCardInfoDto
{
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Name { get; set; }
    public List<string> Classes { get; set; } = new();
    public string State { get; set; }
    public KnowledgeCardHeaderDto Header { get; set; }
    public bool EditedByHand { get; set; }
    // Edited by hand and kept as it is («Keep as edited», K7): not in «To review» while nobody edits it again.
    public bool EditKept { get; set; }

    public bool IsArchived => string.Equals(State?.Trim(), KntConst.KnowledgeArchived, StringComparison.OrdinalIgnoreCase);
    public bool IsWritten => Header?.Date != null;
    public int Sources => Header?.Sources?.Count ?? 0;

    public override string ToString() => $"#{NoteNumber} «{Name}» [{string.Join(", ", Classes ?? new())}] {State}";
}

/// <summary>
/// Writing a card (K15, Kind KnowledgeCard): which one and whether a person asked for «Rewrite» (K7: also when a person edited the part
/// KNote writes; the version before stays in its history).
/// </summary>
public class KnowledgeCardRequestDto
{
    public Guid NoteId { get; set; }
    public bool Rewrite { get; set; }
    // Written whole from all its sources, not brought up to date by parts (K17): what an update that doesn't fit in the context of the
    // model does. Unlike Rewrite, a card a person edited is still not written.
    public bool Whole { get; set; }

    public override string ToString() => $"card {NoteId}{(Rewrite ? ", rewrite" : "")}{(Whole ? ", whole" : "")}";
}

/// <summary>
/// A card brought up to date by parts (K17): its notes changed (read again), new and deleted since it was written, the ones unchanged
/// (as its header has them: their facts stay as they are), and what the AI receives of the card as it is: its current state, its facts
/// that stay and the ones to review (of the notes changed), its timeline, its open questions and its contradictions that stay and to
/// review. Without the marks: KNote takes the ones that stay from the card when it saves it.
/// </summary>
public class KnowledgeCardUpdateDto
{
    public DateTime Since { get; set; }
    public List<Guid> Changed { get; set; } = new();
    public List<Guid> New { get; set; } = new();
    // Of New, the ones a person added to the card (5.5c): with them, the facts that stay are never left out for the new ones.
    public List<Guid> Added { get; set; } = new();
    public List<Guid> Deleted { get; set; } = new();
    public List<ExtractionHeaderSourceDto> Unchanged { get; set; } = new();
    public string CurrentState { get; set; }
    public string KeptFacts { get; set; }
    public string FactsToReview { get; set; }
    public string Timeline { get; set; }
    public string OpenQuestions { get; set; }
    public string KeptContradictions { get; set; }
    public string ContradictionsToReview { get; set; }

    public override string ToString() =>
        $"update since {Since:yyyy-MM-dd HH:mm}: {Changed?.Count ?? 0} changed, {New?.Count ?? 0} new, {Deleted?.Count ?? 0} deleted, {Unchanged?.Count ?? 0} unchanged";
}

/// <summary>
/// The sources of a card now (stage 6, L4): the numbers of the ones changed since it was written (by their date, not by their fingerprint:
/// a label put on them counts) and of the ones deleted.
/// </summary>
public class KnowledgeCardSourcesDto
{
    public List<int> Changed { get; set; } = new();
    public List<int> Deleted { get; set; } = new();

    public override string ToString() => $"{Changed.Count} changed, {Deleted.Count} deleted";
}

/// <summary>
/// A card ready to be written (IKntKnowledgeService.PrepareCardAsync): the card, the settings, its classes as the profile writes them,
/// «People's notes» as it is now (the AI reads it as data, K7) and its sources found and read (as an extraction: K26), without the AI.
/// </summary>
public class KnowledgeCardPreparedDto
{
    public KnowledgeCardInfoDto Card { get; set; }
    public KnowledgeSettingsDto Settings { get; set; }
    public string PeopleNotes { get; set; }
    public ExtractionPreparedDto Sources { get; set; }
    // Brought up to date by parts (K17): Sources has only the notes changed and new; null, written whole.
    public KnowledgeCardUpdateDto Update { get; set; }
    // The terms its notes write that are not proposed for the glossary (K21): in it, waiting or dismissed.
    public List<string> KnownTerms { get; set; } = new();
    // When its notes began to be read (KnowledgeCardHeaderDto.ReadDate).
    public DateTime? ReadDate { get; set; }

    public override string ToString() => $"{Card}, {Sources?.Notes?.Count ?? 0} notes read{(Update != null ? $", {Update}" : "")}";
}

/// <summary>
/// A card written by the AI (K4, K5), to be saved: its parts as the AI wrote them (the facts with their citations; KNote turns them into
/// the marks of their notes), what it was prepared with, the model, and the calls, what was read and the time (the pace of the model).
/// </summary>
public class KnowledgeCardSaveDto
{
    public KnowledgeCardRequestDto Request { get; set; }
    public string Model { get; set; }
    public string Language { get; set; }
    public string CurrentState { get; set; }
    public string Facts { get; set; }
    public string Timeline { get; set; }
    public string OpenQuestions { get; set; }
    public string Contradictions { get; set; }
    // The terms proposed for the glossary, as the AI wrote them (K21): they are not part of the card.
    public string GlossaryTerms { get; set; }
    public KnowledgeCardPreparedDto Prepared { get; set; }
    public int Calls { get; set; }
    public int CharactersRead { get; set; }
    public double Seconds { get; set; }

    public override string ToString() =>
        $"{Request}, {Model}, {Prepared?.Sources?.Notes?.Count ?? 0} notes read, {Calls} calls";
}

/// <summary>Why the maintenance of the knowledge base (K14, K16, K19) takes a card: what changed since it was written.</summary>
public enum EnumKnowledgeDueReason
{
    None,
    NotWritten,
    SourceDeleted,
    SourceChanged,
    PeopleNotesChanged,
    NewNotes,
    NotesAdded,
    Archived
}

/// <summary>
/// The next card of the maintenance (IKntKnowledgeService.NextCardToMaintainAsync): the card, why, and the notes that say so (the ones
/// deleted, changed or new, by their numbers). Archived: KNote archived it already, without the AI (K19: no source left).
/// </summary>
public class KnowledgeCardDueDto
{
    public KnowledgeCardInfoDto Card { get; set; }
    public EnumKnowledgeDueReason Reason { get; set; }
    public List<int> Notes { get; set; } = new();

    public override string ToString() => $"{Card}: {Reason}{(Notes?.Count > 0 ? $" ({string.Join(", ", Notes)})" : "")}";
}

/// <summary>What the maintenance asks for: the next card due, leaving out the ones already taken in this run, and with the ones that failed in
/// the runs before at the end (the ones that always fail don't keep the others waiting).</summary>
public class KnowledgeMaintenanceTakeDto
{
    public List<Guid> Skip { get; set; } = new();
    public List<Guid> Last { get; set; } = new();

    public override string ToString() => $"{Skip?.Count ?? 0} cards skipped";
}

/// <summary>A contradiction of a card (K18): its card and the fingerprint of its mark.</summary>
public class KnowledgeContradictionDto
{
    public Guid NoteId { get; set; }
    public string Hash { get; set; }
    // Optional (5.4b): why it was reviewed; a line in «People's notes» of the card that quotes the contradiction.
    public string Comment { get; set; }

    public override string ToString() => $"card {NoteId}, contradiction {Hash}";
}

/// <summary>What asks for the attention of who is responsible for the knowledge base (K18, K19, «To review»).</summary>
public enum EnumKnowledgeReviewKind
{
    Contradiction,
    ArchiveProposal,
    EditedByHand
}

/// <summary>
/// One thing to review of a card (IKntKnowledgeService.GetCardsToReviewAsync): a contradiction not reviewed (its text, with the citations
/// of its notes, and the fingerprint «Mark as reviewed» takes), a proposal to archive it (its sources unchanged since Since, K19) or a
/// card edited by hand that the maintenance no longer writes (K7).
/// </summary>
public class KnowledgeReviewItemDto
{
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Name { get; set; }
    public EnumKnowledgeReviewKind Kind { get; set; }
    public string Text { get; set; }
    public string Hash { get; set; }
    public List<int> Notes { get; set; } = new();
    public DateTime? Since { get; set; }

    public override string ToString() => $"#{NoteNumber} «{Name}»: {Kind}{(string.IsNullOrWhiteSpace(Text) ? "" : $" {Text}")}";
}

/// <summary>
/// The section «Knowledge base» of KNote Atlas (5.4): the cards, the classes of the profile (in its order), the settings and the note of
/// the catalog (none before the first card). The state of the job «Knowledge base» is read apart, from the jobs of the app.
/// </summary>
public class KnowledgeBaseDto
{
    public List<KnowledgeCardInfoDto> Cards { get; set; } = new();
    public List<string> ProfileClasses { get; set; } = new();
    public KnowledgeSettingsDto Settings { get; set; }
    public Guid? CatalogNoteId { get; set; }
    public int? CatalogNoteNumber { get; set; }

    public override string ToString() => $"{Cards?.Count ?? 0} cards, {ProfileClasses?.Count ?? 0} classes in the profile, catalog #{CatalogNoteNumber}";
}

/// <summary>Where a candidate of the knowledge base comes from (K10, K13): the glossary, a name repeated in the notes, a group of similar
/// notes, or what a person proposed: from an extraction or from the AI assistant.</summary>
public enum EnumKnowledgeCandidateSource
{
    Glossary,
    Name,
    Similar,
    Extraction,
    // Proposed from a conversation with the AI assistant (stage 6, L9).
    Assistant
}

/// <summary>
/// A subject that could have a card (K9-K13). It is not a note: accepting it creates the card. Key: its name without case or accents, what
/// identifies it. NoteIds: its notes, the best ones first (the card starts from the first ones); Samples: some of them, to decide.
/// </summary>
public class KnowledgeCandidateDto
{
    public string Key { get; set; }
    public string Name { get; set; }
    public EnumKnowledgeCandidateSource Source { get; set; }
    public int Notes { get; set; }
    public int Folders { get; set; }
    public List<Guid> NoteIds { get; set; } = new();
    public List<AtlasNoteRefDto> Samples { get; set; } = new();
    // Proposed by a person (K13): the note of the extraction, who and when.
    public Guid? ExtractionNoteId { get; set; }
    public int? ExtractionNoteNumber { get; set; }
    public string ProposedBy { get; set; }
    public DateTime? ProposedDate { get; set; }

    public override string ToString() => $"«{Name}» ({Source}, {Notes} notes, {Folders} folders)";
}

/// <summary>
/// The candidates of a repository (K9, AI/AI_KNOWLEDGE_CANDIDATES): the ones of the last detection (its date, null if there was none, its
/// time and how many notes it read) and the ones people proposed, that a detection keeps.
/// </summary>
public class KnowledgeCandidatesDto
{
    public DateTime? DetectedDate { get; set; }
    public double Seconds { get; set; }
    public int NotesRead { get; set; }
    public List<KnowledgeCandidateDto> Candidates { get; set; } = new();

    public override string ToString() => $"{Candidates?.Count ?? 0} candidates, detected {DetectedDate:yyyy-MM-dd HH:mm}";
}

/// <summary>A candidate dismissed (K12): its key and name; of a group of similar notes, also its notes (its name can change).</summary>
public class KnowledgeDismissedItemDto
{
    public string Key { get; set; }
    public string Name { get; set; }
    public EnumKnowledgeCandidateSource Source { get; set; }
    public List<Guid> NoteIds { get; set; }
    public DateTime Date { get; set; }
}

/// <summary>What was dismissed in a repository (K9, AI/AI_KNOWLEDGE_DISMISSED), the last ones first.</summary>
public class KnowledgeDismissedDto
{
    public List<KnowledgeDismissedItemDto> Items { get; set; } = new();
}

/// <summary>Accepting a candidate (K12): which one, and the name and the classes of its card.</summary>
public class KnowledgeCandidateAcceptDto
{
    public string Key { get; set; }
    public string Name { get; set; }
    public List<string> Classes { get; set; } = new();

    public override string ToString() => $"candidate «{Key}» as «{Name}» [{string.Join(", ", Classes ?? new())}]";
}

/// <summary>«Add to a card…» (5.5c): the card, and where the notes come from: a candidate (its key) or a saved extraction (its note).</summary>
public class KnowledgeAddNotesDto
{
    public Guid CardNoteId { get; set; }
    public string CandidateKey { get; set; }
    public Guid? ExtractionNoteId { get; set; }
    // Of a candidate: its name proposed for the glossary as another way of writing the name of the card (5.6).
    public bool ProposeVariant { get; set; }

    public override string ToString() => $"to the card {CardNoteId}, from {(ExtractionNoteId is Guid id ? $"the extraction {id}" : $"the candidate «{CandidateKey}»")}";
}

/// <summary>What «Add to a card…» did: the card, the notes added, the ones it had already and the ones left out by the limits.</summary>
public class KnowledgeAddedNotesDto
{
    public KnowledgeCardInfoDto Card { get; set; }
    public int Added { get; set; }
    public int AlreadyThere { get; set; }
    public int LeftOut { get; set; }
    // The name of the candidate waits in «Proposed terms».
    public bool VariantProposed { get; set; }

    public override string ToString() => $"{Card}: {Added} notes added, {AlreadyThere} already there, {LeftOut} left out";
}

/// <summary>«Propose as knowledge card» (K13): the note of a saved extraction and the name proposed.</summary>
public class KnowledgeCardProposalDto
{
    public Guid ExtractionNoteId { get; set; }
    // Instead of an extraction: the notes of a conversation with the assistant (stage 6, L9), the best ones first.
    public List<Guid> NoteIds { get; set; }
    public string Name { get; set; }

    public override string ToString() => (NoteIds != null ? $"{NoteIds.Count} notes" : $"extraction {ExtractionNoteId}") + $" as «{Name}»";
}

/// <summary>What a detection did (K11): whether it ran (at most once a day), the candidates there are and how many are new.</summary>
public class KnowledgeDetectionDto
{
    public bool Ran { get; set; }
    // Stopped halfway: nothing was written, the next run starts it again.
    public bool Canceled { get; set; }
    public int Candidates { get; set; }
    public int New { get; set; }
    public int NotesRead { get; set; }
    public double Seconds { get; set; }

    public override string ToString() => Ran ? $"{Candidates} candidates ({New} new), {NotesRead} notes read in {Seconds:0.0} s" : Canceled ? "canceled" : "already done today";
}

/// <summary>The text of a note for the detection of candidates (K11), read by pages.</summary>
public class NoteTextDto
{
    public Guid NoteId { get; set; }
    public string Topic { get; set; }
    public string Description { get; set; }
    public string ContentType { get; set; }
}

/// <summary>Two notes linked, for the groups of similar notes (K10): how similar they are (1, related by a person).</summary>
public class NotePairDto
{
    public Guid FromId { get; set; }
    public Guid ToId { get; set; }
    public double Weight { get; set; }
}
