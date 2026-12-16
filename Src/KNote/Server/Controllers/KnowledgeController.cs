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
    private const string StaffRoles = "Staff, ProjectManager, Admin";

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

    // The section «Knowledge base» (5.4): the cards, the classes of the profile, the settings and the catalog.
    [HttpGet("base")]
    public Task<IActionResult> GetBase() =>
        RunAsync(nameof(GetBase), () => _service.Knowledge.GetBaseAsync());

    [HttpPost("cards/{noteId:guid}/archive")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> ArchiveCard(Guid noteId) =>
        RunAsync(nameof(ArchiveCard), () => _service.Knowledge.ArchiveCardAsync(noteId));

    [HttpPost("cards/{noteId:guid}/reactivate")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> ReactivateCard(Guid noteId) =>
        RunAsync(nameof(ReactivateCard), () => _service.Knowledge.ReactivateCardAsync(noteId));

    [HttpPost("cards/{noteId:guid}/keep")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> KeepCard(Guid noteId) =>
        RunAsync(nameof(KeepCard), () => _service.Knowledge.KeepCardAsync(noteId));

    [HttpPost("cards/{noteId:guid}/keep-edited")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> KeepEditedCard(Guid noteId) =>
        RunAsync(nameof(KeepEditedCard), () => _service.Knowledge.KeepEditedCardAsync(noteId));

    [HttpPost("contradictions/reviewed")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> MarkContradictionReviewed([FromBody] KnowledgeContradictionDto contradiction) =>
        RunAsync(nameof(MarkContradictionReviewed), () => _service.Knowledge.MarkContradictionReviewedAsync(contradiction ?? new KnowledgeContradictionDto()));

    [HttpGet("review")]
    public Task<IActionResult> GetCardsToReview() =>
        RunAsync(nameof(GetCardsToReview), () => _service.Knowledge.GetCardsToReviewAsync());

    // The candidates (5.5b, K9, K12, K13). Finding them has no route: only the job «Knowledge base» does it.
    [HttpGet("candidates")]
    public Task<IActionResult> GetCandidates() =>
        RunAsync(nameof(GetCandidates), () => _service.Knowledge.GetCandidatesAsync());

    [HttpPost("candidates/accept")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> AcceptCandidate([FromBody] KnowledgeCandidateAcceptDto candidate) =>
        RunAsync(nameof(AcceptCandidate), () => _service.Knowledge.AcceptCandidateAsync(candidate ?? new KnowledgeCandidateAcceptDto()));

    // «Add to a card…» (5.5c), from a candidate or from a saved extraction.
    [HttpPost("cards/add-notes")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> AddNotesToCard([FromBody] KnowledgeAddNotesDto notes) =>
        RunAsync(nameof(AddNotesToCard), () => _service.Knowledge.AddNotesToCardAsync(notes ?? new KnowledgeAddNotesDto()));

    // Its key in the body (a JSON string): it can have any character.
    [HttpPost("candidates/dismiss")]
    [Authorize(Roles = ManagerRoles)]
    public Task<IActionResult> DismissCandidate([FromBody] string key) =>
        RunAsync(nameof(DismissCandidate), () => _service.Knowledge.DismissCandidateAsync(key));

    [HttpPost("candidates/propose")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> ProposeCard([FromBody] KnowledgeCardProposalDto proposal) =>
        RunAsync(nameof(ProposeCard), () => _service.Knowledge.ProposeCardAsync(proposal ?? new KnowledgeCardProposalDto()));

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
