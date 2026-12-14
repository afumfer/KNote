using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Ai;
using KNote.Ai.Jobs;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Server.Ai;
using KNote.Server.Local;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace KNote.Server.Helpers;

public static class KntAtlasJobsExtensions
{
    public static IServiceCollection KntAddAtlasJobs(this IServiceCollection services)
    {
        services.AddSingleton<KntAtlasJobs>();
        services.AddHostedService(provider => provider.GetRequiredService<KntAtlasJobs>());
        return services;
    }
}

public enum EnumAtlasJobKind
{
    SemanticIndex,
    Resources,
    // KNote Atlas, stage 2 (D18): a summary of a long document, one per user.
    DocumentProcess
}

/// <summary>
/// The long runs of KNote Atlas in the Server's repositories (D11): the semantic index (create, update or rebuild),
/// «Process pending resources» (stage 4) and the summaries (stage 2). Since T.2a of the background jobs, a facade of the Server's job
/// engine (KntJobsService): each run is a job of the Ai lane, so one at a time in the whole Server, whatever the repository and the kind
/// (with one Ollama, two runs at once would only compete for the same model), and the light work (the purge, the Email alarms) goes on
/// in its own lane. Its methods and results are the same as before. One run per repository and kind (and user, for the summaries),
/// running or queued: asking for another one gives the one there is. Each run has its own IKntService of its repository, with the user
/// who asked for it (the request's service is gone when the request ends). A run that fails does not stop the queue. The progress of
/// the last run of each repository and kind is kept (in memory) to be shown after it ends. When a run of resources describes something
/// in a repository with a semantic index, its update is queued.
/// </summary>
public class KntAtlasJobs : BackgroundService
{
    // A run of the indexer or of the resources for a job (the tests give their own).
    public delegate Task<Result<SemanticIndexProgressDto>> IndexRunner(SemanticIndexJob job, IProgress<SemanticIndexProgressDto> progress,
        CancellationToken cancellationToken);
    public delegate Task<Result<ResourceProcessingProgressDto>> ResourcesRunner(ResourceProcessingJob job,
        IProgress<ResourceProcessingProgressDto> progress, CancellationToken cancellationToken);
    public delegate Task<Result<DocumentProcessProgressDto>> DocumentRunner(DocumentProcessJob job,
        IProgress<DocumentProcessProgressDto> progress, CancellationToken cancellationToken);

    private readonly object _lock = new();
    private readonly Dictionary<(Guid, EnumAtlasJobKind, string), KntAtlasJob> _lastJobs = new();
    // The job of the engine of each run.
    private readonly Dictionary<KntAtlasJob, Guid> _jobIds = new();
    // The order the runs were asked for (the newest first in the lists).
    private long _sequence;
    private readonly KntJobEngine _engine;

    // The engine its runs go through (the Server's, or its own in the tests): what the panel «Background jobs» shows of them.
    public KntJobEngine Engine => _engine;

    // The tests give their runners and the facade has its own engine (started and stopped with it).
    private readonly bool _ownsEngine;
    private readonly IndexRunner _indexRunner;
    private readonly ResourcesRunner _resourcesRunner;
    private readonly DocumentRunner _documentRunner;
    private readonly ILogger<KntAtlasJobs> _logger;

