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
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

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
    private readonly KntJobEngine _engine;
    // The tests give their runners and the facade has its own engine (started and stopped with it).
    private readonly bool _ownsEngine;
    private readonly IndexRunner _indexRunner;
    private readonly ResourcesRunner _resourcesRunner;
    private readonly DocumentRunner _documentRunner;
    private readonly ILogger<KntAtlasJobs> _logger;

    public KntAtlasJobs(KntRepositories repositories, IAiChatClientProvider chatClients, KntJobsService jobs, ILogger<KntAtlasJobs> logger,
        IKntEmbeddingGenerators generators = null, IKntDocumentReader documentReader = null)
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
        foreach (var kind in Enum.GetValues<EnumAtlasJobKind>())
            _engine.Register(new KntDelegateJob(KindOf(kind),
                new KntJobTraits(EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Interactive, NeedsLease: false, Periodic: false,
                    RunsOn: EnumJobHosts.Server),
                context => RunAsync((KntAtlasJob)context.Request, context.Cancel)));
    }

    public static string KindOf(EnumAtlasJobKind kind) => kind switch
    {
        EnumAtlasJobKind.SemanticIndex => JobKinds.SemanticIndex,
        EnumAtlasJobKind.Resources => JobKinds.Resources,
        _ => JobKinds.DocumentProcess
    };

    #region Semantic index

    /// <summary>Queues a run of the repository's index, or gives the one it already has (running or queued).</summary>
    public SemanticIndexProgressDto EnqueueIndex(Guid repositoryId, string repositoryName, string userName, bool rebuild) =>
        (SemanticIndexProgressDto)Enqueue(new SemanticIndexJob(repositoryId, userName, rebuild)
        {
            Progress = new SemanticIndexProgressDto
            {
                RepositoryId = repositoryId,
                RepositoryName = repositoryName,
                RequestedBy = userName,
                Rebuild = rebuild,
                Phase = EnumSemanticIndexPhase.Queued
            }
        });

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
    /// Queues the summary of a long document with this model for this user, or gives the one the user already has in the
    /// repository (running or queued): each user has their own (D18).
    /// </summary>
    public DocumentProcessProgressDto EnqueueDocument(Guid repositoryId, string repositoryName, string userName,
        AiProviderRef provider, DocumentProcessRequestDto request) =>
        (DocumentProcessProgressDto)Enqueue(new DocumentProcessJob(repositoryId, userName, provider, request)
        {
            Progress = new DocumentProcessProgressDto
            {
                RepositoryId = repositoryId,
                RepositoryName = repositoryName,
                RequestedBy = userName,
                Kind = request.Kind,
                ResourceId = request.ResourceId,
                FileName = request.Kind == EnumDocumentProcessKind.PeriodSummary
                    ? (string.IsNullOrWhiteSpace(request.Period?.Subject) && request.Period?.Selection != null
                        ? PeriodSummaryRules.DefaultSubject(request.Period.Selection) : request.Period?.Subject)
                    : null,
                Model = provider?.Model,
                Phase = EnumDocumentProcessPhase.Queued
            }
        });

    /// <summary>The progress of the user's summary of a document in the repository (running, queued or the last one), or null.</summary>
    public DocumentProcessProgressDto GetDocumentProgress(Guid repositoryId, string userName) =>
        (DocumentProcessProgressDto)GetProgress(repositoryId, EnumAtlasJobKind.DocumentProcess, userName);

    /// <summary>Cancels the user's summary of a document: a queued one leaves the queue, a running one stops after its call.</summary>
    public bool CancelDocument(Guid repositoryId, string userName) => Cancel(repositoryId, EnumAtlasJobKind.DocumentProcess, userName);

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
            _lastJobs[key] = job;
            _jobIds[job] = _engine.Enqueue(job.RepositoryId, KindOf(job.Kind), request: job, owner: job.OwnerKey, userName: job.UserName);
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
        {
            if (!_lastJobs.TryGetValue((repositoryId, kind, owner), out var job) || job.IsFinished)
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

    // A run, in the Ai lane of the engine (the engine's token: canceled from the facade, the engine or the Server stopping).
    private async Task<KntJobOutcome> RunAsync(KntAtlasJob job, CancellationToken stoppingToken)
    {
        Update(job.MarkPreparing);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(job.Cancellation.Token, stoppingToken);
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
                    }, () => index.Progress, p => p.Copy());
                    var result = await _indexRunner(index, progress, cancellation.Token);
                    progress.Report(result.Entity ?? new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Failed, Message = result.ErrorMessage });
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
                    }, () => resources.Progress, p => p.Copy());
                    var result = await _resourcesRunner(resources, progress, cancellation.Token);
                    progress.Report(result.Entity ?? new ResourceProcessingProgressDto { Phase = EnumResourceProcessingPhase.Failed, Message = result.ErrorMessage });
                    // Something the index has to read again: a description, a summary or the text of a document.
                    if (result.Entity is { } done && (done.PhotosDescribed > 0 || done.DocumentsSummarized > 0 || done.DocumentsRead > 0 || done.PagesTranscribed > 0)
                        && resources.HasSemanticIndex)
                        EnqueueIndex(resources.RepositoryId, resources.Progress.RepositoryName, resources.UserName, false);
                    break;
                }
                case DocumentProcessJob document:
                {
                    var progress = new JobProgress<DocumentProcessProgressDto>(this, document, (current, value) =>
                    {
                        value.RepositoryId = current.RepositoryId;
                        value.RepositoryName = current.RepositoryName ?? value.RepositoryName;
                        value.RequestedBy = current.RequestedBy;
                        value.Model ??= current.Model;
                        document.Progress = value;
                    }, () => document.Progress, p => p.Copy());
                    var result = await _documentRunner(document, progress, cancellation.Token);
                    progress.Report(result.Entity ?? new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Failed, Message = result.ErrorMessage });
                    // The new note (also what was translated of a translation canceled), for the search by meaning.
                    if (result.Entity?.NoteId != null && document.HasSemanticIndex)
                        EnqueueIndex(document.RepositoryId, document.Progress.RepositoryName, document.UserName, false);
                    break;
                }
            }
            return KntJobOutcome.Done();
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

        public JobProgress(KntAtlasJobs jobs, KntAtlasJob job, Action<T, T> keep, Func<T> current, Func<T, T> copy)
        {
            _jobs = jobs;
            _keep = keep;
            _current = current;
            _copy = copy;
        }

        public void Report(T value)
        {
            var progress = _copy(value);
            _jobs.Update(() => _keep(_current(), progress));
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
    // Whose run it is, besides the repository and the kind: null, of the repository (one for all); the user, one per user (D18).
    public virtual string OwnerKey => null;
    public CancellationTokenSource Cancellation { get; } = new();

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
    }

    public override EnumAtlasJobKind Kind => EnumAtlasJobKind.DocumentProcess;
    public override string OwnerKey => UserName;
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
