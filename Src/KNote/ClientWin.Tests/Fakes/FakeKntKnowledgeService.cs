using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Interfaces;

namespace KNote.ClientWin.Tests.Fakes;

internal class FakeKntKnowledgeService : IKntKnowledgeService
{
    public Func<Task<Result<KnowledgeSettingsDto>>>? GetSettingsAsyncImpl { get; set; }
    public Func<KnowledgeSettingsDto, Task<Result<KnowledgeSettingsDto>>>? SaveSettingsAsyncImpl { get; set; }
    public Func<Task<Result<List<KnowledgeCardInfoDto>>>>? GetCardsAsyncImpl { get; set; }
    public Func<Guid, Task<Result<KnowledgeCardSourcesDto>>>? GetCardSourcesAsyncImpl { get; set; }
    public Func<KnowledgeCardNewDto, Task<Result<NoteDto>>>? CreateCardAsyncImpl { get; set; }
    public Func<KnowledgeCardRequestDto, CancellationToken, Task<Result<KnowledgeCardPreparedDto>>>? PrepareCardAsyncImpl { get; set; }
    public Func<KnowledgeCardSaveDto, Task<Result<NoteDto>>>? SaveCardAsyncImpl { get; set; }
    public Func<KnowledgeMaintenanceTakeDto, CancellationToken, Task<Result<KnowledgeCardDueDto>>>? NextCardToMaintainAsyncImpl { get; set; }
    public Func<KnowledgeCardRequestDto, CancellationToken, Task<Result<KnowledgeCardPreparedDto>>>? PrepareCardToMaintainAsyncImpl { get; set; }
    public Func<KnowledgeCardSaveDto, Task<Result<NoteDto>>>? SaveCardFromMaintenanceAsyncImpl { get; set; }
    public Func<KnowledgeContradictionDto, Task<Result<KnowledgeCardInfoDto>>>? MarkContradictionReviewedAsyncImpl { get; set; }
    public Func<Guid, Task<Result<KnowledgeCardInfoDto>>>? ArchiveCardAsyncImpl { get; set; }
    public Func<Guid, Task<Result<KnowledgeCardInfoDto>>>? ReactivateCardAsyncImpl { get; set; }
    public Func<Guid, Task<Result<KnowledgeCardInfoDto>>>? KeepCardAsyncImpl { get; set; }
    public Func<Guid, Task<Result<KnowledgeCardInfoDto>>>? KeepEditedCardAsyncImpl { get; set; }
    public Func<Task<Result<List<KnowledgeReviewItemDto>>>>? GetCardsToReviewAsyncImpl { get; set; }
    public Func<Task<Result<KnowledgeBaseDto>>>? GetBaseAsyncImpl { get; set; }
    public Func<Task<Result<KnowledgeCandidatesDto>>>? GetCandidatesAsyncImpl { get; set; }
    public Func<KnowledgeCandidateAcceptDto, Task<Result<NoteDto>>>? AcceptCandidateAsyncImpl { get; set; }
    public Func<KnowledgeAddNotesDto, Task<Result<KnowledgeAddedNotesDto>>>? AddNotesToCardAsyncImpl { get; set; }
    public Func<string, Task<Result<KnowledgeCandidatesDto>>>? DismissCandidateAsyncImpl { get; set; }
    public Func<KnowledgeCardProposalDto, Task<Result<KnowledgeCandidateDto>>>? ProposeCardAsyncImpl { get; set; }
    public Func<CancellationToken, Task<Result<KnowledgeDetectionDto>>>? DetectCandidatesAsyncImpl { get; set; }

    public Task<Result<KnowledgeSettingsDto>> GetSettingsAsync() =>
        (GetSettingsAsyncImpl ?? throw new NotSupportedException($"{nameof(GetSettingsAsync)} not configured for this test"))();