    public KntAtlasJobs(KntRepositories repositories, IAiChatClientProvider chatClients, KntJobsService jobs, ILogger<KntAtlasJobs> logger,
        IKntEmbeddingGenerators generators = null, IKntDocumentReader documentReader = null, AiProvidersCatalog providers = null,
        IEmailSender emailSender = null, IOptions<EmailConfig> email = null, KntLocalData localData = null)
    {
        _logger = logger;
        _documentReader = documentReader;
        _indexRunner = (job, progress, cancellationToken) => RunIndexWithServiceAsync(repositories, generators, job, progress, cancellationToken);
        _resourcesRunner = (job, progress, cancellationToken) =>
            RunResourcesWithServiceAsync(repositories, generators, chatClients, job, progress, cancellationToken);
        _documentRunner = (job, progress, cancellationToken) =>
            RunDocumentWithServiceAsync(repositories, generators, chatClients, job, progress, cancellationToken);
        _engine = jobs.Engine;
        RegisterKinds();
        // KNote Atlas, stage 3a (A1): the maintenance of the photos and the documents, off by default, with the Server's chat providers
        // (the repository's recommended LLM among them); when it did something, the index as after «Process pending resources».
        _engine.Register(new ResourcesMaintenanceJob(() => providers?.ChatProviders ?? [], provider => chatClients.Create(provider, []),
            service => IndexAfter(service.RepositoryRef?.RepositoryId ?? Guid.Empty, service.RepositoryRef?.Name, null, AtlasJobProgress.AfterResources)));
        // KNote Atlas, stage 3b (B17-B19): the scheduled summaries, on by default (without schedules it does nothing), with the recommended LLM
        // among the Server's chat providers, emailed with the Server's account (the "Email" section; in KNote Local, This computer › Email).
        _engine.Register(new ScheduledSummariesJob(() => providers?.ChatProviders ?? [], provider => chatClients.Create(provider, []),
            () => email?.Value is { } config && !string.IsNullOrWhiteSpace(config.Host) && !string.IsNullOrWhiteSpace(config.FromAddress)
                ? SmtpSettings.FromConfig(config) : null,
            emailSender, localData != null ? "The email account of this computer is not configured (This computer › Email)"
                : "The email account of this Server is not configured (the \"Email\" section: Host, FromAddress)"));
        // KNote Atlas, stage 5 (K14): the maintenance of the knowledge base, off by default, with the recommended LLM among the Server's chat
        // providers.
        _engine.Register(new KnowledgeMaintenanceJob(() => providers?.ChatProviders ?? [], provider => chatClients.Create(provider, [])));
    }

    private readonly IKntDocumentReader _documentReader;

    public KntAtlasJobs(IndexRunner indexRunner, ResourcesRunner resourcesRunner, ILogger<KntAtlasJobs> logger,
        DocumentRunner documentRunner = null)
    {
        _indexRunner = indexRunner;
        _resourcesRunner = resourcesRunner;
        _documentRunner = documentRunner;
        _logger = logger;
        _engine = new KntJobEngine(new RunnersHost(), new KntJobEngineOptions { Logger = logger });
        _ownsEngine = true;
        RegisterKinds();
    }

    // The three kinds of KNote Atlas in the engine: the Ai lane, asked for by a person; each one runs its KntAtlasJob (the request).
    private void RegisterKinds()
    {
        _engine.Changed += OnEngineChanged;
        foreach (var kind in Enum.GetValues<EnumAtlasJobKind>())
            _engine.Register(new KntDelegateJob(KindOf(kind),
                new KntJobTraits(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Interactive, NeedsLease: false, Periodic: false,
                    RunsOn: EnumJobHosts.Server),
                context => RunAsync((KntAtlasJob)context.Request, context)));
    }

    public static string KindOf(EnumAtlasJobKind kind) => kind switch
    {
        EnumAtlasJobKind.SemanticIndex => JobKinds.SemanticIndex,
        EnumAtlasJobKind.Resources => JobKinds.Resources,
        _ => JobKinds.DocumentProcess
    };

    #region Semantic index

    /// <summary>
    /// Queues a run of the repository's index, or gives the one it already has (running or queued). cause: KNote asks for it itself, after
    /// another run (a summary, the resources): the panel shows it as KNote's, with why it is there (T.2b).
    /// </summary>
    public SemanticIndexProgressDto EnqueueIndex(Guid repositoryId, string repositoryName, string userName, bool rebuild, string cause = null) =>
        (SemanticIndexProgressDto)Enqueue(new SemanticIndexJob(repositoryId, userName, rebuild)
        {
            Cause = cause,
            Progress = new SemanticIndexProgressDto
            {
                RepositoryId = repositoryId,
                RepositoryName = repositoryName,
                RequestedBy = userName,
                Rebuild = rebuild,
                Phase = EnumSemanticIndexPhase.Queued
            }
        });

