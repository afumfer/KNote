using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using KNote.Server.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace KNote.Server.Helpers;

public static class KntJobsExtensions
{
    public static IServiceCollection KntAddJobs(this IServiceCollection services)
    {
        services.AddSingleton<KntJobsService>();
        services.AddHostedService(provider => provider.GetRequiredService<KntJobsService>());
        services.AddSingleton<IKntIndexRefresher, ServerIndexRefresher>();
        // Where the service of each request runs (T51: the Application info notices it hands over are noted with it).
        services.AddSingleton<IKntJobHost>(provider => provider.GetRequiredService<KntJobsService>().Host);
        return services;
    }
}

/// <summary>
/// The job engine of the Server (KNote's background jobs, 03-Trabajos.md, T.2a): created with the Server, with KNote's jobs registered
/// (the purge of the history, the Email alarms, the quick update of the semantic index that a search asks for); KNote Atlas registers its
/// own (KntAtlasJobs). It starts and stops with the Server. Each change of a job goes to the Web through JobsHub (T.2b), to the group of
/// its repository.
/// </summary>
public sealed class KntJobsService : BackgroundService
{
    private readonly IHubContext<JobsHub> _hub;
    private readonly ILogger _logger;

    public KntJobsService(KntRepositories repositories, IHostEnvironment environment, EmailAlarmsJob emailAlarms, IServiceProvider provider,
        IHubContext<JobsHub> hub, ILogger<KntJobsService> logger)
    {
        _hub = hub;
        _logger = logger;
        Host = new ServerJobHost(repositories, environment.ContentRootPath, provider, logger);
        Engine = new KntJobEngine(Host, new KntJobEngineOptions { Logger = logger });
        Engine.Register(new HistoryPurgeJob());
        Engine.Register(emailAlarms);
        Engine.Register(new IndexRefreshJob());
        // KNote Atlas, stage 3a (A1): the maintenance of the semantic index, off by default.
        Engine.Register(new IndexMaintenanceJob());
        // KNote Atlas, stage 3b (B6): the suggested relations, off by default.
        Engine.Register(new RelationsMaintenanceJob());
        Engine.Changed += OnChanged;
    }

    // To the Web (JobsHub): the jobs of a repository, to its group; the engine's events already come at most 4 a second for each job.
    private void OnChanged(JobSnapshotDto job)
    {
        if (job.RepositoryId is not Guid repositoryId || repositoryId == Guid.Empty)
            return;
        _ = SendAsync(repositoryId, job);
    }

    private async Task SendAsync(Guid repositoryId, JobSnapshotDto job)
    {
        try
        {
            await _hub.Clients.Group(JobsHubContract.RepositoryGroup(repositoryId)).SendAsync(JobsHubContract.JobChanged, job);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The change of the job {kind} could not be sent to the Web.", job.Kind);
        }
    }

    public KntJobEngine Engine { get; }

    public ServerJobHost Host { get; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Engine.Start();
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
        // The queued jobs are canceled, the running ones asked to stop and waited for, and the leases released.
        await Engine.StopAsync();
        await base.StopAsync(cancellationToken);
    }
}

/// <summary>
/// What the Server gives its job engine: its repositories (KntRepositories, also after a reload), a service for each use (for the
/// automatic work without user, or the one who asked for it; the history origin KNote; with the Server's embedding models and reader of
/// documents, as the service of a request; disposed when the engine releases it) and who it is (an id stable between restarts: the
/// computer and the folder of the application).
/// </summary>
public sealed class ServerJobHost : IKntJobHost
{
    private readonly KntRepositories _repositories;
    private readonly IServiceProvider _provider;
    private readonly ILogger _logger;

    public ServerJobHost(KntRepositories repositories, string contentRootPath, IServiceProvider provider, ILogger logger)
    {
        _repositories = repositories;
        _provider = provider;
        _logger = logger;
        InstallationId = KntInstallationId.From("server", Environment.MachineName, contentRootPath);
    }

    public string InstallationId { get; }

    public string Computer => Environment.MachineName;

    public EnumJobHosts Kind => EnumJobHosts.Server;

    public string UserName => null;

    // «Background work on this computer» (T1, T36): Jobs:AutomaticWork, on by default (KNote Local keeps it in knote-local.json).
    public bool AutomaticWork => _provider?.GetService<IConfiguration>()?.GetValue("Jobs:AutomaticWork", true) ?? true;

    public IReadOnlyList<Guid> Repositories() => _repositories.All.Select(r => r.RepositoryId).ToList();

    public IKntService CreateService(Guid repositoryId, string userName)
    {
        var repository = _repositories.Find(repositoryId)
            ?? throw new InvalidOperationException("The repository is no longer in this Server.");
        var service = _repositories.CreateService(repository, userName, null);
        service.Logger = _logger;
        service.EmbeddingGenerators = _provider?.GetService<IKntEmbeddingGenerators>();
        service.DocumentReader = _provider?.GetService<IKntDocumentReader>();
        // What a job writes is KNote's work, for the history (H11).
        service.HistoryOrigin = EnumHistoryOrigin.KNote;
        return service;
    }

    public void ReleaseService(IKntService service) => (service as IDisposable)?.Dispose();

    public string CannotRun(Guid? repositoryId, IKntJob job) => null;
}

/// <summary>
/// Who brings the semantic index up to date for the searches of the Server (J6, T5, T14): the IndexRefreshJob of the repository of the
/// service in the Server's engine, asked for by the user of the request (one at most for each repository, queued or running).
/// </summary>
public sealed class ServerIndexRefresher : IKntIndexRefresher
{
    private readonly KntJobsService _jobs;

    public ServerIndexRefresher(KntJobsService jobs)
    {
        _jobs = jobs;
    }

    public bool Request(IKntService service)
    {
        var repositoryId = service?.RepositoryRef?.RepositoryId ?? Guid.Empty;
        if (repositoryId == Guid.Empty)
            return false;
        _jobs.Engine.Enqueue(repositoryId, JobKinds.IndexRefresh, userName: service.UserIdentityName);
        return true;
    }

    // Stage 3a, A3: a note changed; the maintenance of the index runs 5 minutes after the last change, and the suggested relations 6
    // (stage 3b, B24), if they are kept here: the engine
    // does nothing with a nudge of a job it does not run.
    public void Nudge(IKntService service)
    {
        var repositoryId = service?.RepositoryRef?.RepositoryId ?? Guid.Empty;
        if (repositoryId != Guid.Empty)
        {
            _jobs.Engine.Nudge(repositoryId, JobKinds.IndexMaintenance, IndexMaintenanceJob.NudgeDelay);
            // Stage 3b, B24: the suggested relations, after the index.
            _jobs.Engine.Nudge(repositoryId, JobKinds.RelationsMaintenance, RelationsMaintenanceJob.NudgeDelay);
        }
    }
}
