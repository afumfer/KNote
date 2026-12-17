using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

// The knowledge base of KNote Atlas (api/knowledge, stage 5): the section «Knowledge base» (5.4) and its actions. Writing a card is a
// run of the queue of the summaries (ISummaryWebApiService.SummarizeDocumentAsync, Kind KnowledgeCard). cancellationToken (the readings):
// the caller no longer wants the answer.
public interface IKnowledgeWebApiService
{
    Task<Result<KnowledgeBaseDto>> GetBaseAsync(CancellationToken cancellationToken = default);
    Task<Result<KnowledgeSettingsDto>> SaveSettingsAsync(KnowledgeSettingsDto settings);
    Task<Result<NoteDto>> CreateCardAsync(KnowledgeCardNewDto card);
    Task<Result<KnowledgeCardInfoDto>> ArchiveCardAsync(Guid noteId);
    Task<Result<KnowledgeCardInfoDto>> ReactivateCardAsync(Guid noteId);
    Task<Result<KnowledgeCardInfoDto>> KeepCardAsync(Guid noteId);
    Task<Result<KnowledgeCardInfoDto>> KeepEditedCardAsync(Guid noteId);
    Task<Result<KnowledgeCardInfoDto>> MarkContradictionReviewedAsync(KnowledgeContradictionDto contradiction);
    Task<Result<List<KnowledgeReviewItemDto>>> GetCardsToReviewAsync(CancellationToken cancellationToken = default);
    Task<Result<KnowledgeCandidatesDto>> GetCandidatesAsync(CancellationToken cancellationToken = default);
    Task<Result<NoteDto>> AcceptCandidateAsync(KnowledgeCandidateAcceptDto candidate);
    Task<Result<KnowledgeAddedNotesDto>> AddNotesToCardAsync(KnowledgeAddNotesDto notes);
    Task<Result<KnowledgeCandidatesDto>> DismissCandidateAsync(string key);
    Task<Result<KnowledgeCandidateDto>> ProposeCardAsync(KnowledgeCardProposalDto proposal);
}
