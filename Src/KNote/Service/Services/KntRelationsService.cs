using System;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.ServicesCommands;

namespace KNote.Service.Services;

public class KntRelationsService : KntServiceBase, IKntRelationsService
{
    public KntRelationsService(IKntService service) : base(service)
    {

    }

    public async Task<Result<RelationsProgressDto>> MaintainAsync(RelationsMaintainRequest request) =>
        await ExecuteCommand(new KntRelationsMaintainAsyncCommand(Service, request));

    public async Task<Result<NoteSuggestionsDto>> GetSuggestedAsync(Guid noteId, CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntRelationsGetSuggestedAsyncCommand(Service, noteId, cancellationToken));

    public async Task<Result<RelationGraphDto>> GetGraphAsync(RelationGraphRequest request, CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntRelationsGetGraphAsyncCommand(Service, request, cancellationToken));

    public async Task<Result<TraceNoteDto>> ConfirmAsync(RelationConfirmDto request) =>
        await ExecuteCommand(new KntRelationsConfirmAsyncCommand(Service, request));

    public async Task<Result> DismissAsync(RelationPairDto pair) =>
        await ExecuteCommand(new KntRelationsDismissAsyncCommand(Service, pair));
}
