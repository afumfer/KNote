using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Interfaces;

namespace KNote.Service.ServicesCommands;

// The relations KNote suggests (KNote Atlas, stage 3b): see IKntRelationsService and KntRelationsMaintainer.

/// <summary>
/// A run of the suggested relations (B6): only with the job RelationsMaintenance on in the repository and its lease held by this
/// installation (IKntService.JobHost), so a Staff user of the desktop app cannot do it outside the job. Its steps go inside
/// KntAuthorizationBypass: the job, not the user, does them (also the creation of the types of KNote the first time).
/// </summary>
[KntAuthorize(EnumRoles.Staff)]
public class KntRelationsMaintainAsyncCommand : KntCommandServiceBase<RelationsMaintainRequest, Result<RelationsProgressDto>>
{
    public KntRelationsMaintainAsyncCommand(IKntService service, RelationsMaintainRequest request) : base(service, request)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.MaxNotes <= 0)
            result.AddErrorMessage("The limit of the suggested relations is required.");
        return result;
    }

    public override async Task<Result<RelationsProgressDto>> Execute()
    {
        if (await Jobs.RelationsMaintenanceJob.CannotMaintainAsync(Service) is string reason)
        {
            var refused = new Result<RelationsProgressDto>();
            refused.AddErrorMessage(reason);
            return refused;
        }

        using var bypass = KntAuthorizationBypass.Begin(Service, "the suggested relations (RelationsMaintenance)");
        return await KntRelationsMaintainer.RunAsync(Service, Param);
    }
}
