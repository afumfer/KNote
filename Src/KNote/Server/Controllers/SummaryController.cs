using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Server.Ai;
using KNote.Server.Helpers;
using KNote.Service.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using KNote.Server.Resources;

namespace KNote.Server.Controllers;

// KNote Atlas, stage 2: the summaries, in the session's repository. 2.1a: the summary of a long document of a note (CU-43), and
// 2.1b its translation, a run of KntAtlasJobs of the user who asks (one per user, D18), with a chat model of the Server (the
// default one, or the alias asked for). The roles of the commands apply (EnforceAuthorization), as in the assistant.
[Authorize]
[ApiController]
[Route("api/summaries")]
public class SummaryController : ControllerBase
{
    private const string StaffRoles = "Staff, ProjectManager, Admin";

    private readonly IKntService _service;
    private readonly AiProvidersCatalog _providers;
    private readonly KntRepositories _repositories;
    private readonly KntAtlasJobs _jobs;
    private readonly IAiChatClientProvider _chatClients;
    private readonly ILogger<SummaryController> _logger;

    public SummaryController(IKntService service, IHttpContextAccessor httpContextAccessor, AiProvidersCatalog providers,
        KntRepositories repositories, KntAtlasJobs jobs, IAiChatClientProvider chatClients, ILogger<SummaryController> logger)
    {
        _service = service;
        _service.Logger = logger;
        _service.UserIdentityName = httpContextAccessor.HttpContext.User?.Identity?.Name;
        _providers = providers;
        _repositories = repositories;
        _jobs = jobs;
        _chatClients = chatClients;
        _logger = logger;
    }

