using System;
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

// KNote Atlas, stage 3b: the relations KNote suggests between the notes (IKntService.Relations). The group «Suggested by KNote» of a note
// (any user), and confirming or dismissing a suggestion, always on the pair of notes (Staff, as editing the relations).
[Authorize]
[ApiController]
[Route("api/relations")]
public class RelationsController : ControllerBase
{
    private readonly IKntService _service;
    private readonly ILogger<RelationsController> _logger;

    public RelationsController(IKntService service, IHttpContextAccessor httpContextAccessor, ILogger<RelationsController> logger)
    {
        _service = service;
        _service.Logger = logger;
        _service.UserIdentityName = httpContextAccessor.HttpContext.User?.Identity?.Name;
        _logger = logger;
    }

    // B9, B10: what the job keeps of the note or, in a note pending and with the job off, what is calculated at the moment.
    [HttpGet("{noteId}/suggested")]
    public async Task<IActionResult> GetSuggested(Guid noteId)
    {
        try
        {
            var resApi = await _service.Relations.GetSuggestedAsync(noteId, HttpContext.RequestAborted);
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            return new EmptyResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetSuggested {noteId} at {dateTime}.", noteId, DateTime.Now);
            var resApi = new Result<NoteSuggestionsDto>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // B15: the graph of the note: levels 1 or 2, with or without the suggestions of KNote.
    [HttpGet("{noteId}/graph")]
    public async Task<IActionResult> GetGraph(Guid noteId, [FromQuery] int levels = 1, [FromQuery] bool suggested = true)
    {
        try
        {
            var request = new RelationGraphRequest { NoteId = noteId, Levels = levels, Suggested = suggested };
            var resApi = await _service.Relations.GetGraphAsync(request, HttpContext.RequestAborted);
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            return new EmptyResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetGraph {noteId} at {dateTime}.", noteId, DateTime.Now);
            var resApi = new Result<RelationGraphDto>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // B11: a relation of the person in place of the suggestions of the pair.
    [HttpPost("confirm")]
    [Authorize(Roles = "Admin, Staff, ProjectManager")]
    public async Task<IActionResult> Confirm([FromBody] RelationConfirmDto request)
    {
        try
        {
            var resApi = await _service.Relations.ConfirmAsync(request);
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Confirm at {dateTime}.", DateTime.Now);
            var resApi = new Result<TraceNoteDto>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // B12: the whole pair dismissed: KNote does not suggest it again.
    [HttpPost("dismiss")]
    [Authorize(Roles = "Admin, Staff, ProjectManager")]
    public async Task<IActionResult> Dismiss([FromBody] RelationPairDto pair)
    {
        try
        {
            var resApi = await _service.Relations.DismissAsync(pair);
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dismiss at {dateTime}.", DateTime.Now);
            var resApi = new Result();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }
}
