using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model.Dto;
using KNote.Model;
using KNote.Model.Core;
using KNote.Service.Core;

namespace KNote.Service.ServicesCommands;

[KntAuthorize(EnumRoles.Guest)]
public class KntNoteTypeGetAllAsyncCommand : KntCommandServiceBase<Result<List<NoteTypeDto>>>
{
    public KntNoteTypeGetAllAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<NoteTypeDto>>> Execute()
    {
        var result = await Repository.NoteTypes.GetAllAsync();
        foreach (var noteType in result.Entity ?? new())
            KntSystemNotes.Describe(noteType);
        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNoteTypeGetAsyncCommand : KntCommandServiceBase<Guid, Result<NoteTypeDto>>
{
    public KntNoteTypeGetAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<NoteTypeDto>> Execute()
    {
        var result = await Repository.NoteTypes.GetAsync(Param);
        KntSystemNotes.Describe(result.Entity);
        return result;
    }
}

[KntAuthorize(EnumRoles.Admin)]
public class KntNoteTypeSaveAsyncCommand : KntCommandSaveServiceBase<NoteTypeDto, Result<NoteTypeDto>>
{
    public KntNoteTypeSaveAsyncCommand(IKntService service, NoteTypeDto entity) : base(service, entity)
    {

    }

    public override async Task<Result<NoteTypeDto>> Execute()
    {
        var resOld = Param.NoteTypeId == Guid.Empty ? null : await Repository.NoteTypes.GetAsync(Param.NoteTypeId);

        // The types of the system are created only by KNote (KntSystemNotes.EnsureNoteTypeAsync) or with AddSystemTypeAsync, both inside a
        // bypass, and never changed by people.
        if (!KntAuthorizationBypass.IsActive
            && SystemTypes.ReasonNotToSave(resOld?.Entity?.Name, Param.Name, SystemTypes.FindNoteType) is { } reason)
        {
            var refused = new Result<NoteTypeDto>();
            refused.AddErrorMessage(reason);
            return refused;
        }

        if (Param.NoteTypeId == Guid.Empty)
        {
            Param.NoteTypeId = Guid.NewGuid();
            var added = await Repository.NoteTypes.AddAsync(Param);
            if (added.IsValid)
                await NoteAsync(null);
            return added;
        }
        else
        {
            var res = await Repository.NoteTypes.UpdateAsync(Param);
            // Its name is in the fragment of data of its notes.
            if (res.IsValid && resOld.Entity is { } old && old.Name != Param.Name)
                await KntSemanticIndexer.MarkStaleAsync(Service, r => r.MarkStaleByNoteTypeAsync(Param.NoteTypeId));
            if (res.IsValid)
                await NoteAsync(resOld.IsValid ? resOld.Entity : null);
            return res;
        }
    }

    private async Task NoteAsync(NoteTypeDto before) =>
        await KntHistory.NoteStructureAsync(Service, HistoryEntities.NoteType, Param.NoteTypeId, Param.Name,
            StructureChangeDescriber.NoteType(before, Param, await KntHistory.NoteTypeNamesForHistoryAsync(Service)));
}

[KntAuthorize(EnumRoles.Admin)]
public class KntNoteTypeDeleteAsyncCommand : KntCommandServiceBase<Guid, Result<NoteTypeDto>>
{
    public KntNoteTypeDeleteAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<NoteTypeDto>> Execute()
    {
        var result = new Result<NoteTypeDto>();

        var resGetEntity = await Repository.NoteTypes.GetAsync(Param);

        if (!resGetEntity.IsValid)
        {
            result.AddListErrorMessage(resGetEntity.ListErrorMessage);
            return result;
        }

        if (SystemTypes.FindNoteType(resGetEntity.Entity?.Name) != null)
        {
            result.AddErrorMessage(SystemTypes.ProtectedTypeMessage);
            return result;
        }

        // Business rule, checked here instead of letting it surface as a raw FK-constraint DB
        // error: a note type still in use by existing notes can't be deleted. Living in the command
        // (not in a caller like ClientWin's NoteTypeEditorCtrl) means every consumer of this service
        // - ClientWin and Server/Blazor's NoteTypesController alike - gets the same clear message.
        var notesUsingType = await Repository.Notes.GetFilterMinimalAsync(new NotesFilterDto { NoteTypeId = Param });
        if (notesUsingType.IsValid && notesUsingType.Entity?.Count > 0)
        {
            result.AddErrorMessage($"Can't delete this note type: {notesUsingType.Entity.Count} note(s) still use it.");
            return result;
        }

        var resDelEntity = await Repository.NoteTypes.DeleteAsync(Param);
        if (resDelEntity.IsValid)
        {
            result.Entity = resGetEntity.Entity;
            await KntHistory.NoteStructureAsync(Service, HistoryEntities.NoteType, Param, resGetEntity.Entity.Name,
                StructureChangeDescriber.NoteType(resGetEntity.Entity, null, null));
        }
        else
            result.AddListErrorMessage(resDelEntity.ListErrorMessage);

        return result;
    }
}

// A type of the system people use in their own notes (@Template, @Code...), added to the repository when they ask for it; the one it
// already has, if any.
[KntAuthorize(EnumRoles.Admin)]
public class KntNoteTypeAddSystemTypeAsyncCommand : KntCommandServiceBase<string, Result<NoteTypeDto>>
{
    public KntNoteTypeAddSystemTypeAsyncCommand(IKntService service, string name) : base(service, name)
    {

    }

    public override async Task<Result<NoteTypeDto>> Execute()
    {
        var result = new Result<NoteTypeDto>();
        if (SystemTypes.FindNoteType(Param) is not { ForPeople: true } type)
        {
            result.AddErrorMessage(SystemTypes.NotForPeopleMessage);
            return result;
        }

        var resTypes = await Service.NoteTypes.GetAllAsync();
        if (!resTypes.IsValid)
        {
            result.AddListErrorMessage(resTypes.ListErrorMessage);
            return result;
        }
        if (resTypes.Entity?.FirstOrDefault(t => t.Name == type.Name) is { } existing)
        {
            result.Entity = existing;
            return result;
        }

        using (KntAuthorizationBypass.Begin(Service, $"add the note type {type.Name}"))
            return await Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = type.Name, Description = type.Description });
    }
}