    /// <summary>
    /// The index after a summary, a translation or the resources (T.2b), started by KNote: the update of always or, with the maintenance of
    /// the index active (stage 3a, A8), a nudge of the maintenance if this Server keeps it, and nothing if another installation does.
    /// </summary>
    private void IndexAfter(Guid repositoryId, string repositoryName, string userName, string cause)
    {
        var (keeper, mine) = _engine.Keeper(repositoryId, JobKinds.IndexMaintenance);
        if (keeper == null)
            EnqueueIndex(repositoryId, repositoryName, userName, false, cause);
        else if (mine)
            _engine.Nudge(repositoryId, JobKinds.IndexMaintenance, TimeSpan.Zero);
    }

    /// <summary>The progress of the repository's index run (running, queued or the last one finished), or null.</summary>
    public SemanticIndexProgressDto GetIndexProgress(Guid repositoryId) =>
        (SemanticIndexProgressDto)GetProgress(repositoryId, EnumAtlasJobKind.SemanticIndex);

    /// <summary>Whether the repository has an index run running or queued (the search does not bring the index up to date then).</summary>
    public bool IsIndexBusy(Guid repositoryId) => IsBusy(repositoryId, EnumAtlasJobKind.SemanticIndex);

    /// <summary>Cancels the repository's index run: a queued one leaves the queue, a running one stops after its note.</summary>
    public bool CancelIndex(Guid repositoryId) => Cancel(repositoryId, EnumAtlasJobKind.SemanticIndex);

    #endregion

    #region Resources

    /// <summary>Queues a run of «Process pending resources» with this model, or gives the one the repository already has.</summary>
    public ResourceProcessingProgressDto EnqueueResources(Guid repositoryId, string repositoryName, string userName,
        AiProviderRef provider, ResourceProcessingOptionsDto options) =>
        (ResourceProcessingProgressDto)Enqueue(new ResourceProcessingJob(repositoryId, userName, provider, options)
        {
            Progress = new ResourceProcessingProgressDto
            {
                RepositoryId = repositoryId,
                RepositoryName = repositoryName,
                RequestedBy = userName,
                Model = provider?.Model,
                Phase = EnumResourceProcessingPhase.Queued
            }
        });

    public ResourceProcessingProgressDto GetResourcesProgress(Guid repositoryId) =>
        (ResourceProcessingProgressDto)GetProgress(repositoryId, EnumAtlasJobKind.Resources);

    public bool IsResourcesBusy(Guid repositoryId) => IsBusy(repositoryId, EnumAtlasJobKind.Resources);

    /// <summary>Cancels the repository's run of resources: a queued one leaves the queue, a running one stops at once.</summary>
    public bool CancelResources(Guid repositoryId) => Cancel(repositoryId, EnumAtlasJobKind.Resources);

    #endregion

    #region Long documents (stage 2)

    /// <summary>
    /// Queues an extended summary, a translation, a period summary or an extraction of knowledge with this model for this user (T.3a,
    /// T24): several of a user, one after another. Exactly the same request (DocumentProcessRules.RunKey, T27) gives the run there is, queued or running; a user with
    /// DocumentProcessRules.MaxPerUser queued or running in the repository can't queue another one (T28).
    /// </summary>
    public Result<DocumentProcessProgressDto> EnqueueDocument(Guid repositoryId, string repositoryName, string userName,
        AiProviderRef provider, DocumentProcessRequestDto request)
    {
        var job = new DocumentProcessJob(repositoryId, userName, provider, request)
        {
            Progress = new DocumentProcessProgressDto
            {
                RepositoryId = repositoryId,
                RepositoryName = repositoryName,
                RequestedBy = userName,
                Kind = request.Kind,
                ResourceId = request.ResourceId,
                FileName = request.Kind switch
                {
                    EnumDocumentProcessKind.PeriodSummary => string.IsNullOrWhiteSpace(request.Period?.Subject) && request.Period?.Selection != null
                        ? PeriodSummaryRules.DefaultSubject(request.Period.Selection) : request.Period?.Subject,
                    // An extraction (stage 5): its request, cut.
                    EnumDocumentProcessKind.Extraction => ExtractionDocument.Topic(request.Extraction?.Request),
                    _ => null
                },
                Model = provider?.Model,
                Phase = EnumDocumentProcessPhase.Queued
            }
        };
        lock (_lock)
        {
            var result = new Result<DocumentProcessProgressDto>();
            var runs = DocumentRunsOf(repositoryId, userName);
            if (!runs.Any(r => r.OwnerKey == job.OwnerKey && !r.IsFinished) && !DocumentProcessRules.CanQueue(runs.Count(r => !r.IsFinished)))
            {
                result.AddErrorMessage(SummaryTexts.TooMany);
                return result;
            }
            result.Entity = (DocumentProcessProgressDto)Enqueue(job);
            ForgetOldDocumentRuns(repositoryId, userName);
            return result;
        }
    }

