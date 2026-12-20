using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.ServicesCommands;

namespace KNote.Service.Services;

public class KntSavedFilterService : KntServiceBase, IKntSavedFilterService
{
    public KntSavedFilterService(IKntService service) : base(service)
    {

    }

    public async Task<Result<List<SavedNotesFilterDto>>> GetAllAsync()
    {
        var command = new KntSavedFiltersGetAllAsyncCommand(Service);
        return await ExecuteCommand(command);
    }

    public async Task<Result<SavedNotesFilterDto>> SaveAsync(SavedNotesFilterDto filter)
    {
        var command = new KntSavedFiltersSaveAsyncCommand(Service, filter);
        return await ExecuteCommand(command);
    }

    public async Task<Result> DeleteAsync(Guid noteId)
    {
        var command = new KntSavedFiltersDeleteAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }
}
