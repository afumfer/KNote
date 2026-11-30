using System;
using System.Collections.Generic;
using System.Linq;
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
/// The states, the settings and «Run now» come with the tab Scheduled (T.3).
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