    /// <summary>
    /// The user's extended summaries, translations and period summaries in the repository (T29, T30): the ones running and queued and the
    /// last finished ones (DocumentProcessRules.KeepFinished, in memory), the newest first.
    /// </summary>
    public List<DocumentProcessProgressDto> GetDocumentRuns(Guid repositoryId, string userName)
    {
        lock (_lock)
            return DocumentRunsOf(repositoryId, userName).Select(job => (DocumentProcessProgressDto)Snapshot(job)).ToList();
    }

    /// <summary>Cancels one run of the user (T24): a queued one leaves the queue, a running one stops after its call. False if it is not theirs or ended.</summary>
    public bool CancelDocument(Guid repositoryId, string userName, Guid jobId)
    {
        lock (_lock)
        {
            var job = DocumentRunsOf(repositoryId, userName).FirstOrDefault(j => _jobIds.TryGetValue(j, out var id) && id == jobId);
            return job != null && Cancel(job);
        }
    }

    /// <summary>The jobs of the Ai lane running or queued now in the Server (T24): what a new run would wait for (the estimates).</summary>
    public int AiJobsAhead() =>
        _engine.Snapshot().Count(j => j.Lane == EnumJobLane.Ai && (j.State == EnumJobState.Running || j.QueuePosition != null));