    // What the summary or the translation of a document would take (pages, calls and time).
    [HttpPost("documents/estimate")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> EstimateDocument([FromBody] DocumentProcessRequestDto request, CancellationToken cancellationToken) =>
        RunAsync(nameof(EstimateDocument), async () =>
        {
            var (provider, error) = await ProviderAsync(request);
            if (error != null)
                return error.As<DocumentProcessEstimateDto>();

            _service.EnforceAuthorization = true;
            // An extraction without its concepts asks the AI for them (stage 5).
            var estimate = await AiDocumentProcessor.EstimateAsync(_service, provider, request, _logger, cancellationToken,
                p => _chatClients.Create(p, []));
            // What it would wait for in the queue of the Server (T.3a, T24).
            if (estimate.IsValid && estimate.Entity != null)
                estimate.Entity.JobsAhead = _jobs.AiJobsAhead();
            return estimate;
        });

    // Queues the summary or the translation of a document, a period summary (2.5, Kind PeriodSummary) or an extraction of knowledge
    // (stage 5, Kind Extraction), for the user: several, one after another (T.3a, T24); exactly the same request gives the run there is, and too many of the user, an error.
    [HttpPost("documents")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> SummarizeDocument([FromBody] DocumentProcessRequestDto request) =>
        RunAsync(nameof(SummarizeDocument), async () =>
        {
            var (provider, error) = await ProviderAsync(request);
            if (error != null)
                return error.As<DocumentProcessProgressDto>();

            var repository = _repositories.ForUser(User);
            return _jobs.EnqueueDocument(repository.RepositoryId, repository.RepositoryRef.Name, User?.Identity?.Name, provider, request);
        });

    // The user's runs in this repository (T29): running, queued and the last finished ones, the newest first.
    [HttpGet("documents/runs")]
    [Authorize(Roles = StaffRoles)]
    public IActionResult GetDocumentRuns() =>
        Ok(new Result<List<DocumentProcessProgressDto>>(_jobs.GetDocumentRuns(_repositories.ForUser(User).RepositoryId, User?.Identity?.Name)));

    // The translations of a document, the last one first (2.1b: «Continue» goes on with one not finished).
    [HttpGet("documents/{resourceId:guid}/translations")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> GetDocumentTranslations(Guid resourceId) =>
        RunAsync(nameof(GetDocumentTranslations), async () =>
        {
            _service.EnforceAuthorization = true;
            return await _service.Summaries.GetDocumentTranslationsAsync(resourceId);
        });

    // Cancels one run of the user (T29): false if it is not theirs or it ended.
    [HttpPost("documents/cancel/{jobId:guid}")]
    [Authorize(Roles = StaffRoles)]
    public IActionResult CancelDocument(Guid jobId) =>
        Ok(new Result<bool>(_jobs.CancelDocument(_repositories.ForUser(User).RepositoryId, User?.Identity?.Name, jobId)));

    // KNote Atlas 2.2 (D3): the noise policy of the session's repository. Reading it and its recount, anyone with a session;
    // keeping it, ProjectManager and Admin, as its command.
    [HttpGet("noise-policy")]
    public Task<IActionResult> GetNoisePolicy() =>
        RunAsync(nameof(GetNoisePolicy), () => _service.Summaries.GetNoisePolicyAsync());

    [HttpPost("noise-policy")]
    [Authorize(Roles = "ProjectManager, Admin")]
    public Task<IActionResult> SaveNoisePolicy([FromBody] NoisePolicyDto policy) =>
        RunAsync(nameof(SaveNoisePolicy), () => _service.Summaries.SaveNoisePolicyAsync(policy ?? new NoisePolicyDto()));

    [HttpPost("noise-policy/count")]
    public Task<IActionResult> CountNoise([FromBody] NoisePolicyDto policy) =>
        RunAsync(nameof(CountNoise), () => _service.Summaries.CountNoiseAsync(policy ?? new NoisePolicyDto()));

    // KNote Atlas, stage 5 (5.2b, K35): the saved extractions of the session's repository, for «Extract knowledge» (Staff, as its
    // command). Their «Update» is a run of the queue (POST documents, Kind Extraction with UpdateNoteId).
    [HttpGet("extractions")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> GetSavedExtractions() =>
        RunAsync(nameof(GetSavedExtractions), () => _service.Summaries.GetSavedExtractionsAsync());

    // KNote Atlas, stage 3b (B16, B20): the scheduled summaries of the session's repository, ProjectManager and Admin, as their commands
    // (they carry email addresses). «Run now» marks the schedule and nudges the job in the Server's engine (if another installation keeps
    // it, that one makes it at its next run: the notice says so).
    [HttpGet("schedules")]
    [Authorize(Roles = "ProjectManager, Admin")]
    public Task<IActionResult> GetScheduledSummaries() =>
        RunAsync(nameof(GetScheduledSummaries), () => _service.Summaries.GetScheduledSummariesAsync());

    [HttpPut("schedules")]
    [Authorize(Roles = "ProjectManager, Admin")]
    public Task<IActionResult> SaveScheduledSummaries([FromBody] ScheduledSummariesDto schedules) =>
        RunAsync(nameof(SaveScheduledSummaries), () => _service.Summaries.SaveScheduledSummariesAsync(schedules ?? new ScheduledSummariesDto()));

    [HttpPost("schedules/{scheduleId:guid}/run")]
    [Authorize(Roles = "ProjectManager, Admin")]
    public Task<IActionResult> RunScheduledSummaryNow(Guid scheduleId) =>
        RunAsync(nameof(RunScheduledSummaryNow), async () =>
        {
            var marked = await _service.Summaries.RunScheduledSummaryNowAsync(scheduleId);
            if (marked.IsValid && _service.RepositoryRef?.RepositoryId is Guid repositoryId)
                _jobs.Engine.RunNow(repositoryId, JobKinds.ScheduledSummaries, _service.UserIdentityName);
            return marked;
        });

    // KNote Atlas 2.3 (CU-15): the selection of the notes of a summary, without the AI, and the changes of «Review selection», kept
    // in «Note relevance». Staff+, with the roles of the commands (EnforceAuthorization).
    [HttpPost("selection")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> PrepareSelection([FromBody] NoteSelectionRequestDto request, CancellationToken cancellationToken) =>
        RunAsync(nameof(PrepareSelection), () =>
        {
            _service.EnforceAuthorization = true;
            return _service.Summaries.PrepareSelectionAsync(request, cancellationToken);
        });

    // 2.4 (D9, C2): asks the AI about a batch of doubtful notes and keeps its answers in «Note relevance»; the client asks the batches
    // one by one (cancelled with the request).
    [HttpPost("selection/classify")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> ClassifyDoubtful([FromBody] NoteClassificationRequestDto request, CancellationToken cancellationToken) =>
        RunAsync(nameof(ClassifyDoubtful), async () =>
        {
            var (provider, error) = await ProviderForAsync(request?.ProviderAlias);
            if (error != null)
                return error.As<List<RelevanceAiAnswerDto>>();

            _service.EnforceAuthorization = true;
            var chatClient = _chatClients.Create(provider, []);
            return await AiNoteClassifier.ClassifyAsync(_service, chatClient, provider, request?.NoteIds ?? new(), _logger, cancellationToken);
        });

    [HttpPost("relevance/corrections")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> SaveRelevanceCorrections([FromBody] RelevanceCorrectionsSaveDto changes) =>
        RunAsync(nameof(SaveRelevanceCorrections), () =>
        {
            _service.EnforceAuthorization = true;
            return _service.Summaries.SaveRelevanceCorrectionsAsync(changes ?? new RelevanceCorrectionsSaveDto());
        });

    // The chat provider asked for or, without one, the repository's recommended LLM if this Server has it, else the default one.
    private async Task<(AiProviderRef Provider, Result Error)> ProviderAsync(DocumentProcessRequestDto request)
    {
        // A period summary (2.5) has no document: its period. An extraction (stage 5), its request.
        var missingWhat = request == null ? ServerTexts.Summary_TheDocumentIsRequired
            : request.Kind == EnumDocumentProcessKind.PeriodSummary ? (request.Period?.Selection == null ? ServerTexts.Summary_ThePeriodOfTheSummaryIs : null)
            : request.Kind == EnumDocumentProcessKind.Extraction ? DocumentProcessRules.ExtractionError(request)
            : request.Kind == EnumDocumentProcessKind.KnowledgeCard ? DocumentProcessRules.KnowledgeCardError(request)
            : request.ResourceId == Guid.Empty ? ServerTexts.Summary_TheDocumentIsRequired : null;
        if (missingWhat != null)
        {
            var missing = new Result();
            missing.AddErrorMessage(missingWhat);
            return (null, missing);
        }
        return await ProviderForAsync(request.ProviderAlias);
    }

    // The chat provider of the alias or, without one, the repository's recommended LLM if this Server has it, else the default one.
    private async Task<(AiProviderRef Provider, Result Error)> ProviderForAsync(string providerAlias)
    {
        var error = new Result();
        AiProviderRef provider;
        if (string.IsNullOrWhiteSpace(providerAlias))
        {
            var models = await _service.SystemValues.GetRepositoryAiModelsAsync();
            provider = AiProviderSelection.ForRepository(_providers.ChatProviders, models.Entity?.LlmModel, _providers.Default);
        }
        else
            provider = _providers.Find(providerAlias);
        if (provider == null)
        {
            error.AddErrorMessage(string.IsNullOrWhiteSpace(providerAlias)
                ? ServerTexts.Summary_ThisServerHasNoAIModel
                : string.Format(ServerTexts.Summary_TheAIProviderIsNotConfigured, providerAlias));
            return (null, error);
        }
        return (provider, null);
    }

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

internal static class SummaryControllerResults
{
    // The errors of a Result as a Result<T>, for an action that answers with T.
    public static Result<T> As<T>(this Result result)
    {
        var typed = new Result<T>();
        typed.AddErrors(result);
        return typed;
    }
}
