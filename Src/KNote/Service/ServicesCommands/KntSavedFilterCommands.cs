using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;

namespace KNote.Service.ServicesCommands;

// The filters of the notes a user saves (see IKntSavedFilterService). Saving them needs Staff, as any note; reading them, the same as
// filtering the notes: a Guest has none (or the ones of when he or she had another role), which is not an error.

[KntAuthorize(EnumRoles.Guest)]
public class KntSavedFiltersGetAllAsyncCommand : KntCommandServiceBase<Result<List<SavedNotesFilterDto>>>
{
    public KntSavedFiltersGetAllAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<SavedNotesFilterDto>>> Execute()
    {
        var result = new Result<List<SavedNotesFilterDto>>(new List<SavedNotesFilterDto>());

        // Nothing is created to read them: the panel asks for them in every repository.
        var user = await Service.GetCurrentUserAsync();
        if (user == null)
            return result;
        var notes = await SavedFilters.GetNotesAsync(Service, user, result);
        if (!result.IsValid)
            return result;

        result.Entity = await SavedFilters.ToSavedFiltersAsync(Service, notes.Select(n => (n.NoteId, n.Topic, n.Description)), result);
        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntSavedFiltersSaveAsyncCommand : KntCommandServiceBase<SavedNotesFilterDto, Result<SavedNotesFilterDto>>
{
    public KntSavedFiltersSaveAsyncCommand(IKntService service, SavedNotesFilterDto filter) : base(service, filter)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || (Param.NoteId == Guid.Empty && Param.Filter == null))
            result.AddErrorMessage("The filter to save is required.");
        else if (SavedNotesFilterRules.NameError(Param.Name) is { } error)
            result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<SavedNotesFilterDto>> Execute()
    {
        var result = new Result<SavedNotesFilterDto>();

        var user = await KntSystemNotes.GetCurrentUserAsync(Service, result);
        if (!result.IsValid)
            return result;

        var name = SavedNotesFilterRules.NormalizeName(Param.Name);
        var notes = await SavedFilters.GetNotesAsync(Service, user, result);
        if (!result.IsValid)
            return result;
        if (notes.Any(n => n.NoteId != Param.NoteId && SavedNotesFilterRules.SameName(n.Topic, name)))
        {
            result.AddErrorMessage(SavedNotesFilterRules.NameInUse(name));
            return result;
        }

        var description = Param.Filter == null ? null : await SavedFilters.WriteAsync(Service, Param.Filter);
        var saved = Param.NoteId == Guid.Empty
            ? await AddAsync(user, name, description, result)
            : await UpdateAsync(notes, name, description, result);
        if (!result.IsValid)
            return result;

        var filters = await SavedFilters.ToSavedFiltersAsync(Service, new[] { (saved.NoteId, saved.Topic, saved.Description) }, result);
        result.Entity = filters?.FirstOrDefault();
        return result;
    }

    private async Task<NoteDto> AddAsync(UserDto user, string name, string description, ResultBase result)
    {
        var noteTypeId = await KntSystemNotes.EnsureNoteTypeAsync(Service, KntConst.SavedFilterTag, SavedFilters.BypassReason, result);
        var folder = !result.IsValid ? null
            : await KntSystemNotes.EnsureFolderAsync(Service, KntConst.SavedFiltersFolderName, SavedFilters.BypassReason, result);
        if (!result.IsValid)
            return null;

        var resNew = await Service.Notes.NewExtendedAsync(new NoteInfoDto { NoteTypeId = noteTypeId });
        if (!resNew.IsValid)
        {
            result.AddListErrorMessage(resNew.ListErrorMessage);
            return null;
        }

        var note = resNew.Entity;
        note.Topic = name;
        note.Description = description;
        // NewExtendedAsync leaves Tags null, and KntNotesSaveExtendedAsyncCommand needs it.
        note.Tags = "";
        // FolderDto too: it is validated with the note.
        note.FolderId = folder.FolderId;
        note.FolderDto = folder.GetSimpleDto<FolderDto>();
        note.NoteTypeId = noteTypeId;

        // Whose filter it is.
        var now = DateTime.Now;
        note.Tasks.Add(new NoteTaskDto
        {
            UserId = user.UserId,
            Description = "Saved filter",
            Tags = "",
            CreationDateTime = now,
            ModificationDateTime = now,
            StartDate = now
        });

        var resSave = await Service.Notes.SaveExtendedAsync(note);
        if (!resSave.IsValid)
            result.AddListErrorMessage(resSave.ListErrorMessage);
        return resSave.Entity;
    }

    // description null: only the name.
    private async Task<NoteDto> UpdateAsync(IReadOnlyList<NoteInfoDto> notes, string name, string description, ResultBase result)
    {
        if (notes.All(n => n.NoteId != Param.NoteId))
        {
            result.AddErrorMessage(SavedNotesFilterRules.NotFound);
            return null;
        }

        var resNote = await Service.Notes.GetAsync(Param.NoteId);
        if (!resNote.IsValid)
        {
            result.AddListErrorMessage(resNote.ListErrorMessage);
            return null;
        }

        var note = resNote.Entity;
        note.Topic = name;
        note.Description = description ?? note.Description;
        var resSave = await Service.Notes.SaveAsync(note);
        if (!resSave.IsValid)
            result.AddListErrorMessage(resSave.ListErrorMessage);
        return resSave.Entity;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntSavedFiltersDeleteAsyncCommand : KntCommandServiceBase<Guid, Result>
{
    public KntSavedFiltersDeleteAsyncCommand(IKntService service, Guid noteId) : base(service, noteId)
    {

    }

    public override async Task<Result> Execute()
    {
        var result = new Result();

        var user = await KntSystemNotes.GetCurrentUserAsync(Service, result);
        if (!result.IsValid)
            return result;
        var notes = await SavedFilters.GetNotesAsync(Service, user, result);
        if (!result.IsValid)
            return result;
        // Already deleted (in the other app, or its note): what was asked for.
        if (notes.All(n => n.NoteId != Param))
            return result;

        var resDelete = await Service.Notes.DeleteExtendedAsync(Param);
        if (!resDelete.IsValid)
            result.AddListErrorMessage(resDelete.ListErrorMessage);
        return result;
    }
}

// What the commands of the saved filters share. Errors are added to the command's result.
internal static class SavedFilters
{
    public const string BypassReason = "Saved filters of the notes: note type and folder";

    /// <summary>The notes of the filters of a user; none if nobody saved one yet (the note type is not created).</summary>
    public static async Task<List<NoteInfoDto>> GetNotesAsync(IKntService service, UserDto user, ResultBase result)
    {
        var resTypes = await service.NoteTypes.GetAllAsync();
        if (!resTypes.IsValid)
        {
            result.AddListErrorMessage(resTypes.ListErrorMessage);
            return null;
        }
        var noteTypeId = resTypes.Entity?.FirstOrDefault(t => t.Name == KntConst.SavedFilterTag)?.NoteTypeId;
        if (noteTypeId == null)
            return new List<NoteInfoDto>();

        var resNotes = await service.Notes.GetFilterAsync(new NotesFilterDto { NoteTypeId = noteTypeId, TaskUserId = user.UserId });
        if (!resNotes.IsValid)
        {
            result.AddListErrorMessage(resNotes.ListErrorMessage);
            return null;
        }
        return resNotes.Entity;
    }

    /// <summary>The filters of some notes, by name, with what they have now of the repository; a note that cannot be read is left out.</summary>
    public static async Task<List<SavedNotesFilterDto>> ToSavedFiltersAsync(IKntService service, IEnumerable<(Guid NoteId, string Topic, string Description)> notes,
        ResultBase result)
    {
        var stored = notes.Select(n => (n.NoteId, n.Topic, Filter: SavedNotesFilterRules.Read(n.Description))).Where(n => n.Filter != null).ToList();

        // Only what they need is read.
        var folders = new Dictionary<Guid, string>();
        if (stored.Any(n => n.Filter.FolderId != null))
        {
            var resFolders = await service.Folders.GetAllAsync();
            result.AddListErrorMessage(resFolders.ListErrorMessage);
            folders = resFolders.Entity?.ToDictionary(f => f.FolderId, f => f.Name) ?? folders;
        }
        var noteTypes = new Dictionary<Guid, string>();
        if (stored.Any(n => n.Filter.NoteTypeId != null))
        {
            var resTypes = await service.NoteTypes.GetAllAsync();
            result.AddListErrorMessage(resTypes.ListErrorMessage);
            noteTypes = resTypes.Entity?.ToDictionary(t => t.NoteTypeId, t => t.Name) ?? noteTypes;
        }
        var attributes = new Dictionary<Guid, string>();
        if (stored.Any(n => n.Filter.Attributes?.Count > 0))
        {
            var resAttributes = await service.KAttributes.GetAllAsync();
            result.AddListErrorMessage(resAttributes.ListErrorMessage);
            attributes = resAttributes.Entity?.ToDictionary(a => a.KAttributeId, a => a.Name) ?? attributes;
        }
        // Without one of them, everything would seem deleted.
        if (!result.IsValid)
            return null;

        return stored.Select(n => n.Filter.ToSavedFilter(n.NoteId, n.Topic, folders, noteTypes, attributes))
            .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>The description of the note of a filter, with the names of its folder and its note type (SavedNotesFilterRules.Write).</summary>
    public static async Task<string> WriteAsync(IKntService service, NotesFilterDto filter)
    {
        var folderName = filter.FolderId == null ? null : (await service.Folders.GetAsync(filter.FolderId.Value)).Entity?.Name;
        var noteTypeName = filter.NoteTypeId == null ? null : (await service.NoteTypes.GetAsync(filter.NoteTypeId.Value)).Entity?.Name;
        return SavedNotesFilterRules.Write(filter, folderName, noteTypeName);
    }
}