    // The runs of documents of a user in a repository, the newest first (under the lock).
    private List<DocumentProcessJob> DocumentRunsOf(Guid repositoryId, string userName) =>
        _lastJobs.Values.OfType<DocumentProcessJob>()
            .Where(j => j.RepositoryId == repositoryId && string.Equals(j.UserName, userName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(j => j.Sequence)
            .ToList();

    // Only the last finished runs of a user are kept (T30).
    private void ForgetOldDocumentRuns(Guid repositoryId, string userName)
    {
        foreach (var old in DocumentRunsOf(repositoryId, userName).Where(j => j.IsFinished).Skip(DocumentProcessRules.KeepFinished))
        {
            _lastJobs.Remove((old.RepositoryId, old.Kind, old.OwnerKey));
            _jobIds.Remove(old);
        }
    }

    #endregion

    private object Enqueue(KntAtlasJob job)
    {
        lock (_lock)
        {
            var key = (job.RepositoryId, job.Kind, job.OwnerKey);
            if (_lastJobs.TryGetValue(key, out var current) && !current.IsFinished)
                return Snapshot(current);

            if (_lastJobs.TryGetValue(key, out var previous))
                _jobIds.Remove(previous);
            job.Sequence = ++_sequence;
            _lastJobs[key] = job;
            var jobId = job is SemanticIndexJob { Cause: not null }
                ? _engine.EnqueueAutomatic(job.RepositoryId, KindOf(job.Kind), request: job, owner: job.OwnerKey, userName: job.UserName)
                : _engine.Enqueue(job.RepositoryId, KindOf(job.Kind), request: job, owner: job.OwnerKey, userName: job.UserName);
            _jobIds[job] = jobId;
            if (job is DocumentProcessJob document)
                document.Progress.JobId = jobId;
            return Snapshot(job);
        }
    }

    private object GetProgress(Guid repositoryId, EnumAtlasJobKind kind, string owner = null)
    {
        lock (_lock)
            return _lastJobs.TryGetValue((repositoryId, kind, owner), out var job) ? Snapshot(job) : null;
    }

    private bool IsBusy(Guid repositoryId, EnumAtlasJobKind kind, string owner = null)
    {
        lock (_lock)
            return _lastJobs.TryGetValue((repositoryId, kind, owner), out var job) && !job.IsFinished;
    }

    private bool Cancel(Guid repositoryId, EnumAtlasJobKind kind, string owner = null)
    {
        lock (_lock)
            return _lastJobs.TryGetValue((repositoryId, kind, owner), out var job) && Cancel(job);
    }

    private bool Cancel(KntAtlasJob job)
    {
        lock (_lock)
        {
            if (job.IsFinished)
                return false;

            // Queued: it leaves the queue of the engine; running: it is asked to stop.
            if (_jobIds.TryGetValue(job, out var jobId) && _engine.Get(jobId)?.State == EnumJobState.Ready && _engine.Cancel(jobId))
                job.MarkCanceled();
            else
                job.Cancellation.Cancel();
            return true;
        }
    }

    // With the engine of the Server, KntJobsService starts and stops it; with its own (the tests), the facade.
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_ownsEngine)
            return;
        _engine.Start();
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_ownsEngine)
            await _engine.StopAsync();
        await base.StopAsync(cancellationToken);
    }

    // A run, in the Ai lane of the engine (the engine's token: canceled from the facade, the engine or the Server stopping). Its progress
    // goes also to the engine (T.2b: the column Progress and the state of the panel, AtlasJobProgress).
    private async Task<KntJobOutcome> RunAsync(KntAtlasJob job, KntJobContext context)
    {
        Update(job.MarkPreparing);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(job.Cancellation.Token, context.Cancel);
        void Report(AtlasJobProgress.Line line) => context.Report(line.Done, line.Total, line.Text);
        // How it ended, for the engine and its row in the history (T46).
        var outcome = KntJobOutcome.Done();
        try
        {
            switch (job)
            {
                case SemanticIndexJob index:
                {
                    var progress = new JobProgress<SemanticIndexProgressDto>(this, index, (current, value) =>
                    {
                        value.RepositoryId = current.RepositoryId;
                        value.RepositoryName = current.RepositoryName ?? value.RepositoryName;
                        value.RequestedBy = current.RequestedBy;
                        value.Rebuild = current.Rebuild;
                        index.Progress = value;
                    }, () => index.Progress, p => p.Copy(), p => Report(AtlasJobProgress.Of(p, index.Cause)));
                    var result = await _indexRunner(index, progress, cancellation.Token);
                    progress.Report(result.Entity ?? new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Failed, Message = result.ErrorMessage });
                    outcome = KntAtlasOutcomes.Of(index.Progress);
                    break;
                }
                case ResourceProcessingJob resources:
                {
                    var progress = new JobProgress<ResourceProcessingProgressDto>(this, resources, (current, value) =>
                    {
                        value.RepositoryId = current.RepositoryId;
                        value.RepositoryName = current.RepositoryName ?? value.RepositoryName;
                        value.RequestedBy = current.RequestedBy;
                        value.Model ??= current.Model;
                        resources.Progress = value;
                    }, () => resources.Progress, p => p.Copy(), p => Report(AtlasJobProgress.Of(p)));
                    var result = await _resourcesRunner(resources, progress, cancellation.Token);
                    progress.Report(result.Entity ?? new ResourceProcessingProgressDto { Phase = EnumResourceProcessingPhase.Failed, Message = result.ErrorMessage });
                    outcome = KntAtlasOutcomes.Of(resources.Progress);
                    // Something the index has to read again: a description, a summary or the text of a document.
                    if (result.Entity is { } done && (done.PhotosDescribed > 0 || done.DocumentsSummarized > 0 || done.DocumentsRead > 0 || done.PagesTranscribed > 0)
                        && resources.HasSemanticIndex)
                        IndexAfter(resources.RepositoryId, resources.Progress.RepositoryName, resources.UserName, AtlasJobProgress.AfterResources);
                    break;
                }
                case DocumentProcessJob document:
                {
                    var progress = new JobProgress<DocumentProcessProgressDto>(this, document, (current, value) =>
                    {
                        value.JobId = current.JobId;
                        value.RepositoryId = current.RepositoryId;
                        value.RepositoryName = current.RepositoryName ?? value.RepositoryName;
                        value.RequestedBy = current.RequestedBy;
                        value.Model ??= current.Model;
                        document.Progress = value;
                    }, () => document.Progress, p => p.Copy(), p => Report(AtlasJobProgress.Of(p)));
                    var result = await _documentRunner(document, progress, cancellation.Token);
                    progress.Report(result.Entity ?? new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Failed, Message = result.ErrorMessage });
                    outcome = KntAtlasOutcomes.Of(document.Progress);
                    // The new note (also what was translated of a translation canceled), for the search by meaning.
                    if (result.Entity?.NoteId != null && document.HasSemanticIndex)
                        IndexAfter(document.RepositoryId, document.Progress.RepositoryName, document.UserName,
                            AtlasJobProgress.AfterNote(result.Entity.NoteNumber));
                    break;
                }
            }
            return outcome;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Update(job.MarkCanceled);
            return KntJobOutcome.Canceled();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "KNote Atlas, {kind} of the repository {repositoryId}", job.Kind, job.RepositoryId);
            Update(() => job.MarkFailed(ex.Message));
            return KntJobOutcome.Failed(ex.Message);
        }
    }

    private async Task<Result<SemanticIndexProgressDto>> RunIndexWithServiceAsync(KntRepositories repositories,
        IKntEmbeddingGenerators generators, SemanticIndexJob job, IProgress<SemanticIndexProgressDto> progress,
        CancellationToken cancellationToken)
    {
        var repository = repositories.Find(job.RepositoryId);
        if (repository == null)
            return NoRepository(new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Failed });

        using var service = repositories.CreateService(repository, job.UserName, null);
        service.EmbeddingGenerators = generators;
        service.DocumentReader = _documentReader;
        service.Logger = _logger;
        // What it writes is KNote's work for the user, for the history (H11).
        service.HistoryOrigin = EnumHistoryOrigin.KNote;
        return await service.SemanticSearch.RunIndexAsync(new SemanticIndexRunRequest
        {
            Rebuild = job.Rebuild,
            Progress = progress,
            CancellationToken = cancellationToken
        });
    }

    private async Task<Result<ResourceProcessingProgressDto>> RunResourcesWithServiceAsync(KntRepositories repositories,
        IKntEmbeddingGenerators generators, IAiChatClientProvider chatClients, ResourceProcessingJob job,
        IProgress<ResourceProcessingProgressDto> progress, CancellationToken cancellationToken)
    {
        var repository = repositories.Find(job.RepositoryId);
        if (repository == null)
            return NoRepository(new ResourceProcessingProgressDto { Phase = EnumResourceProcessingPhase.Failed });

        using var service = repositories.CreateService(repository, job.UserName, null);
        service.EmbeddingGenerators = generators;
        service.DocumentReader = _documentReader;
        service.Logger = _logger;
        // What it writes is KNote's work for the user, for the history (H11).
        service.HistoryOrigin = EnumHistoryOrigin.KNote;
        // The roles of the commands apply, as in a request of the assistant.
        service.EnforceAuthorization = true;

        var index = await service.SemanticSearch.GetIndexStatusAsync();
        job.HasSemanticIndex = index.IsValid && index.Entity?.Status != EnumSemanticIndexStatus.None;

        var chatClient = chatClients.Create(job.Provider, []);
        return await AiResourceProcessor.ProcessAsync(service, chatClient, job.Provider, job.Options, progress, _logger, cancellationToken);
    }

    private async Task<Result<DocumentProcessProgressDto>> RunDocumentWithServiceAsync(KntRepositories repositories,
        IKntEmbeddingGenerators generators, IAiChatClientProvider chatClients, DocumentProcessJob job,
        IProgress<DocumentProcessProgressDto> progress, CancellationToken cancellationToken)
    {
        var repository = repositories.Find(job.RepositoryId);
        if (repository == null)
            return NoRepository(new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Failed });

        using var service = repositories.CreateService(repository, job.UserName, null);
        service.EmbeddingGenerators = generators;
        service.DocumentReader = _documentReader;
        service.Logger = _logger;
        // What it writes is KNote's work for the user, for the history (H11).
        service.HistoryOrigin = EnumHistoryOrigin.KNote;
        // The roles of the commands apply, as in a request of the assistant.
        service.EnforceAuthorization = true;

        var index = await service.SemanticSearch.GetIndexStatusAsync();
        job.HasSemanticIndex = index.IsValid && index.Entity?.Status != EnumSemanticIndexStatus.None;

        return await AiDocumentProcessor.ProcessAsync(service, provider => chatClients.Create(provider, []), job.Provider, job.Request,
            progress, _logger, cancellationToken);
    }

    private static Result<T> NoRepository<T>(T failed)
    {
        var result = new Result<T>(failed);
        result.AddErrorMessage("The repository is no longer in this Server.");
        return result;
    }

    private void Update(Action update)
    {
        lock (_lock)
            update();
    }

    // A run ended in the engine without running (canceled while queued from the panel «Background jobs», api/jobs/cancel, or the engine
    // stopping): its window has to know it. Without this it stayed «Queued» for ever, its «Cancel» did nothing and a new run of its kind
    // was never queued (the facade gave the one there was).
    private void OnEngineChanged(JobSnapshotDto snapshot)
    {
        if (snapshot.Result == null)
            return;
        lock (_lock)
        {
            var job = _jobIds.FirstOrDefault(pair => pair.Value == snapshot.JobId).Key;
            if (job != null && !job.IsFinished)
                job.MarkCanceled();
        }
    }

    // A copy of the job's progress, with its position in the queue of the Ai lane (1: the next one; 0: running or finished).
    private object Snapshot(KntAtlasJob job) =>
        job.Snapshot(!job.IsFinished && _jobIds.TryGetValue(job, out var jobId) ? _engine.Get(jobId)?.QueuePosition ?? 0 : 0);

    // The engine of the tests: no repositories of its own (each run makes its service with its runner).
    private sealed class RunnersHost : IKntJobHost
    {
        public string InstallationId => "atlas-jobs-tests";
        public string Computer => Environment.MachineName;
        public EnumJobHosts Kind => EnumJobHosts.Server;
        public string UserName => null;
        public bool AutomaticWork => true;
        public IReadOnlyList<Guid> Repositories() => Array.Empty<Guid>();
        public IKntService CreateService(Guid repositoryId, string userName) => null;
        public void ReleaseService(IKntService service) { }
        public string CannotRun(Guid? repositoryId, IKntJob job) => null;
    }

    // What the runner reports, kept with the job's own data (repository and user).
    private sealed class JobProgress<T> : IProgress<T>
    {
        private readonly KntAtlasJobs _jobs;
        private readonly Action<T, T> _keep;
        private readonly Func<T> _current;
        private readonly Func<T, T> _copy;
        private readonly Action<T> _toEngine;

        public JobProgress(KntAtlasJobs jobs, KntAtlasJob job, Action<T, T> keep, Func<T> current, Func<T, T> copy, Action<T> toEngine)
        {
            _jobs = jobs;
            _keep = keep;
            _current = current;
            _copy = copy;
            _toEngine = toEngine;
        }

        public void Report(T value)
        {
            var progress = _copy(value);
            _jobs.Update(() => _keep(_current(), progress));
            _toEngine(progress);
        }
    }
}

