using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.Service.Jobs;

/// <summary>
/// A kind of background job (KNote's or KNote Atlas's), registered in the engine by each host (KntJobEngine.Register). A new background
/// job is one more IKntJob: never a timer or a Task.Run of its own.
/// </summary>
public interface IKntJob
{
    // "HistoryPurge", "SemanticIndex", "DocumentProcess"...: the key of its settings and of its state (JOBS/STATE:<kind>).
    string Kind { get; }

    KntJobTraits Traits { get; }

    // The settings of a periodic job before an Admin changes them (on, its schedule); null for the ones only asked for.
    JobSettingsDto DefaultSettings { get; }

    /// <summary>
    /// One run. Long work goes in units (a note, a resource) and checks context.Cancel (stop now) and context.Yield (stop after this unit,
    /// keeping what is done, and return MoreWork) between them. Its exceptions are a Failed run: the queue goes on.
    /// </summary>
    Task<KntJobOutcome> RunAsync(KntJobContext context);
}

/// <summary>
/// What a kind of job is: whose (each repository or the installation), its lane, its urgency by default, whether only one installation
/// does it (its lease), whether it is periodic (with settings and a state in the repository) and on which hosts it runs.
/// </summary>
public sealed record KntJobTraits(
    EnumJobScope Scope,
    EnumJobLane Lane,
    EnumJobPriority Priority,
    bool NeedsLease,
    bool Periodic,
    EnumJobHosts RunsOn);

/// <summary>How a run ended: its result, its message, how many items and failures, its details (JSON) and the notes it touched.</summary>
public sealed record KntJobOutcome(
    EnumJobRunResult Result,
    string Message = null,
    int Items = 0,
    int Failures = 0,
    string DetailsJson = null,
    IReadOnlyList<Guid> Notes = null)
{
    public static KntJobOutcome NothingToDo(string message = null) => new(EnumJobRunResult.NothingToDo, message);

    public static KntJobOutcome Done(int items = 0, string message = null) => new(EnumJobRunResult.Done, message, items);

    public static KntJobOutcome MoreWork(int items = 0, string message = null) => new(EnumJobRunResult.MoreWork, message, items);

    public static KntJobOutcome Failed(string message, int items = 0) => new(EnumJobRunResult.Failed, message, items, 1);

    public static KntJobOutcome Canceled(string message = null) => new(EnumJobRunResult.Canceled, message);
}

/// <summary>What a run receives: the service of its repository, its settings, what was asked, its tokens and where to report.</summary>
public sealed class KntJobContext
{
    private readonly Action<int, int, string> _report;

    internal KntJobContext(Guid jobId, Guid? repositoryId, string owner, bool automatic, IKntService service, JobSettingsDto settings,
        object request, IKntJobHost host, CancellationToken cancel, CancellationToken yield, Action<int, int, string> report)
    {
        JobId = jobId;
        RepositoryId = repositoryId;
        Owner = owner;
        Automatic = automatic;
        Service = service;
        Settings = settings;
        Request = request;
        Host = host;
        Cancel = cancel;
        Yield = yield;
        _report = report;
    }

    public Guid JobId { get; }

    // Null: a job of the installation.
    public Guid? RepositoryId { get; }

    // The user who asked for it (null: the repository's, by its schedule).
    public string Owner { get; }

    // Started by its schedule or a nudge, not by a person.
    public bool Automatic { get; }

    // The service of its repository, with the identity of the job (IKntJobHost.CreateService); null for a job of the installation.
    public IKntService Service { get; }

    // Its settings in the repository (the periodic ones), with the defaults of the kind for what was not saved.
    public JobSettingsDto Settings { get; }

    // What was asked (the document, the period...), for the ones asked for.
    public object Request { get; }

    public IKntJobHost Host { get; }

    // Stop now: the user canceled it or the engine stops.
    public CancellationToken Cancel { get; }

    // Yield: a more urgent job or a person waits for the lane; stop after this unit, keeping what is done, and return MoreWork.
    // An Interactive job is never asked to yield.
    public CancellationToken Yield { get; }

    public void Report(int done, int total, string text = null) => _report?.Invoke(done, total, text);
}

/// <summary>
/// What each host gives the engine (the Server and KNote Local; the desktop app): who the installation is, its repositories, the
/// services it runs jobs with and why a job cannot run there now.
/// </summary>
public interface IKntJobHost
{
    // The id of the installation (the holder of the leases): one for each Server or desktop app, kept between runs.
    string InstallationId { get; }

    string Computer { get; }

    // Server or Desktop.
    EnumJobHosts Kind { get; }

    // The user of the installation (the desktop app's); null in the Server.
    string UserName { get; }

    // «Background work on this computer» (T1): off, the automatic work of the Ai lane does not run here.
    bool AutomaticWork { get; }

    // The repositories of the installation (their RepositoryId).
    IReadOnlyList<Guid> Repositories();

    // The service of a repository to run a job with: userName null, the system (the automatic work); a user, the one who asked.
    IKntService CreateService(Guid repositoryId, string userName);

    // Null, or why the job cannot run here now (in words: a model this installation does not have...). Only for the automatic work.
    string CannotRun(Guid? repositoryId, IKntJob job);
}
