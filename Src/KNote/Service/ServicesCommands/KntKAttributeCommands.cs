using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model.Dto;
using KNote.Model;
using KNote.Model.Core;
using KNote.Repository;
using KNote.Service.Core;
using KNote.Service.Resources;

namespace KNote.Service.ServicesCommands;

[KntAuthorize(EnumRoles.Guest)]
public class KntKAttributesGetAllAsyncCommand : KntCommandServiceBase<Result<List<KAttributeInfoDto>>>
{
    public KntKAttributesGetAllAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<KAttributeInfoDto>>> Execute()
    {
        return await Repository.KAttributes.GetAllAsync();
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntKAttributesGetAllByTypeAsyncCommand : KntCommandServiceBase<Guid?, Result<List<KAttributeInfoDto>>>
{
    public KntKAttributesGetAllByTypeAsyncCommand(IKntService service, Guid? typeId) : base(service, typeId)
    {

    }

    public override async Task<Result<List<KAttributeInfoDto>>> Execute()
    {
        return await Repository.KAttributes.GetAllAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntKAttributesGetAsyncCommand : KntCommandServiceBase<Guid, Result<KAttributeDto>>
{
    public KntKAttributesGetAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<KAttributeDto>> Execute()
    {
        return await Repository.KAttributes.GetAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Admin)]
public class KntKAttributesSaveAsyncCommand : KntCommandSaveServiceBase<KAttributeDto, Result<KAttributeDto>>
{
    public KntKAttributesSaveAsyncCommand(IKntService service, KAttributeDto entity) : base(service, entity)
    {

    }

    public override async Task<Result<KAttributeDto>> Execute()
    {
        var resOld = Param.KAttributeId == Guid.Empty ? null : await Repository.KAttributes.GetAsync(Param.KAttributeId);

        if (!KntAuthorizationBypass.IsActive
            && (await IsOfSystemTypeAsync(Repository, resOld?.Entity?.NoteTypeId) || await IsOfSystemTypeAsync(Repository, Param.NoteTypeId)))
        {
            var refused = new Result<KAttributeDto>();
            refused.AddErrorMessage(SystemTypes.ProtectedAttributeMessage);
            return refused;
        }

        // The DB unique index covers (Name, NoteTypeId) - see ModelBuilderExtensions and
        // KntSchemaUpdater revision 3 - which no longer blocks duplicate Names among *global*
        // attributes (NoteTypeId == null): SQL Server/Sqlite treat each NULL as distinct in a unique
        // index. Checked here instead, only for that one case - attributes scoped to a NoteTypeId
        // stay covered by the DB index.
        if (Param.NoteTypeId == null)
        {
            var resGlobal = await Repository.KAttributes.GetAllIncludeNullTypeAsync(null);
            if (resGlobal.IsValid && resGlobal.Entity.Any(a =>
                    a.KAttributeId != Param.KAttributeId &&
                    string.Equals(a.Name, Param.Name, StringComparison.OrdinalIgnoreCase)))
            {
                var result = new Result<KAttributeDto>();
                result.AddErrorMessage(string.Format(ServiceTexts.KAttribute_AnAttributeNamedAlreadyExists, Param.Name));
                return result;
            }
        }

        if (Param.KAttributeId == Guid.Empty)
        {
            Param.KAttributeId = Guid.NewGuid();
            return await Repository.KAttributes.AddAsync(Param, await PrepareHistoryAsync(null));
        }
        else
        {
            // Its history goes in the transaction of the attribute and its values (H10).
            var res = await Repository.KAttributes.UpdateAsync(Param, await PrepareHistoryAsync(resOld.IsValid ? resOld.Entity : null));
            // Its name is in the fragment of data of the notes that have it.
            if (res.IsValid && resOld.Entity is { } old && old.Name != Param.Name)
                await KntSemanticIndexer.MarkStaleAsync(Service, r => r.MarkStaleByKAttributeAsync(Param.KAttributeId));
            return res;
        }
    }

    private async Task<KLogWriteDto> PrepareHistoryAsync(KAttributeDto before)
    {
        var names = await KntHistory.NoteTypeNamesForHistoryAsync(Service);
        return await KntHistory.PrepareStructureAsync(Service, HistoryEntities.KAttribute, Param.KAttributeId,
            KAttributeTitle(Param, names), StructureChangeDescriber.KAttribute(before, Param, names));
    }

    // KNote depends on the attributes of the types of the system (the provider of a session, the state of a card...).
    internal static async Task<bool> IsOfSystemTypeAsync(IKntRepository repository, Guid? noteTypeId) =>
        noteTypeId is { } id && SystemTypes.FindNoteType((await repository.NoteTypes.GetAsync(id)).Entity?.Name) != null;

    // An attribute is known by its name and, if it is of a note type, the type: «Status (Computer)».
    internal static string KAttributeTitle(KAttributeInfoDto attribute, HistoryNames names) =>
        attribute.NoteTypeId == null ? attribute.Name : $"{attribute.Name} ({names.NoteType(attribute.NoteTypeId)})";
}

[KntAuthorize(EnumRoles.Admin)]
public class KntKAttributesDeleteAsyncCommand : KntCommandServiceBase<Guid, Result<KAttributeInfoDto>>
{
    public KntKAttributesDeleteAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<KAttributeInfoDto>> Execute()
    {
        var result = new Result<KAttributeInfoDto>();

        var resGetEntity = await Service.KAttributes.GetAsync(Param);

        if (!resGetEntity.IsValid)
        {
            result.AddErrors(resGetEntity);
            return result;
        }

        if (await KntKAttributesSaveAsyncCommand.IsOfSystemTypeAsync(Repository, resGetEntity.Entity?.NoteTypeId))
        {
            result.AddErrorMessage(SystemTypes.ProtectedAttributeMessage);
            return result;
        }

        // Business rule, checked here instead of letting it surface as a raw FK-constraint DB
        // error: an attribute still holding values on existing notes can't be deleted. Living in
        // the command (not in a caller like ClientWin's AttributeEditorCtrl) means every consumer
        // of this service - ClientWin and Server/Blazor's AttributesController alike - gets the
        // same clear message. Mirrors KntNoteTypeDeleteAsyncCommand's equivalent check.
        var resCountUsages = await Repository.KAttributes.CountNoteUsagesAsync(Param);
        if (resCountUsages.IsValid && resCountUsages.Entity > 0)
        {
            result.AddErrorMessage(string.Format(ServiceTexts.KAttribute_CanTDeleteThisAttributeNote, resCountUsages.Entity));
            return result;
        }

        var names = await KntHistory.NoteTypeNamesForHistoryAsync(Service);
        var history = await KntHistory.PrepareStructureAsync(Service, HistoryEntities.KAttribute, Param,
            KntKAttributesSaveAsyncCommand.KAttributeTitle(resGetEntity.Entity, names), StructureChangeDescriber.KAttribute(resGetEntity.Entity, null, names));
        var resDelEntity = await Repository.KAttributes.DeleteAsync(Param, history);
        if (resDelEntity.IsValid)
            result.Entity = resGetEntity.Entity;
        else
            result.AddErrors(resDelEntity);

        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntKAttributesTabulatedValuesAsyncCommand : KntCommandServiceBase<Guid, Result<List<KAttributeTabulatedValueDto>>>
{
    public KntKAttributesTabulatedValuesAsyncCommand(IKntService service, Guid attributeId) : base(service, attributeId)
    {

    }

    public override async Task<Result<List<KAttributeTabulatedValueDto>>> Execute()
    {
        return await Repository.KAttributes.GetKAttributeTabulatedValuesAsync(Param);
    }
}