/// <summary>A run of KntAtlasJobs: its repository, the user who asked for it, its cancellation and its progress.</summary>
public abstract class KntAtlasJob
{
    protected KntAtlasJob(Guid repositoryId, string userName)
    {
        RepositoryId = repositoryId;
        UserName = userName;
    }

    public abstract EnumAtlasJobKind Kind { get; }
    public Guid RepositoryId { get; }
    public string UserName { get; }
    // Whose run it is, besides the repository and the kind: null, of the repository (one for all); of the documents, the user and the
    // request (several of a user since T.3a, T24: one for each different request).
    public virtual string OwnerKey => null;
    public CancellationTokenSource Cancellation { get; } = new();
    // When it was asked for, among the runs of the facade.
    public long Sequence { get; internal set; }

    internal abstract bool IsFinished { get; }
    internal abstract void MarkPreparing();
    internal abstract void MarkCanceled();
    internal abstract void MarkFailed(string message);
    internal abstract object Snapshot(int queuePosition);
}

public sealed class SemanticIndexJob : KntAtlasJob
{
    public SemanticIndexJob(Guid repositoryId, string userName, bool rebuild) : base(repositoryId, userName)
    {
        Rebuild = rebuild;
    }

    public override EnumAtlasJobKind Kind => EnumAtlasJobKind.SemanticIndex;
    public bool Rebuild { get; }
    // Why KNote updates the index itself (after a summary, the resources: AtlasJobProgress); null, asked for by a person.
    public string Cause { get; init; }
    public SemanticIndexProgressDto Progress { get; set; }

