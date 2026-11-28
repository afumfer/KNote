using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KNote.Server.Helpers;

public static class KntJobsExtensions
{
    public static IServiceCollection KntAddJobs(this IServiceCollection services)
    {
        services.AddSingleton<KntJobsService>();
        services.AddHostedService(provider => provider.GetRequiredService<KntJobsService>());
        return services;
    }
}

/// <summary>
/// The job engine of the Server (KNote's background jobs, 03-Trabajos.md, T.2a): created with the Server, with KNote's jobs registered
/// (the purge of the history, the Email alarms); KNote Atlas registers its own (KntAtlasJobs). It starts and stops with the Server.
/// </summary>
public sealed class KntJobsService : BackgroundService
{
    public KntJobsService(KntRepositories repositories, IHostEnvironment environment, EmailAlarmsJob emailAlarms, ILogger<KntJobsService> logger)
    {
        Host = new ServerJobHost(repositories, environment.ContentRootPath, logger);
        Engine = new KntJobEngine(Host, new KntJobEngineOptions { Logger = logger });
        Engine.Register(new HistoryPurgeJob());
        Engine.Register(emailAlarms);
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
/// What the Server gives its job engine: its repositories (KntRepositories, also after a reload), a service of the system for the
/// automatic work (without user, the history origin KNote; disposed when the engine releases it) and who it is (an id stable between
/// restarts: the computer and the folder of the application).
/// </summary>
public sealed class ServerJobHost : IKntJobHost
{
    private readonly KntRepositories _repositories;
    private readonly ILogger _logger;

    public ServerJobHost(KntRepositories repositories, string contentRootPath, ILogger logger)
    {
        _repositories = repositories;
        _logger = logger;
        InstallationId = KntInstallationId.From("server", Environment.MachineName, contentRootPath);
    }

    public string InstallationId { get; }

    public string Computer => Environment.MachineName;

    public EnumJobHosts Kind => EnumJobHosts.Server;

    public string UserName => null;

    public bool AutomaticWork => true;

    public IReadOnlyList<Guid> Repositories() => _repositories.All.Select(r => r.RepositoryId).ToList();

    public IKntService CreateService(Guid repositoryId, string userName)
    {
        var repository = _repositories.Find(repositoryId)
            ?? throw new InvalidOperationException("The repository is no longer in this Server.");
        var service = _repositories.CreateService(repository, userName, null);
        service.Logger = _logger;
        // What a job writes is KNote's work, for the history (H11).
        service.HistoryOrigin = EnumHistoryOrigin.KNote;
        return service;
    }

    public void ReleaseService(IKntService service) => (service as IDisposable)?.Dispose();

    public string CannotRun(Guid? repositoryId, IKntJob job) => null;
}
