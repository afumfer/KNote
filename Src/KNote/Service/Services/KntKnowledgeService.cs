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

    public async Task<Result<List<KnowledgeCardInfoDto>>> GetCardsAsync() =>
        await ExecuteCommand(new KntKnowledgeGetCardsAsyncCommand(Service));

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
}
