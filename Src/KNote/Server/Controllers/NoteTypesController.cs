using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Server.Helpers;
using Microsoft.Extensions.Logging;

namespace KNote.Server.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class NoteTypesController : ControllerBase
{
    private readonly IKntService _service;
    private readonly ILogger<NoteTypesController> _logger;

    public NoteTypesController(IKntService service, IHttpContextAccessor httpContextAccessor, ILogger<NoteTypesController> logger)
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
            _logger.LogTrace("Get at {dateTime}.", DateTime.Now);

            var kresApi = await _service.NoteTypes.GetAllAsync();
            if (kresApi.IsValid)
                return Ok(kresApi);
            else
                return BadRequest(kresApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get at {dateTime}.", DateTime.Now);
            var kresApi = new Result<List<NoteTypeDto>>();
            kresApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(kresApi);
        }
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(Guid id)
    {
        try
        {
            _logger.LogTrace("Get {id} get at {dateTime}.", id, DateTime.Now);

            var resApi = await _service.NoteTypes.GetAsync(id);
            if (resApi.IsValid)
                return Ok(resApi);
            else
            {
                return BadRequest(resApi);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get {id} at {dateTime}.", id, DateTime.Now);
            var kresApi = new Result<NoteTypeDto>();
            kresApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(kresApi);
        }
    }


    [HttpPost]
    [HttpPut]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Post([FromBody]NoteTypeDto noteType)
    {
        try
        {
            _logger.LogTrace("Post {name} get at {dateTime}.", noteType.Name?.ToString(), DateTime.Now);

            var kresApi = await _service.NoteTypes.SaveAsync(noteType);
            if (kresApi.IsValid)
                return Ok(kresApi);
            else
                return BadRequest(kresApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Post {name} at {dateTime}.", noteType.Name?.ToString(), DateTime.Now);
            var kresApi = new Result<NoteTypeDto>();
            kresApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(kresApi);
        }
    }

    // Adds to the repository a note type of the system that people use in their own notes (SystemTypes, ForPeople).
    [HttpPost("system/{name}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AddSystemType(string name)
    {
        try
        {
            _logger.LogTrace("Add system type {name} at {dateTime}.", name, DateTime.Now);

            var resApi = await _service.NoteTypes.AddSystemTypeAsync(name);
            if (resApi.IsValid)
                return Ok(resApi);
            else
                return BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Add system type {name} at {dateTime}.", name, DateTime.Now);
            var resApi = new Result<NoteTypeDto>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        try
        {
            _logger.LogTrace("Delete {id} get at {dateTime}.", id, DateTime.Now);

            var resApi = await _service.NoteTypes.DeleteAsync(id);
            if (resApi.IsValid)
                return Ok(resApi);
            else
                return BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete {id} at {dateTime}.", id, DateTime.Now);
            var resApi = new Result<NoteTypeDto>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

}
