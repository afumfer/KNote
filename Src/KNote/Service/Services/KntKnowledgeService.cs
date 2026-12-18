using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.ServicesCommands;

namespace KNote.Service.Services;

public class KntKnowledgeService : KntServiceBase, IKntKnowledgeService
{
    public KntKnowledgeService(IKntService service) : base(service)
    {

    }

    public async Task<Result<KnowledgeSettingsDto>> GetSettingsAsync() =>
        await ExecuteCommand(new KntKnowledgeGetSettingsAsyncCommand(Service));

    public async Task<Result<KnowledgeSettingsDto>> SaveSettingsAsync(KnowledgeSettingsDto settings) =>
        await ExecuteCommand(new KntKnowledgeSaveSettingsAsyncCommand(Service, settings));

    public async Task<Result<KnowledgeBaseDto>> GetBaseAsync() =>
        await ExecuteCommand(new KntKnowledgeGetBaseAsyncCommand(Service));

    public async Task<Result<List<KnowledgeCardInfoDto>>> GetCardsAsync() =>
        await ExecuteCommand(new KntKnowledgeGetCardsAsyncCommand(Service));

    public async Task<Result<KnowledgeCardSourcesDto>> GetCardSourcesAsync(Guid noteId) =>
        await ExecuteCommand(new KntKnowledgeGetCardSourcesAsyncCommand(Service, noteId));

    public async Task<Result<NoteDto>> CreateCardAsync(KnowledgeCardNewDto card) =>
        await ExecuteCommand(new KntKnowledgeCreateCardAsyncCommand(Service, card));

    public async Task<Result<KnowledgeCardPreparedDto>> PrepareCardAsync(KnowledgeCardRequestDto request, CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntKnowledgePrepareCardAsyncCommand(Service, request, cancellationToken));

    public async Task<Result<NoteDto>> SaveCardAsync(KnowledgeCardSaveDto card) =>
        await ExecuteCommand(new KntKnowledgeSaveCardAsyncCommand(Service, card));

    public async Task<Result<KnowledgeCardDueDto>> NextCardToMaintainAsync(KnowledgeMaintenanceTakeDto take, CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntKnowledgeNextCardToMaintainAsyncCommand(Service, take, cancellationToken));

    public async Task<Result<KnowledgeCardPreparedDto>> PrepareCardToMaintainAsync(KnowledgeCardRequestDto request, CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntKnowledgePrepareCardToMaintainAsyncCommand(Service, request, cancellationToken));

    public async Task<Result<NoteDto>> SaveCardFromMaintenanceAsync(KnowledgeCardSaveDto card) =>
        await ExecuteCommand(new KntKnowledgeSaveCardFromMaintenanceAsyncCommand(Service, card));

    public async Task<Result<KnowledgeCardInfoDto>> MarkContradictionReviewedAsync(KnowledgeContradictionDto contradiction) =>
        await ExecuteCommand(new KntKnowledgeMarkContradictionReviewedAsyncCommand(Service, contradiction));

    public async Task<Result<KnowledgeCardInfoDto>> ArchiveCardAsync(Guid noteId) =>
        await ExecuteCommand(new KntKnowledgeArchiveCardAsyncCommand(Service, noteId));

    public async Task<Result<KnowledgeCardInfoDto>> ReactivateCardAsync(Guid noteId) =>
        await ExecuteCommand(new KntKnowledgeReactivateCardAsyncCommand(Service, noteId));

    public async Task<Result<KnowledgeCardInfoDto>> KeepCardAsync(Guid noteId) =>
        await ExecuteCommand(new KntKnowledgeKeepCardAsyncCommand(Service, noteId));

    public async Task<Result<KnowledgeCardInfoDto>> KeepEditedCardAsync(Guid noteId) =>
        await ExecuteCommand(new KntKnowledgeKeepEditedCardAsyncCommand(Service, noteId));

    public async Task<Result<List<KnowledgeReviewItemDto>>> GetCardsToReviewAsync() =>
        await ExecuteCommand(new KntKnowledgeGetCardsToReviewAsyncCommand(Service));

    public async Task<Result<KnowledgeCandidatesDto>> GetCandidatesAsync() =>
        await ExecuteCommand(new KntKnowledgeGetCandidatesAsyncCommand(Service));

    public async Task<Result<NoteDto>> AcceptCandidateAsync(KnowledgeCandidateAcceptDto candidate) =>
        await ExecuteCommand(new KntKnowledgeAcceptCandidateAsyncCommand(Service, candidate));

    public async Task<Result<KnowledgeAddedNotesDto>> AddNotesToCardAsync(KnowledgeAddNotesDto notes) =>
        await ExecuteCommand(new KntKnowledgeAddNotesToCardAsyncCommand(Service, notes));

    public async Task<Result<KnowledgeCandidatesDto>> DismissCandidateAsync(string key) =>
        await ExecuteCommand(new KntKnowledgeDismissCandidateAsyncCommand(Service, key));

    public async Task<Result<KnowledgeCandidateDto>> ProposeCardAsync(KnowledgeCardProposalDto proposal) =>
        await ExecuteCommand(new KntKnowledgeProposeCardAsyncCommand(Service, proposal));

    public async Task<Result<KnowledgeDetectionDto>> DetectCandidatesAsync(CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntKnowledgeDetectCandidatesAsyncCommand(Service, cancellationToken));
}
