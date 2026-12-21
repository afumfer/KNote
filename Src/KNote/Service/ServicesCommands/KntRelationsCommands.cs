using System;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.Resources;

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
            result.AddErrorMessage(ServiceTexts.Relations_TheLimitOfTheSuggestedRelations);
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

/// <summary>B9, B10: the group «Suggested by KNote» of a note (KntSuggestedRelations.GetAsync).</summary>
[KntAuthorize(EnumRoles.Guest)]
public class KntRelationsGetSuggestedAsyncCommand : KntCommandServiceBase<Guid, Result<NoteSuggestionsDto>>
{
    private readonly CancellationToken _cancellationToken;

    public KntRelationsGetSuggestedAsyncCommand(IKntService service, Guid noteId, CancellationToken cancellationToken) : base(service, noteId)
    {
        _cancellationToken = cancellationToken;
    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == Guid.Empty)
            result.AddErrorMessage(ServiceTexts.Relations_TheNoteIsRequired);
        return result;
    }

    public override Task<Result<NoteSuggestionsDto>> Execute() => KntSuggestedRelations.GetAsync(Service, Param, _cancellationToken);
}

/// <summary>B15: the graph of a note: its relations and, asked for, the ones of its neighbours (KntRelationGraph.GetAsync).</summary>
[KntAuthorize(EnumRoles.Guest)]
public class KntRelationsGetGraphAsyncCommand : KntCommandServiceBase<RelationGraphRequest, Result<RelationGraphDto>>
{
    private readonly CancellationToken _cancellationToken;

    public KntRelationsGetGraphAsyncCommand(IKntService service, RelationGraphRequest request, CancellationToken cancellationToken) : base(service, request)
    {
        _cancellationToken = cancellationToken;
    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.NoteId == Guid.Empty)
            result.AddErrorMessage(ServiceTexts.Relations_TheNoteIsRequired);
        return result;
    }

    public override Task<Result<RelationGraphDto>> Execute() => KntRelationGraph.GetAsync(Service, Param, _cancellationToken);
}

/// <summary>B11: a suggestion confirmed as a relation of the person, on the pair of notes (KntSuggestedRelations.ConfirmAsync).</summary>
[KntAuthorize(EnumRoles.Staff)]
public class KntRelationsConfirmAsyncCommand : KntCommandServiceBase<RelationConfirmDto, Result<TraceNoteDto>>
{
    public KntRelationsConfirmAsyncCommand(IKntService service, RelationConfirmDto request) : base(service, request)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null)
            result.AddErrorMessage(ServiceTexts.Relations_TheSuggestionToConfirmIsRequired);
        return result;
    }

    public override Task<Result<TraceNoteDto>> Execute() => KntSuggestedRelations.ConfirmAsync(Service, Param);
}

/// <summary>B12: a suggestion dismissed, the whole pair of notes (KntSuggestedRelations.DismissAsync).</summary>
[KntAuthorize(EnumRoles.Staff)]
public class KntRelationsDismissAsyncCommand : KntCommandServiceBase<RelationPairDto, Result>
{
    public KntRelationsDismissAsyncCommand(IKntService service, RelationPairDto pair) : base(service, pair)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null)
            result.AddErrorMessage(ServiceTexts.Relations_TheSuggestionToDismissIsRequired);
        return result;
    }

    public override Task<Result> Execute() => KntSuggestedRelations.DismissAsync(Service, Param);
}
