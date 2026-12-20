using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using KNote.Model.Dto;
using KNote.Model;
using KNote.Model.Core;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;

namespace KNote.Service.ServicesCommands;

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetAllAsyncCommand : KntCommandServiceBase<Result<List<NoteInfoDto>>>
{
    public KntNotesGetAllAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<NoteInfoDto>>> Execute()
    {
        return await Repository.Notes.GetAllAsync();
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetMinimalAllAsyncCommand : KntCommandServiceBase<Result<List<NoteMinimalDto>>>
{
    public KntNotesGetMinimalAllAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<NoteMinimalDto>>> Execute()
    {
        return await Repository.Notes.GetAllMinimalAsync();
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesHomeAllAsyncCommand : KntCommandServiceBase<Result<List<NoteInfoDto>>>
{
    public KntNotesHomeAllAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<NoteInfoDto>>> Execute()
    {
        return await Repository.Notes.HomeNotesAsync();
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesHomeFolderAsyncCommand : KntCommandServiceBase<Guid, Result<List<NoteInfoDto>>>
{
    public KntNotesHomeFolderAsyncCommand(IKntService service, Guid folderId) : base(service, folderId)
    {

    }

    public override async Task<Result<List<NoteInfoDto>>> Execute()
    {
        // Home or one of the folders directly inside it: the Web shows them without signing in, so this must
        // not read any other folder.
        var resHome = await Repository.Folders.GetHomeAsync();
        var homeId = resHome.Entity?.FolderId;
        if (homeId == null || (Param != homeId && (await Repository.Folders.GetAsync(Param)).Entity?.ParentId != homeId))
        {
            var result = new Result<List<NoteInfoDto>>();
            result.AddErrorMessage("The folder is not one of the folders of Home.");
            return result;
        }

        return await Repository.Notes.HomeNotesAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetAsyncCommand : KntCommandServiceBase<Guid, Result<NoteDto>>
{
    public KntNotesGetAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<NoteDto>> Execute()
    {
        return await Repository.Notes.GetAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetByNumberAsyncCommand : KntCommandServiceBase<int, Result<NoteDto>>
{
    public KntNotesGetByNumberAsyncCommand(IKntService service, int id) : base(service, id)
    {

    }

    public override async Task<Result<NoteDto>> Execute()
    {
        return await Repository.Notes.GetAsync(Param);
    }
}

// The note a citation (#123) points to: its number is all there is, and the numbers are consecutive, so going through them
// must not lead to the system notes (other users' AI conversations). No entity: the note does not exist or is one of them.
[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetCitedNoteAsyncCommand : KntCommandServiceBase<int, Result<NoteMinimalDto>>
{
    public KntNotesGetCitedNoteAsyncCommand(IKntService service, int noteNumber) : base(service, noteNumber)
    {

    }

    public override async Task<Result<NoteMinimalDto>> Execute()
    {
        var result = new Result<NoteMinimalDto>();

        // The repositories answer "Entity not found" as an error (a failure of the database is an exception).
        var resNote = await Repository.Notes.GetAsync(Param);
        if (resNote.IsValid && resNote.Entity != null && !KntConst.IsSystemNoteType(resNote.Entity.NoteTypeDto?.Name))
            result.Entity = resNote.Entity.GetSimpleDto<NoteMinimalDto>();
        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetExtendedAsyncCommand : KntCommandServiceBase<Guid, Result<NoteExtendedDto>>
{
    public KntNotesGetExtendedAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<NoteExtendedDto>> Execute()
    {
        var result = new Result<NoteExtendedDto>();

        // None of these six depend on each other's result - each only needs Param (the note id) -
        // so they run concurrently instead of one round trip at a time. Safe because every
        // repository call opens (and closes) its own connection/DbContext: KntRepositoryFactory.Create
        // is the only place IKntRepository is constructed anywhere in the app, and it never uses the
        // singleton-connection constructor, so there is no shared mutable connection/context across
        // these calls to race on.
        var noteTask = Service.Notes.GetAsync(Param);
        var resourcesTask = Service.Notes.GetResourcesAsync(Param);
        var tasksTask = Service.Notes.GetNoteTasksAsync(Param);
        var messagesTask = Service.Notes.GetMessagesAsync(Param);
        var traceNotesFromTask = Service.Notes.GetTraceNotesFromAsync(Param);
        var traceNotesToTask = Service.Notes.GetTraceNotesToAsync(Param);

        await Task.WhenAll(noteTask, resourcesTask, tasksTask, messagesTask, traceNotesFromTask, traceNotesToTask);

        var entity = noteTask.Result.Entity.GetSimpleDto<NoteExtendedDto>();
        entity.Resources = resourcesTask.Result.Entity;
        entity.Tasks = tasksTask.Result.Entity;
        entity.Messages = messagesTask.Result.Entity;
        entity.TraceNotesFrom = traceNotesFromTask.Result.Entity;
        entity.TraceNotesTo = traceNotesToTask.Result.Entity;

        result.Entity = entity;
        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetByFolderAsyncCommand : KntCommandServiceBase<Guid, Result<List<NoteInfoDto>>>
{
    public KntNotesGetByFolderAsyncCommand(IKntService service, Guid folderId) : base(service, folderId)
    {

    }

    public override async Task<Result<List<NoteInfoDto>>> Execute()
    {
        return await Repository.Notes.GetByFolderAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetMinimalByFolderAsyncCommand : KntCommandServiceBase<Guid, Result<List<NoteMinimalDto>>>
{
    public KntNotesGetMinimalByFolderAsyncCommand(IKntService service, Guid folderId) : base(service, folderId)
    {

    }

    public override async Task<Result<List<NoteMinimalDto>>> Execute()
    {
        return await Repository.Notes.GetByFolderMinimalAsync(Param);
    }
}


[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetFilterAsyncCommand : KntCommandServiceBase<NotesFilterDto, Result<List<NoteInfoDto>>>
{
    public KntNotesGetFilterAsyncCommand(IKntService service, NotesFilterDto notesFilter) : base(service, notesFilter)
    {

    }

    public override async Task<Result<List<NoteInfoDto>>> Execute()
    {
        await KntNotesQueries.PrepareAsync(Service, Param);
        return await Repository.Notes.GetFilterAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetMinimalFilterAsyncCommand : KntCommandServiceBase<NotesFilterDto, Result<List<NoteMinimalDto>>>
{
    public KntNotesGetMinimalFilterAsyncCommand(IKntService service, NotesFilterDto notesFilter) : base(service, notesFilter)
    {

    }

    public override async Task<Result<List<NoteMinimalDto>>> Execute()
    {
        await KntNotesQueries.PrepareAsync(Service, Param);
        return await Repository.Notes.GetFilterMinimalAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetSearchAsyncCommand : KntCommandServiceBase<NotesSearchDto, Result<List<NoteInfoDto>>>
{
    public KntNotesGetSearchAsyncCommand(IKntService service, NotesSearchDto notesSearch) : base(service, notesSearch)
    {

    }

    public override async Task<Result<List<NoteInfoDto>>> Execute()
    {
        await KntNotesQueries.PrepareAsync(Service, Param);
        return await Repository.Notes.GetSearchAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetMinimalSearchAsyncCommand : KntCommandServiceBase<NotesSearchDto, Result<List<NoteMinimalDto>>>
{
    public KntNotesGetMinimalSearchAsyncCommand(IKntService service, NotesSearchDto notesSearch) : base(service, notesSearch)
    {

    }

    public override async Task<Result<List<NoteMinimalDto>>> Execute()
    {
        await KntNotesQueries.PrepareAsync(Service, Param);
        return await Repository.Notes.GetSearchMinimalAsync(Param);
    }
}

// KNote Atlas, stage 6 (L10-L12): what could be tidied up in the repository (KntHygiene); nothing is written.
[KntAuthorize(EnumRoles.Staff)]
public class KntNotesGetHygieneReportAsyncCommand : KntCommandServiceBase<int, Result<HygieneReportDto>>
{
    public KntNotesGetHygieneReportAsyncCommand(IKntService service, int maxItems) : base(service, maxItems)
    {

    }

    public override Task<Result<HygieneReportDto>> Execute() => KntHygiene.GetAsync(Service, DateTime.Now, Param);
}

// What the Service leaves out of the searches and the filters of the notes:
// - KNote Atlas, stage 4 (D18): searching in the resources of the notes, the ones of the system notes (the attachments of the
//   conversations of the assistant, the images of the chat room), so that the option finds nothing inside them (§ 7).
// - The saved filters (IKntSavedFilterService): the note of a filter has its same words, so it would always be in its own results. They are
//   seen by their note type, or in a folder.
internal static class KntNotesQueries
{
    public static async Task PrepareAsync(IKntService service, NotesSearchDto search)
    {
        if (search == null)
            return;
        if (search.SearchInResources)
            search.ResourcesExcludedNoteTypeIds = await KntSystemNotes.GetSystemNoteTypeIdsAsync(service.Repository);
        search.ExcludeNoteTypeIds = await WithoutSavedFiltersAsync(service, search.ExcludeNoteTypeIds);
    }

    public static async Task PrepareAsync(IKntService service, NotesFilterDto filter)
    {
        if (filter == null)
            return;
        if (filter.SearchInResources && !string.IsNullOrEmpty(filter.Description))
            filter.ResourcesExcludedNoteTypeIds = await KntSystemNotes.GetSystemNoteTypeIdsAsync(service.Repository);
        if (filter.NoteTypeId == null && filter.FolderId == null)
            filter.ExcludeNoteTypeIds = await WithoutSavedFiltersAsync(service, filter.ExcludeNoteTypeIds);
    }

    private static async Task<List<Guid>> WithoutSavedFiltersAsync(IKntService service, List<Guid> excluded)
    {
        var noteType = (await service.Repository.NoteTypes.GetAllAsync()).Entity?.FirstOrDefault(t => t.Name == KntConst.SavedFilterTag);
        return noteType == null ? excluded : (excluded ?? new()).Union(new[] { noteType.NoteTypeId }).ToList();
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesNewAsyncCommand : KntCommandServiceBase<NoteInfoDto, Result<NoteDto>>
{
    public KntNotesNewAsyncCommand(IKntService service, NoteInfoDto entityInfo) : base(service, entityInfo)
    {

    }

    public override async Task<Result<NoteDto>> Execute()
    {
        return await Repository.Notes.NewAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesNewExtendedAsyncCommand : KntCommandServiceBase<NoteInfoDto, Result<NoteExtendedDto>>
{
    public KntNotesNewExtendedAsyncCommand(IKntService service, NoteInfoDto entityInfo) : base(service, entityInfo)
    {

    }

    public override async Task<Result<NoteExtendedDto>> Execute()
    {
        var result = new Result<NoteExtendedDto>();

        var entity = (await Repository.Notes.NewAsync(Param)).Entity.GetSimpleDto<NoteExtendedDto>();

        result.Entity = entity;
        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesSaveAsyncCommand : KntCommandSaveServiceBase<NoteDto, Result<NoteDto>>
{
    private readonly bool UpdateStatus;
    public KntNotesSaveAsyncCommand(IKntService service, NoteDto entity, bool updateStatus = true) : base(service, entity)
    {
        UpdateStatus = updateStatus;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var res = await SaveAsync();
        // KNote Atlas, stage 5 (K1): the classes of a profile saved go to the list of the attribute of the cards (only if they exist).
        if (res.IsValid)
            await KntKnowledgeNotes.AfterProfileSavedAsync(Service, Param.NoteTypeId);
        return res;
    }

    private async Task<Result<NoteDto>> SaveAsync()
    {
        Result<NoteDto> res;

        var stored = Param.NoteId == Guid.Empty ? null : (await Repository.Notes.GetAsync(Param.NoteId)).Entity;

        // KNote Atlas: the notes of its context only by ProjectManager and Admin (the type it gets and the one it had).
        var previousTypeId = stored?.NoteTypeId;
        if (!await KntAtlasNotes.CanWriteAsync(Service, Param.NoteTypeId, previousTypeId))
        {
            res = new Result<NoteDto>();
            res.AddErrorMessage(KntAtlasNotes.NotAllowedMessage);
            return res;
        }

        // The history (03-Historial.md): the row of the change goes with it, in its transaction; nothing if only its status changed.
        KLogWriteDto history;

        if (Param.NoteId == Guid.Empty)
        {
            Param.NoteId = Guid.NewGuid();
            history = await KntHistory.PrepareSaveAsync(Service, null, Param);
            res = await Repository.Notes.AddAsync(Param, history);
            if (res.IsValid)
                KntSemanticIndexer.NoteAdded(Service);
            return res;
        }
        else
        {
            if (UpdateStatus)
            {
                Param.InternalTags = Service.Notes.UtilGetNoteStatus((await Service.Notes.GetNoteTasksAsync(Param.NoteId)).Entity, (await Service.Notes.GetMessagesAsync(Param.NoteId)).Entity);
            }

            if (stored == null)
            {
                history = await KntHistory.PrepareSaveAsync(Service, null, Param);
                res = await Repository.Notes.AddAsync(Param, history);
                if (res.IsValid)
                    KntSemanticIndexer.NoteAdded(Service);
            }
            else
            {
                // Modified only if its own data changed against what is stored, whatever the editor marked (KNote Atlas,
                // stage 2, D6): its status, its tasks, alarms, resources or relations alone keep its date.
                var changedField = NoteChangeRules.ChangedField(stored, Param);
                if (changedField != null)
                    Service.Logger?.LogTrace("Note {noteNumber} modified: its {field} changed", stored.NoteNumber, changedField);
                else
                    Param.ModificationDateTime = stored.ModificationDateTime;

                history = changedField == null ? null : await KntHistory.PrepareSaveAsync(Service, stored, Param);
                res = await Repository.Notes.UpdateAsync(Param, keepModificationDate: changedField == null, history);
                if (res.IsValid)
                {
                    await KntHistory.AfterChangeAsync(Service, Param.NoteId, history);
                    await KntSemanticIndexer.MarkStaleAsync(Service, Param.NoteId);
                }
            }

            return res;
        }
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesSaveExtendedAsyncCommand : KntCommandSaveServiceBase<NoteExtendedDto, Result<NoteExtendedDto>>
{    
    public KntNotesSaveExtendedAsyncCommand(IKntService service, NoteExtendedDto entity) : base(service, entity)
    {        
    }

    public override async Task<Result<NoteExtendedDto>> Execute()
    {
        var result = new Result<NoteExtendedDto>();

        Param.InternalTags = Service.Notes.UtilGetNoteStatus(Param.Tasks, Param.Messages);

        // Whether it is «modified» (its date) is decided by KntNotesSaveAsyncCommand against what is stored.
        if (Param.IsDirty())
        {
            var resNote = await Service.Notes.SaveAsync(Param.GetSimpleDto<NoteDto>(), false);
            result.Entity = resNote.Entity.GetSimpleDto<NoteExtendedDto>();
        }
        else
            result.Entity = Param;

        var noteEdited = result.Entity;

        foreach (var item in Param.Messages)
        {
            if (item.IsDeleted())
            {
                var res = await Service.Notes.DeleteMessageAsync(item.KMessageId);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
            }
            else if (item.IsDirty())
            {
                if (item.NoteId == Guid.Empty)
                    item.NoteId = noteEdited.NoteId;
                var res = await Service.Notes.SaveMessageAsync(item, true);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
                else
                    result.Entity.Messages.Add(Saved(res.Entity));
            }
            else
                result.Entity.Messages.Add(item);
        }
        Param.Messages.RemoveAll(m => m.IsDeleted());

        foreach (var item in Param.Resources)
        {
            if (item.IsDeleted())
            {
                var res = await Service.Notes.DeleteResourceAsync(item.ResourceId);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
            }
            else if (item.IsDirty())
            {
                if (item.NoteId == Guid.Empty)
                    item.NoteId = noteEdited.NoteId;
                var res = await Service.Notes.SaveResourceAsync(item, true);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
                else
                    result.Entity.Resources.Add(Saved(res.Entity));
            }
            else
                result.Entity.Resources.Add(item);
        }
        Param.Resources.RemoveAll(r => r.IsDeleted());

        foreach (var item in Param.Tasks)
        {
            if (item.IsDeleted())
            {
                var res = await Service.Notes.DeleteNoteTaskAsync(item.NoteTaskId);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
            }
            else if (item.IsDirty())
            {
                if (item.NoteId == Guid.Empty)
                    item.NoteId = noteEdited.NoteId;
                var res = await Service.Notes.SaveNoteTaskAsync(item, true);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
                else
                    result.Entity.Tasks.Add(Saved(res.Entity));
            }
            else
                result.Entity.Tasks.Add(item);

        }
        Param.Tasks.RemoveAll(t => t.IsDeleted());

        foreach (var item in Param.TraceNotesFrom) // incoming relations: this note is ToId
        {
            if (item.IsDeleted())
            {
                var res = await Service.Notes.DeleteTraceNoteAsync(item.TraceNoteId);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
            }
            else if (item.IsDirty())
            {
                if (item.ToId == Guid.Empty)
                    item.ToId = noteEdited.NoteId;
                var res = await Service.Notes.SaveTraceNoteAsync(item, true);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
                else
                    result.Entity.TraceNotesFrom.Add(Saved(res.Entity));
            }
            else
                result.Entity.TraceNotesFrom.Add(item);
        }
        Param.TraceNotesFrom.RemoveAll(t => t.IsDeleted());

        foreach (var item in Param.TraceNotesTo) // outgoing relations: this note is FromId
        {
            if (item.IsDeleted())
            {
                var res = await Service.Notes.DeleteTraceNoteAsync(item.TraceNoteId);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
            }
            else if (item.IsDirty())
            {
                if (item.FromId == Guid.Empty)
                    item.FromId = noteEdited.NoteId;
                var res = await Service.Notes.SaveTraceNoteAsync(item, true);
                if (!res.IsValid)
                    result.AddListErrorMessage(res.ListErrorMessage);
                else
                    result.Entity.TraceNotesTo.Add(Saved(res.Entity));
            }
            else
                result.Entity.TraceNotesTo.Add(item);
        }
        Param.TraceNotesTo.RemoveAll(t => t.IsDeleted());

        // Send note to message Broker

        if (Param.Tags?.Contains(KntConst.TagForMerging) == true)
        {
            // The other installation saves the resources from their content: the note's resources are read without it.
            foreach (var resource in Param.Resources.Where(r => !r.ContentInDB && r.ContentArrayBytes == null))
                Service.Notes.UtilManageResourceContent(resource);
            Service.PublishNoteInMessageBroker(Param);
        }

        return result;
    }

    // An item saved is no longer new, whatever the ORM: Dapper gives back the object it saved, and the desktop editor marks its new
    // items with SetIsNew(true). Kept new, the editor saw the note always changed, deleting the item only took it out of the list
    // and «Save the note first» never went away for a document already saved.
    private static T Saved<T>(T item) where T : SmartModelDtoBase
    {
        item?.SetIsNew(false);
        return item;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesDeleteAsyncCommand : KntCommandServiceBase<Guid, Result<NoteDto>>
{
    public KntNotesDeleteAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        if (!await KntAtlasNotes.CanWriteNoteAsync(Service, Param))
        {
            result.AddErrorMessage(KntAtlasNotes.NotAllowedMessage);
            return result;
        }

        var resGetEntity = await Service.Notes.GetAsync(Param);

        if (resGetEntity.IsValid)
        {
            // The history keeps its last version (the trash), in the transaction of the delete; also there, its relations of KNote
            // (stage 3b, B2: the readings of always do not give the suggested ones, so they are not deleted one by one before).
            var history = await KntHistory.PrepareDeleteAsync(Service, resGetEntity.Entity);
            var resDelEntity = await Repository.Notes.DeleteAsync(Param, history, await KntRelationTypes.KNoteTypeIdsAsync(Service));
            if (resDelEntity.IsValid)
            {
                result.Entity = resGetEntity.Entity;
                await KntHistory.AfterDeleteAsync(Service, history);
            }
            else
                result.AddListErrorMessage(resDelEntity.ListErrorMessage);
        }
        else
        {
            result.AddListErrorMessage(resGetEntity.ListErrorMessage);
        }

        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesDeleteExtendedAsyncCommand : KntCommandServiceBase<Guid, Result<NoteExtendedDto>>
{
    public KntNotesDeleteExtendedAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<NoteExtendedDto>> Execute()
    {
        var result = new Result<NoteExtendedDto>();
        // Before its tasks, resources... are deleted (KntNotesDeleteAsyncCommand checks it again).
        if (!await KntAtlasNotes.CanWriteNoteAsync(Service, Param))
        {
            result.AddErrorMessage(KntAtlasNotes.NotAllowedMessage);
            return result;
        }

        var neForDelete = (await Service.Notes.GetExtendedAsync(Param)).Entity;

        // Its parts are not noted one by one: its row Deleted says how many it had, and its related notes note it (H14).
        using var deleting = KntHistory.DeletingNote(Param);

        foreach (var item in neForDelete.Messages)
        {
            var res = await Service.Notes.DeleteMessageAsync(item.KMessageId);
            if (!res.IsValid)
                result.AddListErrorMessage(res.ListErrorMessage);
        }
        foreach (var item in neForDelete.Resources)
        {
            var res = await Service.Notes.DeleteResourceAsync(item.ResourceId);
            if (!res.IsValid)
                result.AddListErrorMessage(res.ListErrorMessage);
        }
        foreach (var item in neForDelete.Tasks)
        {
            var res = await Service.Notes.DeleteNoteTaskAsync(item.NoteTaskId);
            if (!res.IsValid)
                result.AddListErrorMessage(res.ListErrorMessage);
        }
        // TraceNotes' FromId/ToId FKs use DeleteBehavior.Restrict (see ModelBuilderExtensions),
        // deliberately - not Cascade, because both FKs reference the same Notes table and EF Core/
        // SQL Server disallow cascading both. So this note's trace relations - in both directions -
        // must be deleted explicitly here before the note itself, or the FK would reject the delete.
        foreach (var item in neForDelete.TraceNotesFrom)
        {
            var res = await Service.Notes.DeleteTraceNoteAsync(item.TraceNoteId);
            if (!res.IsValid)
                result.AddListErrorMessage(res.ListErrorMessage);
        }
        foreach (var item in neForDelete.TraceNotesTo)
        {
            var res = await Service.Notes.DeleteTraceNoteAsync(item.TraceNoteId);
            if (!res.IsValid)
                result.AddListErrorMessage(res.ListErrorMessage);
        }

        var resNote = await Service.Notes.DeleteAsync(Param);
        if (!resNote.IsValid)
            result.AddListErrorMessage(resNote.ListErrorMessage);

        result.Entity = neForDelete;

        return result;
    }
}


[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetResourcesAsyncCommand : KntCommandServiceBase<Guid, Result<List<ResourceDto>>>
{
    public KntNotesGetResourcesAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    // Without the content of the files (the ones kept in the database come with it, as always): it read every file whole each
    // time a note was loaded, synchronously, so the desktop app didn't answer while a document came from a slow network folder
    // (1,6 MB in 38 s, at startup). Who needs the content reads it: a single resource (GetResourceAsync), its editor, «Save as»
    // (the file), the reports (the file), and the merge through the message broker (KntNotesSaveExtendedAsyncCommand). Saving a
    // resource without content keeps its file.
    public override async Task<Result<List<ResourceDto>>> Execute()
    {
        var res = await Repository.Notes.GetResourcesAsync(Param);
        if (res.IsValid)
            foreach (var r in res.Entity)
            {
                Service.Notes.UtilManageResourceContent(r, readContent: false);
                // What it was read with (D12): saving it again without changing it keeps what is saved by then.
                r.LoadedDescription = r.Description ?? "";
            }
        return res;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetResourcesInfoAsyncCommand : KntCommandServiceBase<Guid, Result<List<ResourceInfoDto>>>
{
    public KntNotesGetResourcesInfoAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    // Without their content (KNote Atlas, stage 4, 4.4b): the list read every file whole and gave it in base64, so a note with a
    // document of 200 MB took minutes to show its resources in the Web (and the semantic index read it each time). Only a small
    // image kept in the database keeps it: the Web shows it from there.
    public override async Task<Result<List<ResourceInfoDto>>> Execute()
    {
        var res = new Result<List<ResourceInfoDto>>();

        var resGetResources = await Repository.Notes.GetResourcesAsync(Param);

        res.AddListErrorMessage(resGetResources.ListErrorMessage);
        res.Entity = new List<ResourceInfoDto>();
        foreach (var r in resGetResources.Entity ?? new List<ResourceDto>())
        {
            Service.Notes.UtilManageResourceContent(r, readContent: false);
            var keepContent = r.ContentInDB && AiPhotoRules.IsPhoto(r) && r.ContentArrayBytes?.Length <= KntConst.MaxLenResourceFile;
            if (!keepContent)
                r.ContentArrayBytes = null;

            var info = r.GetSimpleDto<ResourceInfoDto>();
            if (!keepContent)
                info.ContentBase64 = null;
            // What it was read with (D12): saving it again without changing it keeps what is saved by then.
            info.LoadedDescription = r.Description ?? "";
            res.Entity.Add(info);
        }

        return res;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetResourceAsyncCommand : KntCommandServiceBase<Guid, Result<ResourceDto>>
{
    public KntNotesGetResourceAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<ResourceDto>> Execute()
    {
        var res = await Repository.Notes.GetResourceAsync(Param);
        if (res.IsValid)
        {
            Service.Notes.UtilManageResourceContent(res.Entity);
            // What it was read with (D12): saving it again without changing it keeps what is saved by then.
            res.Entity.LoadedDescription = res.Entity.Description ?? "";
        }
        return res;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesSaveResourceAsyncCommand : KntCommandSaveServiceBase<ResourceDto, Result<ResourceDto>>
{
    private readonly bool forceNew;
    // Without it, a saved resource whose file is in the folder comes back with its content (read again: an upload of
    // 200 MB doesn't, KntNotesUploadResourceAsyncCommand).
    private readonly bool readContentBack;
    public KntNotesSaveResourceAsyncCommand(IKntService service, ResourceDto resource, bool forceNew = false, bool readContentBack = true) : base(service, resource)
    {
        this.forceNew = forceNew;
        this.readContentBack = readContentBack;
    }

    public override async Task<Result<ResourceDto>> Execute()
    {
        Result<ResourceDto> result;

        // Before its file is written: with the name of another resource of the note it would replace that one's file, and the
        // database would then refuse it with its own error (the unique index of NoteId + Name).
        if (await DuplicateNameErrorAsync() is string duplicateName)
        {
            result = new Result<ResourceDto>();
            result.AddErrorMessage(duplicateName);
            return result;
        }

        var hasNewContent = Param.ContentArrayBytes != null;
        var newContent = Param.ContentArrayBytes;
        var fileManaged = Service.Notes.UtilManageResourceContent(Param, readContent: readContentBack);

        // Without its file (and its content not in the database) the resource would be saved empty.
        if (hasNewContent && !fileManaged && !Param.ContentInDB)
        {
            result = new Result<ResourceDto>();
            result.AddErrorMessage("The resource file couldn't be saved on the server (see the server log: the folder of the resources may lack permissions).");
            return result;
        }

        var tmpContent = Param.ContentArrayBytes;

        if (!Param.ContentInDB)
            Param.ContentArrayBytes = null;

        var checkExist = Param.ResourceId == Guid.Empty ? null : await Service.Notes.GetResourceAsync(Param.ResourceId);
        var stored = checkExist?.IsValid == true ? checkExist.Entity : null;
        ApplyDescriptionRules(stored);
        // Its file replaced, for its history: a content other than the stored one (the editors send it again with each save).
        var fileReplaced = newContent != null && (stored?.ContentArrayBytes == null || !newContent.AsSpan().SequenceEqual(stored.ContentArrayBytes));

        if (Param.ResourceId == Guid.Empty)
        {
            Param.ResourceId = Guid.NewGuid();
            result = await Repository.Notes.AddResourceAsync(Param, await KntHistory.PrepareResourceAsync(Service, null, Param, fileReplaced));
        }
        else
        {
            // Delete old resource file
            if (checkExist.IsValid)
            {
                var oldResource = checkExist.Entity;

                if (oldResource.Name != Param.Name && oldResource.ContentInDB == false)
                {
                    var oldFile = Service.Notes.UtilGetResourceFilePath(oldResource);
                    try
                    {
                        if (File.Exists(oldFile))
                            File.Delete(oldFile);
                    }
                    catch (Exception ex)
                    {
                        Service.Logger?.LogError(ex, "Resource {name}: the old file {file} couldn't be deleted.", Param.Name, oldFile);
                    }
                }
            }

            var history = await KntHistory.PrepareResourceAsync(Service, stored, Param, fileReplaced);
            if (!forceNew || checkExist.IsValid)
                result = await Repository.Notes.UpdateResourceAsync(Param, history);
            else
                result = await Repository.Notes.AddResourceAsync(Param, history);
        }

        if (!result.Entity.ContentInDB)
            result.Entity.ContentArrayBytes = tmpContent;

        // KNote Atlas, stage 4 (D12): its file was replaced (each upload has a name of its own), what was read of it is forgotten.
        if (result.IsValid && checkExist?.IsValid == true && checkExist.Entity != null && checkExist.Entity.Name != Param.Name)
        {
            var cleared = await Repository.Notes.ClearResourceTextAsync(Param.ResourceId);
            if (!cleared.IsValid)
                Service.Logger?.LogWarning("Resource {name}: the text read of its previous file couldn't be forgotten: {error}",
                    Param.Name, cleared.ErrorMessage);
        }

        (result.Entity.RelativeUrl, result.Entity.FullUrl) = Service.Notes.UtilGetResourceUrls(result.Entity);
        // Saved: who saves it again starts from what is saved now.
        result.Entity.LoadedDescription = result.Entity.Description ?? "";

        if (result.IsValid)
            await KntSemanticIndexer.MarkStaleAsync(Service, result.Entity.NoteId);

        return result;
    }

    // Another resource of the note with this name (a new resource has none of its own, so any one is another).
    private async Task<string> DuplicateNameErrorAsync()
    {
        if (Param.NoteId == Guid.Empty || string.IsNullOrEmpty(Param.Name))
            return null;

        var found = await Repository.Notes.GetResourceIdByNameAsync(Param.NoteId, Param.Name);
        return found.Entity is Guid other && other != Param.ResourceId ? ResourceFileRules.DuplicateNameError(Param.NameOut) : null;
    }

    // KNote Atlas, stage 4 (D12): what a person writes the AI never overwrites, and the lock is what the editor says.
    // Here, not in the UIs, so that every way of saving a resource follows it. Saving a resource doesn't touch its note.
    private void ApplyDescriptionRules(ResourceDto stored)
    {
        var decided = ResourceDescriptionRules.Decide(
            stored == null ? null : new ResourceDescriptionState(stored.Description, stored.DescriptionByUser, stored.DescriptionModel),
            stored?.Name, Param.Description, Param.DescriptionByUser, Param.LoadedDescription, Param.Name);

        Param.Description = decided.Description;
        Param.DescriptionByUser = decided.DescriptionByUser;
        Param.DescriptionModel = decided.DescriptionModel;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesSaveResourceInfoAsyncCommand : KntCommandSaveServiceBase<ResourceInfoDto, Result<ResourceInfoDto>>
{
    private readonly bool forceNew;
    public KntNotesSaveResourceInfoAsyncCommand(IKntService service, ResourceInfoDto resource, bool forceNew = false) : base(service, resource)
    {
        this.forceNew = forceNew;
    }

    public override async Task<Result<ResourceInfoDto>> Execute()
    {
        if (Param == null)
            throw new ArgumentException("Resource can't be null");

        var res = new Result<ResourceInfoDto>();

        ResourceDto resource;
        if (Param.ResourceId == Guid.Empty || forceNew)
            resource = Param.GetSimpleDto<ResourceDto>();
        else
        {
            // An existing resource: only its description, its lock and its order change. Its file, and its content when
            // it is kept in the database (ResourceInfoDto doesn't say so), stay as they are.
            var resGetResource = await Service.Notes.GetResourceAsync(Param.ResourceId);
            if (!resGetResource.IsValid)
            {
                res.AddListErrorMessage(resGetResource.ListErrorMessage);
                return res;
            }
            resource = resGetResource.Entity;
            resource.Description = Param.Description;
            resource.DescriptionByUser = Param.DescriptionByUser;
            resource.LoadedDescription = Param.LoadedDescription;
            resource.Order = Param.Order;
        }

        var resSaveResource = await Service.Notes.SaveResourceAsync(resource, forceNew);

        res.AddListErrorMessage(resSaveResource.ListErrorMessage);
        res.Entity = resSaveResource.Entity?.GetSimpleDto<ResourceInfoDto>();

        return res;
    }
}

/// <summary>The parameter of IKntNoteService.UploadResourceAsync (its ToString doesn't give the content, for the log).</summary>
public class KntResourceUploadParam
{
    public KntResourceUploadParam(ResourceDto resource, Stream content, long length)
    {
        Resource = resource;
        Content = content;
        Length = length;
    }

    public ResourceDto Resource { get; }
    public Stream Content { get; }
    public long Length { get; }

    public override string ToString() => $"{Resource?.Name} ({Length} bytes) for the note {Resource?.NoteId}";
}

// KNote Atlas, stage 4 (D6): a new resource of up to 200 MB. Its file is written to the folder of the resources as it comes
// (to a .part file, renamed when it is whole: a file cut halfway is never a resource), or read in memory if the repository
// keeps them in the database; then it is saved as any other resource, without reading its file back.
[KntAuthorize(EnumRoles.Staff)]
public class KntNotesUploadResourceAsyncCommand : KntCommandServiceBase<KntResourceUploadParam, Result<ResourceInfoDto>>
{
    private const int BufferSize = 81920;

    public KntNotesUploadResourceAsyncCommand(IKntService service, KntResourceUploadParam upload) : base(service, upload)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param?.Resource == null || Param.Content == null)
            result.AddErrorMessage("The resource and its file are required.");
        else if (Param.Resource.NoteId == Guid.Empty)
            result.AddErrorMessage("The note of the resource is required.");
        else if (string.IsNullOrWhiteSpace(Param.Resource.Name))
            result.AddErrorMessage("The name of the file is required.");
        else if (ResourceFileRules.SizeError(Param.Resource.Name, Param.Length) is string error)
            result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<ResourceInfoDto>> Execute()
    {
        var result = new Result<ResourceInfoDto>();

        var note = await Service.Notes.GetAsync(Param.Resource.NoteId);
        if (!note.IsValid || note.Entity == null)
        {
            result.AddErrorMessage("The note of the resource does not exist.");
            return result;
        }

        var resource = Param.Resource;
        var fileName = Service.ReplaceSpecialCharacters(Path.GetFileName(resource.Name));
        resource.ResourceId = Guid.Empty;
        resource.Name = $"{Guid.NewGuid()}_{fileName}";
        resource.Container = Service.Notes.UtilGetDefaultNewResourceContainer();
        resource.ContentInDB = Repository.RepositoryRef.ResourceContentInDB;
        resource.ContentArrayBytes = null;

        string file = null;
        try
        {
            if (resource.ContentInDB)
            {
                using var memory = new MemoryStream();
                await CopyAsync(Param.Content, memory);
                resource.ContentArrayBytes = memory.ToArray();
            }
            else
            {
                file = Service.Notes.UtilGetResourceFilePath(resource);
                if (string.IsNullOrEmpty(file))
                {
                    result.AddErrorMessage("The folder of the resources is not configured on the server.");
                    return result;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var part = file + ".part";
                await using (var target = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true))
                    await CopyAsync(Param.Content, target);
                File.Move(part, file, overwrite: false);
            }
        }
        catch (InvalidDataException ex)
        {
            DeletePart(file);
            result.AddErrorMessage(ex.Message);
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeletePart(file);
            Service.Logger?.LogError(ex, "Resource {name}: the file {file} couldn't be written.", resource.Name, file);
            result.AddErrorMessage("The resource file couldn't be saved on the server (see the server log: the folder of the resources may lack permissions).");
            return result;
        }

        var save = new KntNotesSaveResourceAsyncCommand(Service, resource, readContentBack: false);
        var valid = save.ValidateParam();
        var saved = valid.IsValid ? await save.Execute() : null;
        if (saved?.IsValid != true)
        {
            // Not a resource: its file goes.
            if (file != null)
                TryDelete(file);
            result.AddListErrorMessage(saved?.ListErrorMessage ?? valid.ListErrorMessage);
            return result;
        }

        var info = saved.Entity.GetSimpleDto<ResourceInfoDto>();
        info.ContentBase64 = null;
        info.LoadedDescription = info.Description ?? "";
        (info.RelativeUrl, info.FullUrl) = Service.Notes.UtilGetResourceUrls(saved.Entity);
        result.Entity = info;
        return result;
    }

    // The file as it comes, up to the limit (what was said of its length is not trusted).
    private static async Task CopyAsync(Stream from, Stream to)
    {
        var buffer = new byte[BufferSize];
        long total = 0;
        int read;
        while ((read = await from.ReadAsync(buffer)) > 0)
        {
            total += read;
            if (total > KntConst.MaxLenNoteResourceFile)
                throw new InvalidDataException($"The file is too big: {ResourceFileRules.MaxSizeText} at most.");
            await to.WriteAsync(buffer.AsMemory(0, read));
        }
        if (total == 0)
            throw new InvalidDataException("The file is empty.");
    }

    private void DeletePart(string file)
    {
        if (file != null)
            TryDelete(file + ".part");
    }

    private void TryDelete(string file)
    {
        try
        {
            if (File.Exists(file))
                File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Service.Logger?.LogWarning(ex, "The file {file} couldn't be deleted.", file);
        }
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesDeleteResourceAsyncCommand : KntCommandServiceBase<Guid, Result<ResourceDto>>
{    
    public KntNotesDeleteResourceAsyncCommand(IKntService service, Guid id) : base(service, id)
    {      
        
    }

    public override async Task<Result<ResourceDto>> Execute()
    {
        var result = new Result<ResourceDto>();

        var resGetEntity = await Repository.Notes.GetResourceAsync(Param);
        if (resGetEntity.IsValid)
        {
            var history = await KntHistory.PrepareResourceAsync(Service, resGetEntity.Entity, null, newFile: false);
            var resDelEntity = await Repository.Notes.DeleteResourceAsync(Param, history);
            if (resDelEntity.IsValid)
            {
                result.Entity = resGetEntity.Entity;
                await KntSemanticIndexer.MarkStaleAsync(Service, result.Entity.NoteId);
                try
                {
                    var fullPathRec = Service.Notes.UtilGetResourceFilePath(result.Entity);
                    if (!string.IsNullOrEmpty(fullPathRec) && File.Exists(fullPathRec))
                        File.Delete(fullPathRec);
                }
                catch (Exception ex)
                {
                    // The resource is already deleted: its file is left behind.
                    Service.Logger?.LogError(ex, "Resource {name}: its file couldn't be deleted.", result.Entity.Name);
                }
            }
            else
                result.AddListErrorMessage(resDelEntity.ListErrorMessage);
        }
        else
        {
            result.AddListErrorMessage(resGetEntity.ListErrorMessage);
        }

        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesDeleteResourceInfoAsyncCommand : KntCommandServiceBase<Guid, Result<ResourceInfoDto>>
{
    public KntNotesDeleteResourceInfoAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<ResourceInfoDto>> Execute()
    {
        var res = new Result<ResourceInfoDto>();

        var resDelete = await Service.Notes.DeleteResourceAsync(Param);
        res.AddListErrorMessage(resDelete.ListErrorMessage);
        res.Entity = resDelete.Entity.GetSimpleDto<ResourceInfoDto>();
        return res;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetNoteTasksAsyncCommand : KntCommandServiceBase<Guid, Result<List<NoteTaskDto>>>
{
    public KntNotesGetNoteTasksAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<List<NoteTaskDto>>> Execute()
    {
        return await Repository.Notes.GetNoteTasksAsync(Param);
    }
}

/// <summary>
/// The tasks panel of the web (read-only, any user's tasks, like the tasks of a note): the window of the filter
/// (TasksWindow, around its reference date, on the user's today) and its tasks by column on the cut-off date
/// (TaskPanelRules), a page of each column with its total, how many tasks of the filters are out of the window and,
/// for a window without tasks, a date that shows the nearest one. With Column, only the page asked for of that column.
/// The tasks of the system notes (AI assistant sessions, chat room threads) are never shown: they only link users to
/// those notes.
/// </summary>
[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetTasksPanelAsyncCommand : KntCommandServiceBase<TasksPanelFilterDto, Result<TasksPanelDto>>
{
    private const int MaxPageSize = 200;

    public KntNotesGetTasksPanelAsyncCommand(IKntService service, TasksPanelFilterDto filter) : base(service, filter)
    {
    }

    public override async Task<Result<TasksPanelDto>> Execute()
    {
        var result = new Result<TasksPanelDto>(new TasksPanelDto());
        var filter = Param ?? new TasksPanelFilterDto();
        var panel = result.Entity;

        panel.Today = filter.Today == default ? DateTime.Today : filter.Today.Date;
        var reference = filter.ReferenceDate == default ? panel.Today : filter.ReferenceDate.Date;
        (panel.WindowStart, panel.WindowEnd) = filter.WindowFrom is DateTime from && filter.WindowTo is DateTime to
            ? (from.Date, to.Date)
            : TasksWindow.Compute(filter.Unit, filter.Size, reference);
        panel.CutOff = TasksWindow.CutOff(panel.WindowEnd, panel.Today);

        var query = new TasksPanelQueryDto
        {
            WindowStart = panel.WindowStart,
            WindowEnd = panel.WindowEnd,
            CutOff = panel.CutOff,
            Today = panel.Today,
            NoteTypeId = filter.NoteTypeId,
            UserId = filter.UserId,
            Tags = filter.Tags ?? new List<string>(),
            Text = filter.Text,
            FolderId = filter.FolderId,
            IncludeChildFolders = filter.IncludeChildFolders,
            ExcludeNoteTypeIds = await KntSystemNotes.GetSystemNoteTypeIdsAsync(Repository)
        };

        var counts = await Repository.Notes.GetTasksPanelCountsAsync(query);
        if (!counts.IsValid)
        {
            result.AddListErrorMessage(counts.ListErrorMessage);
            return result;
        }

        var pageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);
        var columns = filter.Column != null ? new[] { filter.Column.Value } : Enum.GetValues<EnumTaskPanelColumn>();
        foreach (var column in columns)
        {
            var page = await Repository.Notes.GetTasksPanelPageAsync(query, column, filter.Column != null ? filter.Skip : 0, pageSize);
            if (!page.IsValid)
            {
                result.AddListErrorMessage(page.ListErrorMessage);
                return result;
            }
            page.Entity.ForEach(t => t.Column = column);
            panel.Columns.Add(new TasksPanelColumnDto { Column = column, TotalCount = counts.Entity[column], Tasks = page.Entity });
        }

        var inWindow = counts.Entity.Resolved + counts.Entity.InProgress + counts.Entity.Pending;
        panel.OutsideCount = counts.Entity.TotalWithoutWindow - inWindow;
        if (inWindow == 0 && counts.Entity.TotalWithoutWindow > 0)
            panel.NearestTaskDate = NearestDate((await Repository.Notes.GetTasksPanelNearestAsync(query)).Entity, panel);

        return result;
    }

    // The nearer of the last date before the window and the first one after it.
    private static DateTime? NearestDate(TasksPanelNearestDto nearest, TasksPanelDto panel)
    {
        var before = nearest?.LastBefore?.Date;
        var after = nearest?.FirstAfter?.Date;
        if (before == null)
            return after;
        if (after == null)
            return before;
        return (panel.WindowStart - before.Value) <= (after.Value - panel.WindowEnd) ? before : after;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetNoteTaskAsyncCommand : KntCommandServiceBase<Guid, Result<NoteTaskDto>>
{
    public KntNotesGetNoteTaskAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<NoteTaskDto>> Execute()
    {
        return await Repository.Notes.GetNoteTaskAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesSaveNoteTaskAsyncCommand : KntCommandSaveServiceBase<NoteTaskDto, Result<NoteTaskDto>>
{
    private readonly bool forceNew;
    public KntNotesSaveNoteTaskAsyncCommand(IKntService service, NoteTaskDto entity, bool forceNew = false) : base(service, entity)
    {
        this.forceNew = forceNew;
    }

    public override async Task<Result<NoteTaskDto>> Execute()
    {
        Result<NoteTaskDto> result;
        // As it is stored, for its history (and to know whether it exists).
        var stored = Param.NoteTaskId == Guid.Empty ? null : Found(await Repository.Notes.GetNoteTaskAsync(Param.NoteTaskId));

        if (Param.NoteTaskId == Guid.Empty)
        {
            Param.NoteTaskId = Guid.NewGuid();
            result = await Repository.Notes.AddNoteTaskAsync(Param, await KntHistory.PrepareTaskAsync(Service, null, Param));
        }
        else if (!forceNew || stored != null)
            result = await Repository.Notes.UpdateNoteTaskAsync(Param, await KntHistory.PrepareTaskAsync(Service, stored, Param));
        else
            result = await Repository.Notes.AddNoteTaskAsync(Param, await KntHistory.PrepareTaskAsync(Service, null, Param));

        if (result.IsValid)
            await KntSemanticIndexer.MarkStaleAsync(Service, Param.NoteId);
        return result;
    }

    // What a repository read found: null if it isn't there (EF gives an empty object then, with the error).
    internal static T Found<T>(Result<T> read) where T : class => read.IsValid ? read.Entity : null;
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesDeleteNoteTaskAsyncCommand : KntCommandServiceBase<Guid, Result<NoteTaskDto>>
{    
    public KntNotesDeleteNoteTaskAsyncCommand(IKntService service, Guid id) : base(service, id)
    {
        
    }

    public override async Task<Result<NoteTaskDto>> Execute()
    {
        var result = new Result<NoteTaskDto>();

        var resGetEntity = await Repository.Notes.GetNoteTaskAsync(Param);
        if (resGetEntity.IsValid)
        {
            var history = await KntHistory.PrepareTaskAsync(Service, resGetEntity.Entity, null);
            var resDelEntity = await Repository.Notes.DeleteNoteTaskAsync(Param, history);
            if (resDelEntity.IsValid)
            {
                result.Entity = resGetEntity.Entity;
                await KntSemanticIndexer.MarkStaleAsync(Service, result.Entity.NoteId);
            }
            else
                result.AddListErrorMessage(resDelEntity.ListErrorMessage);
        }
        else
        {
            result.AddListErrorMessage(resGetEntity.ListErrorMessage);
        }

        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetMessagesAsyncCommand : KntCommandServiceBase<Guid, Result<List<KMessageDto>>>
{
    public KntNotesGetMessagesAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<List<KMessageDto>>> Execute()
    {
        return await Repository.Notes.GetMessagesAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetMessageAsyncCommand : KntCommandServiceBase<Guid, Result<KMessageDto>>
{
    public KntNotesGetMessageAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<KMessageDto>> Execute()
    {
        return await Repository.Notes.GetMessageAsync(Param);
    }
}

/// <summary>
/// A new alarm of the note, not saved yet: for the user running the service, activated, for now (to the minute), shown
/// as Application info (the notification the web app gives) and with a comment to replace.
/// </summary>
[KntAuthorize(EnumRoles.Staff)]
public class KntNotesNewMessageAsyncCommand : KntCommandServiceBase<Guid, Result<KMessageDto>>
{
    public const string DefaultComment = "(Additional text for the alarm)";

    public KntNotesNewMessageAsyncCommand(IKntService service, Guid noteId) : base(service, noteId)
    {

    }

    public override async Task<Result<KMessageDto>> Execute()
    {
        var user = await Service.GetCurrentUserAsync();
        var now = DateTime.Now;

        var message = new KMessageDto
        {
            NoteId = Param,
            UserId = user?.UserId,
            UserFullName = user?.FullName,
            AlarmActivated = true,
            AlarmDateTime = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, now.Kind),
            AlarmType = EnumAlarmType.Standard,
            NotificationType = EnumNotificationType.AppInfo,
            Comment = DefaultComment
        };
        message.SetIsNew(true);

        return new Result<KMessageDto>(message);
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesSaveMessageAsyncCommand : KntCommandSaveServiceBase<KMessageDto, Result<KMessageDto>>
{
    private readonly bool forceNew;
    public KntNotesSaveMessageAsyncCommand(IKntService service, KMessageDto entity, bool forceNew = false) : base(service, entity)
    {
        this.forceNew = forceNew;
    }

    public override async Task<Result<KMessageDto>> Execute()
    {
        Result<KMessageDto> resSavedEntity;
        // As it is stored, for its history (and to know whether it exists).
        var stored = Param.KMessageId == Guid.Empty ? null : KntNotesSaveNoteTaskAsyncCommand.Found(await Repository.Notes.GetMessageAsync(Param.KMessageId));

        if (Param.KMessageId == Guid.Empty)
        {
            Param.KMessageId = Guid.NewGuid();
            resSavedEntity = await Repository.Notes.AddMessageAsync(Param, await KntHistory.PrepareAlarmAsync(Service, null, Param));
        }
        else if (!forceNew || stored != null)
            resSavedEntity = await Repository.Notes.UpdateMessageAsync(Param, await KntHistory.PrepareAlarmAsync(Service, stored, Param));
        else
            resSavedEntity = await Repository.Notes.AddMessageAsync(Param, await KntHistory.PrepareAlarmAsync(Service, null, Param));

        resSavedEntity.Entity.UserFullName = Param.UserFullName;
        return resSavedEntity;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesDeleteMessageAsyncCommand : KntCommandServiceBase<Guid, Result<KMessageDto>>
{
    public KntNotesDeleteMessageAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<KMessageDto>> Execute()
    {
        var result = new Result<KMessageDto>();

        var resGetEntity = await Service.Notes.GetMessageAsync(Param);

        if (resGetEntity.IsValid)
        {
            var history = await KntHistory.PrepareAlarmAsync(Service, resGetEntity.Entity, null);
            var resDelEntity = await Repository.Notes.DeleteMessageAsync(Param, history);
            if (resDelEntity.IsValid)
                result.Entity = resGetEntity.Entity;
            else
                result.AddListErrorMessage(resDelEntity.ListErrorMessage);
        }
        else
        {
            result.AddListErrorMessage(resGetEntity.ListErrorMessage);
        }

        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetTraceNotesFromAsyncCommand : KntCommandServiceBase<Guid, Result<List<TraceNoteDto>>>
{
    public KntNotesGetTraceNotesFromAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    // "From" list (incoming relations, ToId == Param) - Fase 0, decision 4. Without the suggestions of KNote (stage 3b, B2).
    public override async Task<Result<List<TraceNoteDto>>> Execute()
    {
        return await Repository.TraceNotes.GetAllByToIdAsync(Param, await KntRelationTypes.SuggestionTypeIdsAsync(Service));
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetTraceNotesToAsyncCommand : KntCommandServiceBase<Guid, Result<List<TraceNoteDto>>>
{
    public KntNotesGetTraceNotesToAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    // "To" list (outgoing relations, FromId == Param) - Fase 0, decision 4. Without the suggestions of KNote (stage 3b, B2).
    public override async Task<Result<List<TraceNoteDto>>> Execute()
    {
        return await Repository.TraceNotes.GetAllByFromIdAsync(Param, await KntRelationTypes.SuggestionTypeIdsAsync(Service));
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesSaveTraceNoteAsyncCommand : KntCommandSaveServiceBase<TraceNoteDto, Result<TraceNoteDto>>
{
    private readonly bool forceNew;
    public KntNotesSaveTraceNoteAsyncCommand(IKntService service, TraceNoteDto entity, bool forceNew = false) : base(service, entity)
    {
        this.forceNew = forceNew;
    }

    public override async Task<Result<TraceNoteDto>> Execute()
    {
        // Stage 3b (B1): the types of the suggestions are KNote's: a person never saves a relation of them.
        if (await KntRelationTypes.IsKNoteTypeAsync(Service, Param.TraceNoteTypeId, KntConst.IsSuggestionTraceNoteType))
        {
            var refused = new Result<TraceNoteDto>();
            refused.AddErrorMessage("This type of relation is KNote's (its suggestions): choose another one.");
            return refused;
        }

        // The same two notes, in the same direction, can only be traced once per type. The database unique index
        // (FromId, ToId, TraceNoteTypeId) does not block the untyped relations (NULL type), so it is checked here,
        // for every caller (ClientWin's note editor, the web, KntScript) and both ORMs.
        var resDuplicate = await CheckNotDuplicatedAsync();
        if (!resDuplicate.IsValid)
            return resDuplicate;

        // As it is stored, for the history of its two notes (and to know whether it exists).
        var stored = Param.TraceNoteId == Guid.Empty ? null : KntNotesSaveNoteTaskAsyncCommand.Found(await Repository.TraceNotes.GetAsync(Param.TraceNoteId));

        if (Param.TraceNoteId == Guid.Empty)
        {
            Param.TraceNoteId = Guid.NewGuid();
            return await Repository.TraceNotes.AddAsync(Param, await KntHistory.PrepareRelationAsync(Service, null, Param));
        }
        if (!forceNew || stored != null)
            return await Repository.TraceNotes.UpdateAsync(Param, await KntHistory.PrepareRelationAsync(Service, stored, Param));
        return await Repository.TraceNotes.AddAsync(Param, await KntHistory.PrepareRelationAsync(Service, null, Param));
    }

    private async Task<Result<TraceNoteDto>> CheckNotDuplicatedAsync()
    {
        var result = new Result<TraceNoteDto>();

        var resExisting = await Repository.TraceNotes.GetAllByFromIdAsync(Param.FromId);
        if (!resExisting.IsValid)
        {
            result.AddListErrorMessage(resExisting.ListErrorMessage);
            return result;
        }

        if (resExisting.Entity.Any(t => t.ToId == Param.ToId && t.TraceNoteTypeId == Param.TraceNoteTypeId && t.TraceNoteId != Param.TraceNoteId))
            result.AddErrorMessage("These notes are already traced with the same type (a relation can only be added once).");

        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesDeleteTraceNoteAsyncCommand : KntCommandServiceBase<Guid, Result<TraceNoteDto>>
{
    public KntNotesDeleteTraceNoteAsyncCommand(IKntService service, Guid id) : base(service, id)
    {

    }

    public override async Task<Result<TraceNoteDto>> Execute()
    {
        var result = new Result<TraceNoteDto>();

        var resGetEntity = await Repository.TraceNotes.GetAsync(Param);
        if (resGetEntity.IsValid)
        {
            var history = await KntHistory.PrepareRelationAsync(Service, resGetEntity.Entity, null);
            var resDelEntity = await Repository.TraceNotes.DeleteAsync(Param, history);
            if (resDelEntity.IsValid)
                result.Entity = resGetEntity.Entity;
            else
                result.AddListErrorMessage(resDelEntity.ListErrorMessage);
        }
        else
        {
            result.AddListErrorMessage(resGetEntity.ListErrorMessage);
        }

        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetWindowAsyncCommand : KntCommandServiceBase<Result<WindowDto>>
{
    private readonly Guid noteId;
    private readonly Guid userId;
    public KntNotesGetWindowAsyncCommand(IKntService service, Guid noteId, Guid userId) : base(service)
    {
        this.noteId = noteId;
        this.userId = userId;
    }

    public override async Task<Result<WindowDto>> Execute()
    {
        return await Repository.Notes.GetWindowAsync(noteId, userId);
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesSaveWindowAsyncCommand : KntCommandSaveServiceBase<WindowDto, Result<WindowDto>>
{
    private readonly bool forceNew;
    public KntNotesSaveWindowAsyncCommand(IKntService service, WindowDto entity, bool forceNew = false) : base(service, entity)
    {
        this.forceNew = forceNew;
    }

    public override async Task<Result<WindowDto>> Execute()
    {
        if (Param.WindowId == Guid.Empty)
        {
            Param.WindowId = Guid.NewGuid();
            return await Repository.Notes.AddWindowAsync(Param);
        }
        else
        {
            if (!forceNew)
            {
                return await Repository.Notes.UpdateWindowAsync(Param);
            }
            else
            {
                var checkExist = await Service.Notes.GetWindowAsync(Param.NoteId, Param.UserId);
                if (checkExist.IsValid)
                    return await Repository.Notes.UpdateWindowAsync(Param);
                else
                    return await Repository.Notes.AddWindowAsync(Param);
            }
        }
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetVisibleNotesIdAsyncCommand : KntCommandServiceBase<Result<List<Guid>>>
{
    private readonly string userName;
    
    public KntNotesGetVisibleNotesIdAsyncCommand(IKntService service, string userName) : base(service)
    {
        this.userName = userName;
    }

    public override async Task<Result<List<Guid>>> Execute()
    {
        var userId = Guid.Empty;

        var userDto = (await Repository.Users.GetByUserNameAsync(userName)).Entity;
        if (userDto != null)
            userId = userDto.UserId;

        return await Repository.Notes.GetVisibleNotesIdAsync(userId);
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesGetAlarmNotesIdAsyncCommand : KntCommandServiceBase<Result<List<Guid>>>
{
    private readonly string userName;
    private readonly EnumNotificationType? notificationType;

    public KntNotesGetAlarmNotesIdAsyncCommand(IKntService service, string userName, EnumNotificationType? notificationType = null) : base(service)
    {
        this.userName = userName;
        this.notificationType = notificationType;
    }

    public override async Task<Result<List<Guid>>> Execute()
    {
        var userId = Guid.Empty;

        var userDto = (await Repository.Users.GetByUserNameAsync(userName)).Entity;
        if (userDto != null)
            userId = userDto.UserId;

        return await Repository.Notes.GetAlarmNotesIdAsync(userId, notificationType);
    }
}

/// <summary>
/// The due alarms of a type of the user running the service, consumed: each one returned once, however many consumers
/// check at the same time (see IKntNoteRepository.ConsumeDueMessagesAsync). None for a user not registered here.
/// The Application info notices handed over (those this call consumed, never those another consumer won) are noted in the history
/// as a run of «Alarm notices» of the user, in the installation of IKntService.JobHost (T51); a check with none writes nothing.
/// </summary>
[KntAuthorize(EnumRoles.Staff)]
public class KntNotesConsumeDueAlarmsAsyncCommand : KntCommandServiceBase<EnumNotificationType, Result<List<KMessageDto>>>
{
    public KntNotesConsumeDueAlarmsAsyncCommand(IKntService service, EnumNotificationType notificationType) : base(service, notificationType)
    {
    }

    public override async Task<Result<List<KMessageDto>>> Execute()
    {
        var user = await Service.GetCurrentUserAsync();
        if (user == null)
            return new Result<List<KMessageDto>>(new List<KMessageDto>());

        var due = await Repository.Notes.ConsumeDueMessagesAsync(user.UserId, Param);
        if (Param == EnumNotificationType.AppInfo && due.IsValid && due.Entity?.Count > 0 && Service.JobHost is { } host)
        {
            var count = due.Entity.Count;
            await KntHistory.NoteJobRunAsync(Service, new JobLogRules.JobRun(KNote.Model.Jobs.JobKinds.AlarmNotices,
                KNote.Model.Jobs.EnumJobRunResult.Done, JobTexts.AlarmNoticesDelivered(count), count, 0, host.InstallationId, host.Computer,
                host.Kind, user.UserName), due.Entity.Where(m => m.NoteId != null).Select(m => m.NoteId.Value).ToList());
        }
        return due;
    }
}

/// <summary>
/// The due alarms of a type of every user, consumed (as KntNotesConsumeDueAlarmsAsyncCommand): for an alarms service
/// that works for everybody, such as the Server's EmailAlarmsService (no user; the Server runs with authorization off).
/// </summary>
[KntAuthorize(EnumRoles.Admin)]
public class KntNotesConsumeAllUsersDueAlarmsAsyncCommand : KntCommandServiceBase<EnumNotificationType, Result<List<KMessageDto>>>
{
    public KntNotesConsumeAllUsersDueAlarmsAsyncCommand(IKntService service, EnumNotificationType notificationType) : base(service, notificationType)
    {
    }

    public override async Task<Result<List<KMessageDto>>> Execute()
    {
        return await Repository.Notes.ConsumeDueMessagesAsync(null, Param);
    }
}

/// <summary>
/// The Application info notices of the user running the service for the alarms given (the ones its alarms panel keeps):
/// only those that still are (KMessageDto.IsAppInfoNoticeFor the user, of a note that exists), with their note's number
/// and topic and their comment read now. The others are left out, so the panel drops them.
/// </summary>
[KntAuthorize(EnumRoles.Staff)]
public class KntNotesGetAlarmNoticesAsyncCommand : KntCommandServiceBase<List<Guid>, Result<List<AlarmNoticeDto>>>
{
    public KntNotesGetAlarmNoticesAsyncCommand(IKntService service, List<Guid> messageIds) : base(service, messageIds)
    {
    }

    public override async Task<Result<List<AlarmNoticeDto>>> Execute()
    {
        var result = new Result<List<AlarmNoticeDto>>(new List<AlarmNoticeDto>());

        var user = await Service.GetCurrentUserAsync();
        if (user == null)
            return result;

        foreach (var messageId in (Param ?? new List<Guid>()).Distinct())
        {
            var message = (await Repository.Notes.GetMessageAsync(messageId)).Entity;
            if (message?.NoteId == null || !message.IsAppInfoNoticeFor(user.UserId))
                continue;

            var note = (await Repository.Notes.GetAsync(message.NoteId.Value)).Entity;
            if (note == null)
                continue;

            result.Entity.Add(new AlarmNoticeDto
            {
                KMessageId = message.KMessageId,
                NoteId = note.NoteId,
                NoteNumber = note.NoteNumber,
                NoteTopic = note.Topic,
                Comment = message.Comment,
                AlarmDateTime = message.AlarmDateTime
            });
        }

        return result;
    }
}

/// <summary>
/// The alarms calendar of the web: the alarms of the filter (read-only, any user's, like the alarms of a note) and the
/// dates they fire on in its range. A periodic alarm fires from the creation of its note on (AlarmOccurrences); with
/// GroupFrequentByDay, an alarm of every few minutes is one occurrence per day. At most
/// KntConst.MaxAlarmsCalendarOccurrences occurrences, the first ones (Truncated says that there were more).
/// </summary>
[KntAuthorize(EnumRoles.Guest)]
public class KntNotesGetAlarmsCalendarAsyncCommand : KntCommandServiceBase<AlarmsCalendarFilterDto, Result<AlarmsCalendarDto>>
{
    public KntNotesGetAlarmsCalendarAsyncCommand(IKntService service, AlarmsCalendarFilterDto filter) : base(service, filter)
    {
    }

    public override async Task<Result<AlarmsCalendarDto>> Execute()
    {
        var result = new Result<AlarmsCalendarDto>(new AlarmsCalendarDto());
        if (Param == null || Param.End <= Param.Start)
        {
            result.AddErrorMessage("The range of dates of the calendar is not valid.");
            return result;
        }

        var resAlarms = await Repository.Notes.GetCalendarAlarmsAsync(Param);
        if (!resAlarms.IsValid)
        {
            result.AddListErrorMessage(resAlarms.ListErrorMessage);
            return result;
        }

        var occurrences = new List<AlarmOccurrenceDto>();
        foreach (var alarm in resAlarms.Entity)
        {
            var dates = AlarmOccurrences.Expand(alarm, alarm.NoteCreationDateTime, Param.Start, Param.End);
            if (Param.GroupFrequentByDay && alarm.AlarmType == EnumAlarmType.InMinutes)
                occurrences.AddRange(dates.GroupBy(d => d.Date)
                    .Select(day => new AlarmOccurrenceDto { KMessageId = alarm.KMessageId, DateTime = day.First(), Count = day.Count() }));
            else
                occurrences.AddRange(dates.Take(KntConst.MaxAlarmsCalendarOccurrences + 1)
                    .Select(d => new AlarmOccurrenceDto { KMessageId = alarm.KMessageId, DateTime = d }));
        }

        var calendar = result.Entity;
        calendar.Occurrences = occurrences.OrderBy(o => o.DateTime).ToList();
        if (calendar.Occurrences.Count > KntConst.MaxAlarmsCalendarOccurrences)
        {
            calendar.Occurrences = calendar.Occurrences.Take(KntConst.MaxAlarmsCalendarOccurrences).ToList();
            calendar.Truncated = true;
        }

        var shown = calendar.Occurrences.Select(o => o.KMessageId).ToHashSet();
        calendar.Alarms = resAlarms.Entity.Where(a => shown.Contains(a.KMessageId)).ToList();

        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesPatchFolderAsyncCommand : KntCommandServiceBase<Result<bool>>
{
    private readonly Guid noteId;
    private readonly Guid folderId;

    public KntNotesPatchFolderAsyncCommand(IKntService service, Guid noteId, Guid folderId) : base(service)
    {
        this.noteId = noteId;
        this.folderId = folderId;
    }

    public override async Task<Result<bool>> Execute()
    {
        if (!await KntAtlasNotes.CanWriteNoteAsync(Service, noteId))
        {
            var denied = new Result<bool>();
            denied.AddErrorMessage(KntAtlasNotes.NotAllowedMessage);
            return denied;
        }
        var stored = (await Repository.Notes.GetAsync(noteId)).Entity;
        var after = NoteVersionDto.From(stored);
        if (after != null)
            after.FolderId = folderId;
        var history = await KntHistory.PreparePatchAsync(Service, stored, after);

        var result = await Repository.Notes.PatchFolderAsync(noteId, folderId, history);
        if (result.IsValid)
        {
            await KntHistory.AfterChangeAsync(Service, noteId, history);
            await KntSemanticIndexer.MarkStaleAsync(Service, noteId);
        }
        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntNotesPatchChangeTagsAsyncCommand : KntCommandServiceBase<Result<bool>>
{
    private readonly Guid noteId;
    private readonly string oldTag;
    private readonly string newTag;

    public KntNotesPatchChangeTagsAsyncCommand(IKntService service, Guid noteId, string oldTag, string newTag) : base(service)
    {
        this.noteId = noteId;
        this.oldTag = oldTag;
        this.newTag = newTag;
    }

    public override async Task<Result<bool>> Execute()
    {
        if (!await KntAtlasNotes.CanWriteNoteAsync(Service, noteId))
        {
            var denied = new Result<bool>();
            denied.AddErrorMessage(KntAtlasNotes.NotAllowedMessage);
            return denied;
        }
        var stored = (await Repository.Notes.GetAsync(noteId)).Entity;
        var after = NoteVersionDto.From(stored);
        if (after != null)
            after.Tags = NoteChangeRules.ChangeTag(stored.Tags, oldTag, newTag);
        var history = await KntHistory.PreparePatchAsync(Service, stored, after);

        var result = await Repository.Notes.PatchChangeTagsAsync(noteId, oldTag, newTag, history);
        if (result.IsValid)
        {
            await KntHistory.AfterChangeAsync(Service, noteId, history);
            await KntSemanticIndexer.MarkStaleAsync(Service, noteId);
        }
        return result;
    }
}