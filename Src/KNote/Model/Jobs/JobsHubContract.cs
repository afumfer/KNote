using System;

namespace KNote.Model.Jobs;

/// <summary>
/// The hub of the background jobs of the Server (SignalR, Server/Hubs/JobsHub, J7, T.2b), as the Web uses it: any user with a session
/// (its JWT as the access_token of the connection). Each connection is in the group of the repository of its token, and receives the jobs
/// of that repository as they change (JobChanged with a JobSnapshotDto, at most 4 progress events per second and job). The jobs as they
/// are when the panel opens: GET api/jobs.
/// </summary>
public static class JobsHubContract
{
    // Relative to the application's base (/KNote).
    public const string Path = "/jobshub";

    /// <summary>Server -> client: (JobSnapshotDto job) a job of the repository changed.</summary>
    public const string JobChanged = "JobChanged";

    public static string RepositoryGroup(Guid repositoryId) => $"jobs:{repositoryId}";
}