    public Task<Result<KnowledgeSettingsDto>> SaveSettingsAsync(KnowledgeSettingsDto settings) =>
        (SaveSettingsAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveSettingsAsync)} not configured for this test"))(settings);

    public Task<Result<List<KnowledgeCardInfoDto>>> GetCardsAsync() =>
        (GetCardsAsyncImpl ?? throw new NotSupportedException($"{nameof(GetCardsAsync)} not configured for this test"))();

    public Task<Result<KnowledgeCardSourcesDto>> GetCardSourcesAsync(Guid noteId) =>
        (GetCardSourcesAsyncImpl ?? throw new NotSupportedException($"{nameof(GetCardSourcesAsync)} not configured for this test"))(noteId);

    public Task<Result<NoteDto>> CreateCardAsync(KnowledgeCardNewDto card) =>
        (CreateCardAsyncImpl ?? throw new NotSupportedException($"{nameof(CreateCardAsync)} not configured for this test"))(card);

    public Task<Result<KnowledgeCardPreparedDto>> PrepareCardAsync(KnowledgeCardRequestDto request, CancellationToken cancellationToken = default) =>
        (PrepareCardAsyncImpl ?? throw new NotSupportedException($"{nameof(PrepareCardAsync)} not configured for this test"))(request, cancellationToken);

    public Task<Result<NoteDto>> SaveCardAsync(KnowledgeCardSaveDto card) =>
        (SaveCardAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveCardAsync)} not configured for this test"))(card);

    public Task<Result<KnowledgeCardDueDto>> NextCardToMaintainAsync(KnowledgeMaintenanceTakeDto take, CancellationToken cancellationToken = default) =>
        (NextCardToMaintainAsyncImpl ?? throw new NotSupportedException($"{nameof(NextCardToMaintainAsync)} not configured for this test"))(take, cancellationToken);

    public Task<Result<KnowledgeCardPreparedDto>> PrepareCardToMaintainAsync(KnowledgeCardRequestDto request, CancellationToken cancellationToken = default) =>
        (PrepareCardToMaintainAsyncImpl ?? throw new NotSupportedException($"{nameof(PrepareCardToMaintainAsync)} not configured for this test"))(request, cancellationToken);

    public Task<Result<NoteDto>> SaveCardFromMaintenanceAsync(KnowledgeCardSaveDto card) =>
        (SaveCardFromMaintenanceAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveCardFromMaintenanceAsync)} not configured for this test"))(card);

    public Task<Result<KnowledgeCardInfoDto>> MarkContradictionReviewedAsync(KnowledgeContradictionDto contradiction) =>
        (MarkContradictionReviewedAsyncImpl ?? throw new NotSupportedException($"{nameof(MarkContradictionReviewedAsync)} not configured for this test"))(contradiction);

    public Task<Result<KnowledgeCardInfoDto>> ArchiveCardAsync(Guid noteId) =>
        (ArchiveCardAsyncImpl ?? throw new NotSupportedException($"{nameof(ArchiveCardAsync)} not configured for this test"))(noteId);

    public Task<Result<KnowledgeCardInfoDto>> ReactivateCardAsync(Guid noteId) =>
        (ReactivateCardAsyncImpl ?? throw new NotSupportedException($"{nameof(ReactivateCardAsync)} not configured for this test"))(noteId);

    public Task<Result<KnowledgeCardInfoDto>> KeepCardAsync(Guid noteId) =>
        (KeepCardAsyncImpl ?? throw new NotSupportedException($"{nameof(KeepCardAsync)} not configured for this test"))(noteId);

    public Task<Result<KnowledgeCardInfoDto>> KeepEditedCardAsync(Guid noteId) =>
        (KeepEditedCardAsyncImpl ?? throw new NotSupportedException($"{nameof(KeepEditedCardAsync)} not configured for this test"))(noteId);

    public Task<Result<List<KnowledgeReviewItemDto>>> GetCardsToReviewAsync() =>
        (GetCardsToReviewAsyncImpl ?? throw new NotSupportedException($"{nameof(GetCardsToReviewAsync)} not configured for this test"))();

    public Task<Result<KnowledgeBaseDto>> GetBaseAsync() =>
        (GetBaseAsyncImpl ?? throw new NotSupportedException($"{nameof(GetBaseAsync)} not configured for this test"))();

    public Task<Result<KnowledgeCandidatesDto>> GetCandidatesAsync() =>
        (GetCandidatesAsyncImpl ?? throw new NotSupportedException($"{nameof(GetCandidatesAsync)} not configured for this test"))();

    public Task<Result<NoteDto>> AcceptCandidateAsync(KnowledgeCandidateAcceptDto candidate) =>
        (AcceptCandidateAsyncImpl ?? throw new NotSupportedException($"{nameof(AcceptCandidateAsync)} not configured for this test"))(candidate);

    public Task<Result<KnowledgeAddedNotesDto>> AddNotesToCardAsync(KnowledgeAddNotesDto notes) =>
        (AddNotesToCardAsyncImpl ?? throw new NotSupportedException($"{nameof(AddNotesToCardAsync)} not configured for this test"))(notes);

    public Task<Result<KnowledgeCandidatesDto>> DismissCandidateAsync(string key) =>
        (DismissCandidateAsyncImpl ?? throw new NotSupportedException($"{nameof(DismissCandidateAsync)} not configured for this test"))(key);

    public Task<Result<KnowledgeCandidateDto>> ProposeCardAsync(KnowledgeCardProposalDto proposal) =>
        (ProposeCardAsyncImpl ?? throw new NotSupportedException($"{nameof(ProposeCardAsync)} not configured for this test"))(proposal);

    public Task<Result<KnowledgeDetectionDto>> DetectCandidatesAsync(CancellationToken cancellationToken = default) =>
        (DetectCandidatesAsyncImpl ?? throw new NotSupportedException($"{nameof(DetectCandidatesAsync)} not configured for this test"))(cancellationToken);
}
