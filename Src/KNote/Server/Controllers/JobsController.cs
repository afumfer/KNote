using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using KNote.Model;
using KNote.Model.Jobs;
using KNote.Server.Helpers;
using KNote.Service.Core;

namespace KNote.Server.Controllers;

/// <summary>
/// The background jobs of the Server (KNote's background jobs, T.2b, T16: the tab Now of the panel «Background jobs»), of the repository
/// of the session, for any user with a session. Their changes come through JobsHub. Cancel: the jobs a user asked for; an Admin, any.
/// T.3b, the tab Scheduled: its rows (any user), «Run now» (ProjectManager and up) and the settings (Admin).
/// </summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class JobsController : ControllerBase
{
    private readonly IKntService _service;
    private readonly KntJobsService _jobs;
    private readonly ILogger<JobsController> _logger;

    public JobsController(IKntService service, KntJobsService jobs, IHttpContextAccessor httpContextAccessor, ILogger<JobsController> logger)
    {
        _service = service;
        _service.Logger = logger;
        _service.UserIdentityName = httpContextAccessor.HttpContext.User?.Identity?.Name;
        _jobs = jobs;
        _logger = logger;
    }

    private Guid RepositoryId => _service.RepositoryRef?.RepositoryId ?? Guid.Empty;

    // GET api/jobs: what runs and what is queued in the repository of the session.
    [HttpGet]
    public IActionResult Get()
    {
        try
        {
            var resApi = new Result<List<JobSnapshotDto>>(JobPanelRules.Now(_jobs.Engine.Snapshot().Where(j => j.RepositoryId == RepositoryId)));
            return Ok(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get jobs at {dateTime}.", DateTime.Now);
            var resApi = new Result<List<JobSnapshotDto>>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // GET api/jobs/scheduled: the periodic jobs of the repository of the session (T.3b, the tab Scheduled): the ones of this Server, and
    // the ones another installation runs (T35).
    [HttpGet("scheduled")]
    public async Task<IActionResult> GetScheduled()
    {
        try
        {
            var settings = await _service.Jobs.GetSettingsAsync();
            var states = await _service.Jobs.GetStatesAsync();
            var resApi = new Result<List<JobScheduledDto>>();
            if (!settings.IsValid || !states.IsValid)
            {
                resApi.AddListErrorMessage(settings.ListErrorMessage);
                resApi.AddListErrorMessage(states.ListErrorMessage);
                return BadRequest(resApi);
            }
            var engine = _jobs.Engine;
            resApi.Entity = JobScheduledRules.Rows(RepositoryId, engine.PeriodicKinds(), settings.Entity, states.Entity, engine.Snapshot(),
                engine.Holder, DateTime.UtcNow);
            return Ok(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get scheduled jobs at {dateTime}.", DateTime.Now);
            var resApi = new Result<List<JobScheduledDto>>();
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // POST api/jobs/run/{kind}: «Run now» of a periodic job of this Server, asked for by the user (it goes to the tab Now).
    [HttpPost("run/{kind}")]
    [Authorize(Roles = "ProjectManager, Admin")]
    public IActionResult RunNow(string kind)
    {
        var resApi = new Result<Guid>();
        try
        {
            var periodic = _jobs.Engine.PeriodicKinds().FirstOrDefault(p => string.Equals(p.Kind, kind, StringComparison.OrdinalIgnoreCase));
            if (periodic == null)
            {
                resApi.AddErrorMessage(JobTexts.NotRunHere);
                return BadRequest(resApi);
            }
            resApi.Entity = _jobs.Engine.RunNow(RepositoryId, periodic.Kind, _service.UserIdentityName);
            return Ok(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Run job {kind} at {dateTime}.", kind, DateTime.Now);
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // GET api/jobs/settings: the settings of the periodic jobs of this Server in the repository of the session (saved, or their defaults).
    [HttpGet("settings")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetSettings()
    {
        var resApi = new Result<List<JobSettingsDto>>();
        try
        {
            var saved = await _service.Jobs.GetSettingsAsync();
            if (!saved.IsValid)
            {
                resApi.AddListErrorMessage(saved.ListErrorMessage);
                return BadRequest(resApi);
            }
            resApi.Entity = _jobs.Engine.PeriodicKinds().Select(p => saved.Entity.For(p.Kind, p.Defaults)).ToList();
            return Ok(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get jobs settings at {dateTime}.", DateTime.Now);
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // PUT api/jobs/settings: the settings an Admin edited (T34: one left as its defaults is not kept); noted in the history; the engine
    // reads them at once.
    [HttpPut("settings")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SaveSettings(List<JobSettingsDto> edited)
    {
        var resApi = new Result<List<JobSettingsDto>>();
        try
        {
            var periodic = _jobs.Engine.PeriodicKinds();
            if ((edited ?? new()).FirstOrDefault(e => !periodic.Any(p => string.Equals(p.Kind, e?.Kind, StringComparison.OrdinalIgnoreCase))) is { } other)
            {
                resApi.AddErrorMessage($"{JobTexts.KindName(other?.Kind)}: {JobTexts.NotRunHere}");
                return BadRequest(resApi);
            }
            var saved = await _service.Jobs.GetSettingsAsync();
            if (!saved.IsValid)
            {
                resApi.AddListErrorMessage(saved.ListErrorMessage);
                return BadRequest(resApi);
            }
            var result = await _service.Jobs.SaveSettingsAsync(JobScheduledRules.Merge(saved.Entity, edited, periodic));
            if (!result.IsValid)
            {
                resApi.AddListErrorMessage(result.ListErrorMessage);
                return BadRequest(resApi);
            }
            await _jobs.Engine.RefreshAsync(RepositoryId);
            resApi.Entity = periodic.Select(p => result.Entity.For(p.Kind, p.Defaults)).ToList();
            return Ok(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Save jobs settings at {dateTime}.", DateTime.Now);
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }

    // POST api/jobs/cancel/{jobId}: a queued job is taken out; a running one is asked to stop (what is done is kept).
    [HttpPost("cancel/{jobId}")]
    public IActionResult Cancel(Guid jobId)
    {
        var resApi = new Result();
        try
        {
            var job = _jobs.Engine.Get(jobId);
            if (job == null || job.RepositoryId != RepositoryId || !JobPanelRules.IsNow(job))
                resApi.AddErrorMessage("The job is no longer running nor queued.");
            else if (!JobPanelRules.CanCancel(job, _service.UserIdentityName, User.IsInRole(nameof(EnumRoles.Admin))))
                resApi.AddErrorMessage("Only who asked for this job, or an Admin, can cancel it.");
            else if (!_jobs.Engine.Cancel(jobId))
                resApi.AddErrorMessage("The job is no longer running nor queued.");
            return resApi.IsValid ? Ok(resApi) : BadRequest(resApi);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cancel job {jobId} at {dateTime}.", jobId, DateTime.Now);
            resApi.AddErrorMessage(ex.ToApiErrorMessage());
            return BadRequest(resApi);
        }
    }
}