    internal override bool IsFinished => Progress.IsFinished;
    internal override void MarkPreparing() => Progress.Phase = EnumSemanticIndexPhase.Preparing;
    internal override void MarkCanceled() => Progress.Phase = EnumSemanticIndexPhase.Canceled;

    internal override void MarkFailed(string message)
    {
        Progress.Phase = EnumSemanticIndexPhase.Failed;
        Progress.Message = message;
    }

    internal override object Snapshot(int queuePosition)
    {
        var progress = Progress.Copy();
        progress.QueuePosition = queuePosition;
        return progress;
    }
}

public sealed class ResourceProcessingJob : KntAtlasJob
{
    public ResourceProcessingJob(Guid repositoryId, string userName, AiProviderRef provider, ResourceProcessingOptionsDto options)
        : base(repositoryId, userName)
    {
        Provider = provider;
        Options = options;
    }

    public override EnumAtlasJobKind Kind => EnumAtlasJobKind.Resources;
    public AiProviderRef Provider { get; }
    public ResourceProcessingOptionsDto Options { get; }
    public ResourceProcessingProgressDto Progress { get; set; }
    // Whether the repository has a semantic index (its update is queued when the run describes something).
    public bool HasSemanticIndex { get; set; }

    internal override bool IsFinished => Progress.IsFinished;
    internal override void MarkPreparing() => Progress.Phase = EnumResourceProcessingPhase.Preparing;
    internal override void MarkCanceled() => Progress.Phase = EnumResourceProcessingPhase.Canceled;

