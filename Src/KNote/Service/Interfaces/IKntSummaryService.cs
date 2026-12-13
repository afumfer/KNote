using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Service.Interfaces;

/// <summary>
/// The summaries of KNote Atlas (stage 2): for now, of a long document of a note (CU-43, D21), and its translations (2.1b). The AI writes in KNote.Ai
/// (AiDocumentProcessor); here, what it reads and where it is kept. The result always goes to a new note: the note of the
/// document is never touched, nor its date. The documents of KNote's own notes are left out.
/// </summary>
public interface IKntSummaryService
{
    /// <summary>
    /// A document of a note ready to be summarized: its text (read now and kept, if it was not read) and its scanned pages without
    /// text. Staff.
    /// </summary>
    Task<Result<DocumentToSummarizeDto>> PrepareDocumentAsync(Guid resourceId);

    /// <summary>The pace of each model in the summaries, for the estimates (D18). Guest.</summary>
    Task<Result<SummaryStateDto>> GetStateAsync();

    /// <summary>
    /// Keeps the summary of a document in a new note of the type @KNoteSummary in the folder of the note of the document, related
    /// to it (@DerivedFrom), with the summary as the AI wrote it attached (D17), and the pace of the model. Only if the document
    /// is still the one that was read. Staff.
    /// </summary>
    Task<Result<NoteDto>> SaveDocumentSummaryAsync(DocumentSummarySaveDto summary);

    /// <summary>
    /// Keeps a part of the translation of a document (2.1b): the first one creates the note of the type @KNoteTranslation in the folder
    /// of the note of the document, related to it (@DerivedFrom), with the translation as its text (2.1b2); the next ones are added
    /// to that text, only if it goes on from where it was. Only if the document is still the one that was read. Staff.
    /// </summary>
    Task<Result<NoteDto>> SaveDocumentTranslationAsync(DocumentTranslationSaveDto translation);

    /// <summary>The translations of a document, the last one first, finished or not («Continue»). Guest.</summary>
    Task<Result<List<DocumentTranslationDto>>> GetDocumentTranslationsAsync(Guid resourceId);

    /// <summary>The noise policy of the repository (2.2, D3), without the types and folders that no longer exist. Guest.</summary>
    Task<Result<NoisePolicyDto>> GetNoisePolicyAsync();

    /// <summary>Keeps the noise policy, without the types and folders that don't exist nor KNote's own ones (always out). ProjectManager.</summary>
    Task<Result<NoisePolicyDto>> SaveNoisePolicyAsync(NoisePolicyDto policy);

    /// <summary>How many notes this policy (saved or not) leaves out of the summaries, and why. Guest.</summary>
    Task<Result<NoiseCountDto>> CountNoiseAsync(NoisePolicyDto policy);

    /// <summary>The selection of the notes of a summary (2.3, CU-15), each one with its decision and reason, without the AI; nothing is
    /// written. Staff.</summary>
    Task<Result<NoteSelectionResultDto>> PrepareSelectionAsync(NoteSelectionRequestDto request, CancellationToken cancellationToken = default);

    /// <summary>Keeps the changes of «Review selection» in «Note relevance» (created the first time), for the current user; it gives
    /// the corrections as they are kept. Staff.</summary>
    Task<Result<List<RelevanceCorrectionDto>>> SaveRelevanceCorrectionsAsync(RelevanceCorrectionsSaveDto changes);

    /// <summary>Doubtful notes as the AI reads them (2.4): their data, the beginning of their text and their fingerprint. Staff.</summary>
    Task<Result<List<NoteToClassifyDto>>> GetNotesToClassifyAsync(List<Guid> noteIds);

    /// <summary>Keeps the answers of the AI in «Note relevance» (each one replaces the note's one). Staff.</summary>
    Task<Result<List<RelevanceAiAnswerDto>>> SaveRelevanceAiAnswersAsync(RelevanceAiAnswersSaveDto answers);

    /// <summary>A period summary ready to be read (2.5): its selection and what the AI reads of each note that goes in. Staff.</summary>
    Task<Result<PeriodSummaryPreparedDto>> PreparePeriodAsync(PeriodSummaryRequestDto request, CancellationToken cancellationToken = default);

    /// <summary>Keeps a period summary in a new note @KNoteSummary of «KNote Summary» (2.6: the document of PeriodSummaryDocument, with
    /// what KNote calculates), related to each note it comes from (@DerivedFrom), with the original of the AI attached. Staff.</summary>
    Task<Result<NoteDto>> SavePeriodSummaryAsync(PeriodSummarySaveDto summary);

    /// <summary>An extraction of knowledge ready to be read (stage 5, K26): the notes of the concepts given, found by meaning and by words and
    /// widened one level, each one decided as in the summaries, and what the AI reads of the ones read. Nothing is written. Staff.</summary>
    Task<Result<ExtractionPreparedDto>> PrepareExtractionAsync(ExtractionRequestDto request, CancellationToken cancellationToken = default);

    /// <summary>Keeps an extraction of knowledge in a new note @KNoteExtraction (K28, K30: the document of ExtractionDocument, with its request
    /// in a hidden header), in the folder asked for or «KNote Summary», related to each note read (@DerivedFrom), with the original of the
    /// AI attached. Staff. With Request.UpdateNoteId («Update», K31, 5.2b): the text of that note is replaced if nobody changed it (its
    /// previous version in its history), else a new note related to it is created; both with «Changes since».</summary>
    Task<Result<NoteDto>> SaveExtractionAsync(ExtractionSaveDto extraction);

    /// <summary>The saved extractions of the repository (K35, 5.2b): the notes @KNoteExtraction with their header (read each time), the
    /// newest first. Staff.</summary>
    Task<Result<List<SavedExtractionDto>>> GetSavedExtractionsAsync();

    /// <summary>The scheduled summaries (stage 3b, B16, B20) with where each one is and the model that makes them. ProjectManager.</summary>
    Task<Result<ScheduledSummariesInfoDto>> GetScheduledSummariesAsync();

    /// <summary>Keeps the scheduled summaries, validated: a new one, or one whose day or time changed, starts at its next time. ProjectManager.</summary>
    Task<Result<ScheduledSummariesDto>> SaveScheduledSummariesAsync(ScheduledSummariesDto schedules);

    /// <summary>«Run now»: marks a schedule due with its last period; who asks for it nudges the engine. A notice when it is not made at
    /// once here (the job off, no recommended LLM, another installation keeps the job), or null. ProjectManager.</summary>
    Task<Result<string>> RunScheduledSummaryNowAsync(Guid scheduleId);

    /// <summary>The job of the scheduled summaries takes the next due one (null: none), with this attempt counted. Only with the job on and
    /// its lease here. Staff.</summary>
    Task<Result<ScheduledSummaryRunDto>> TakeScheduledSummaryAsync(DateTime now);

    /// <summary>How a scheduled summary ended, written by its job: how many are still due. Only with the job on and its lease here. Staff.</summary>
    Task<Result<int>> SaveScheduledSummaryRunAsync(ScheduledSummaryStateDto state, DateTime now);
}
