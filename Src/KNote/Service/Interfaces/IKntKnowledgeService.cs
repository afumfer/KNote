using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Service.Interfaces;

/// <summary>
/// The knowledge base of KNote Atlas (stage 5): its cards, notes of KNote that say what the notes of the repository say about a subject.
/// The AI writes them in KNote.Ai (AiKnowledgeWriter, a kind of the jobs of the summaries); here, what it reads and how they are kept.
/// </summary>
public interface IKntKnowledgeService
{
    /// <summary>The settings of the knowledge base (K36): its defaults if they were never saved. Guest.</summary>
    Task<Result<KnowledgeSettingsDto>> GetSettingsAsync();

    /// <summary>The settings saved, validated and noted with their values. ProjectManager.</summary>
    Task<Result<KnowledgeSettingsDto>> SaveSettingsAsync(KnowledgeSettingsDto settings);

    /// <summary>The section «Knowledge base» (5.4): the cards by name, the classes of the profile, the settings and the catalog. Guest.</summary>
    Task<Result<KnowledgeBaseDto>> GetBaseAsync();

    /// <summary>The cards of the repository, by name. Guest.</summary>
    Task<Result<List<KnowledgeCardInfoDto>>> GetCardsAsync();

    /// <summary>The sources of a card changed or deleted since it was written (stage 6, L4), for who reads it: the assistant. Guest.</summary>
    Task<Result<KnowledgeCardSourcesDto>> GetCardSourcesAsync(Guid noteId);

    /// <summary>A new card, empty (K1): its name unique among the cards, its classes and the notes to start from. ProjectManager.</summary>
    Task<Result<NoteDto>> CreateCardAsync(KnowledgeCardNewDto card);

    /// <summary>A card ready to be written (K15, «Write now»): its sources found and read, without the AI. ProjectManager.</summary>
    Task<Result<KnowledgeCardPreparedDto>> PrepareCardAsync(KnowledgeCardRequestDto request, CancellationToken cancellationToken = default);

    /// <summary>A card written by the AI kept in its note, «People's notes» as it is (K4-K7). ProjectManager.</summary>
    Task<Result<NoteDto>> SaveCardAsync(KnowledgeCardSaveDto card);

    /// <summary>
    /// The next card the maintenance of the base works with (K14, K16, K19), or none: never written, or something of it changed since it
    /// was written; one with no source left is archived here, without the AI. Staff, only with the job on and its lease here.
    /// </summary>
    Task<Result<KnowledgeCardDueDto>> NextCardToMaintainAsync(KnowledgeMaintenanceTakeDto take, CancellationToken cancellationToken = default);

    /// <summary>PrepareCardAsync for the maintenance: Staff, only with the job on and its lease here, never «Rewrite».</summary>
    Task<Result<KnowledgeCardPreparedDto>> PrepareCardToMaintainAsync(KnowledgeCardRequestDto request, CancellationToken cancellationToken = default);

    /// <summary>SaveCardAsync for the maintenance: Staff, only with the job on and its lease here, never «Rewrite».</summary>
    Task<Result<NoteDto>> SaveCardFromMaintenanceAsync(KnowledgeCardSaveDto card);

    /// <summary>A contradiction of a card marked as reviewed (K18): it leaves «To review» while its notes don't change. ProjectManager.</summary>
    Task<Result<KnowledgeCardInfoDto>> MarkContradictionReviewedAsync(KnowledgeContradictionDto contradiction);

    /// <summary>A card archived (K19): not brought up to date, searched and cited the same. ProjectManager.</summary>
    Task<Result<KnowledgeCardInfoDto>> ArchiveCardAsync(Guid noteId);

    /// <summary>An archived card active again (K19). ProjectManager.</summary>
    Task<Result<KnowledgeCardInfoDto>> ReactivateCardAsync(Guid noteId);

    /// <summary>«Keep» for the proposal to archive a card (K19): not proposed again for 12 months. ProjectManager.</summary>
    Task<Result<KnowledgeCardInfoDto>> KeepCardAsync(Guid noteId);

    /// <summary>«Keep as edited» for a card edited by hand (K7): out of «To review» while nobody edits it again. ProjectManager.</summary>
    Task<Result<KnowledgeCardInfoDto>> KeepEditedCardAsync(Guid noteId);

    /// <summary>«To review» (K7, K18, K19): cards edited by hand, contradictions not reviewed and proposals to archive.</summary>
    Task<Result<List<KnowledgeReviewItemDto>>> GetCardsToReviewAsync();

    /// <summary>The candidates (K9): the subjects the last detection found and the ones people proposed. Guest.</summary>
    Task<Result<KnowledgeCandidatesDto>> GetCandidatesAsync();

    /// <summary>A candidate accepted (K12): its card, empty, with its notes to start from. ProjectManager.</summary>
    Task<Result<NoteDto>> AcceptCandidateAsync(KnowledgeCandidateAcceptDto candidate);

    /// <summary>«Add to a card…» (5.5c): the notes of a candidate or of a saved extraction added to a card, that reads them the next time it
    /// is written; the candidate leaves the list. ProjectManager.</summary>
    Task<Result<KnowledgeAddedNotesDto>> AddNotesToCardAsync(KnowledgeAddNotesDto notes);

    /// <summary>A candidate dismissed (K12), by its key: not found again. The ones left. ProjectManager.</summary>
    Task<Result<KnowledgeCandidatesDto>> DismissCandidateAsync(string key);

    /// <summary>«Propose as knowledge card» (K13): a candidate from a saved extraction or from the notes of a conversation with the assistant (L9). Staff.</summary>
    Task<Result<KnowledgeCandidateDto>> ProposeCardAsync(KnowledgeCardProposalDto proposal);

    /// <summary>
    /// The detection of candidates (K10, K11), without the AI: Staff, only with the job on and its lease here, once a day at most.
    /// Canceled, it says so and nothing is written.
    /// </summary>
    Task<Result<KnowledgeDetectionDto>> DetectCandidatesAsync(CancellationToken cancellationToken = default);
}