    internal override void MarkFailed(string message)
    {
        Progress.Phase = EnumResourceProcessingPhase.Failed;
        Progress.Message = message;
    }

    internal override object Snapshot(int queuePosition)
    {
        var progress = Progress.Copy();
        progress.QueuePosition = queuePosition;
        return progress;
    }
}

public sealed class DocumentProcessJob : KntAtlasJob
{
    public DocumentProcessJob(Guid repositoryId, string userName, AiProviderRef provider, DocumentProcessRequestDto request)
        : base(repositoryId, userName)
    {
        Provider = provider;
        Request = request;
        _ownerKey = $"{userName}|{DocumentProcessRules.RunKey(request)}";
    }

    private readonly string _ownerKey;

    public override EnumAtlasJobKind Kind => EnumAtlasJobKind.DocumentProcess;
    // The user and the request (T27): exactly the same request gives the same run.
    public override string OwnerKey => _ownerKey;
    public AiProviderRef Provider { get; }
    public DocumentProcessRequestDto Request { get; }
    public DocumentProcessProgressDto Progress { get; set; }
    // Whether the repository has a semantic index (its update is queued when the summary is kept).
    public bool HasSemanticIndex { get; set; }

    internal override bool IsFinished => Progress.IsFinished;
    internal override void MarkPreparing() => Progress.Phase = EnumDocumentProcessPhase.Preparing;
    internal override void MarkCanceled() => Progress.Phase = EnumDocumentProcessPhase.Canceled;

    internal override void MarkFailed(string message)
    {
        Progress.Phase = EnumDocumentProcessPhase.Failed;
        Progress.Message = message;
    }

    internal override object Snapshot(int queuePosition)
    {
        var progress = Progress.Copy();
        progress.QueuePosition = queuePosition;
        return progress;
    }
}
