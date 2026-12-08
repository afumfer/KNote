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
}
