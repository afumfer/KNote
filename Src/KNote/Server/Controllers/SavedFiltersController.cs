using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Server.Helpers;
using KNote.Service.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace KNote.Server.Controllers;

// The filters of the notes the user of the session saved (IKntService.SavedFilters): never the ones of another user.
[Authorize]
[ApiController]
[Route("api/savedfilters")]
public class SavedFiltersController : ControllerBase
{
    private readonly IKntService _service;
    private readonly ILogger<SavedFiltersController> _logger;

    public SavedFiltersController(IKntService service, IHttpContextAccessor httpContextAccessor, ILogger<SavedFiltersController> logger)
    {
        _service = service;
        _service.Logger = logger;
        _service.UserIdentityName = httpContextAccessor.HttpContext.User?.Identity?.Name;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        try
        {
            var resApi = await _service.SavedFilters.GetAllAsync();
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get saved filters at {dateTime}.", DateTime.Now);
            var resApi = new Result<List<SavedNotesFilterDto>>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // A new one (without NoteId), its changes or, without Filter, only its name.
    [HttpPost]
    [Authorize(Roles = "Admin, Staff, ProjectManager")]
    public async Task<IActionResult> Post([FromBody] SavedNotesFilterDto filter)
    {
        try
        {
            var resApi = await _service.SavedFilters.SaveAsync(filter);
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Save a saved filter at {dateTime}.", DateTime.Now);
            var resApi = new Result<SavedNotesFilterDto>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin, Staff, ProjectManager")]
    public async Task<IActionResult> Delete(Guid id)
    {
        try
        {
            var resApi = await _service.SavedFilters.DeleteAsync(id);
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete the saved filter {id} at {dateTime}.", id, DateTime.Now);
            var resApi = new Result();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }
}
