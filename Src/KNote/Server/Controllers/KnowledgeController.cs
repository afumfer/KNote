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

// KNote Atlas, stage 5 (5.3a): the knowledge base of the session's repository, its settings and its cards. Writing a card («Write
// now») is a run of the queue of the summaries (POST api/summaries/documents, Kind KnowledgeCard), as the other tasks of the AI.
// The roles are the commands' (ProjectManager to change; anyone with a session to read).
[Authorize]
[ApiController]
[Route("api/knowledge")]
public class KnowledgeController : ControllerBase
{
    private const string ManagerRoles = "ProjectManager, Admin";

    private readonly IKntService _service;
    private readonly ILogger<KnowledgeController> _logger;

    public KnowledgeController(IKntService service, IHttpContextAccessor httpContextAccessor, ILogger<KnowledgeController> logger)
    {
        _service = service;
        _service.Logger = logger;
        _service.UserIdentityName = httpContextAccessor.HttpContext.User?.Identity?.Name;
        _logger = logger;
    }

    [HttpGet("settings")]
    public Task<IActionResult> GetSettings() =>
        RunAsync(nameof(GetSettings), () => _service.Knowledge.GetSettingsAsync());

    [HttpPut("settings")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> SaveSettings([FromBody] KnowledgeSettingsDto settings) =>
        RunAsync(nameof(SaveSettings), () => _service.Knowledge.SaveSettingsAsync(settings ?? new KnowledgeSettingsDto()));

    [HttpGet("cards")]
    public Task<IActionResult> GetCards() =>
        RunAsync(nameof(GetCards), () => _service.Knowledge.GetCardsAsync());

    [HttpPost("cards")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> CreateCard([FromBody] KnowledgeCardNewDto card) =>
        RunAsync(nameof(CreateCard), () => _service.Knowledge.CreateCardAsync(card ?? new KnowledgeCardNewDto()));

    private async Task<IActionResult> RunAsync<T>(string action, Func<Task<Result<T>>> run)
    {
        try
        {
            var resApi = await run();
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{action} at {dateTime}.", action, DateTime.Now);
            var resApi = new Result<T>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }
}
