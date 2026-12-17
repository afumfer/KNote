using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Server.Helpers;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Tests.Helpers;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace KNote.Tests.InProcessIntegrationTests;

/// <summary>
/// KNote's background jobs through the Server (T.2b): GET api/jobs (what runs and what is queued in the session's repository, any user),
/// POST api/jobs/cancel/{id} (whoever asked for it; an Admin, any), the hub /jobshub (the changes of the jobs of the session's repository)
/// and the search by meaning that never indexes inside the request (J6, T5): it asks the Server's engine for the update of the pending
/// notes (IndexRefreshJob), which brings them up to date in the background, and the hub says when it ended.
/// </summary>
[TestClass]
public class JobsInProcessTests
{
    private const string Model = "fake-embed";

    private static KNoteWebApplicationFactory _factory = null!;
    private static HttpClient _admin = null!;
    private static FakeEmbeddingGenerators _models = null!;

    [ClassInitialize]
    public static async Task ClassInitialize(TestContext context)
    {
        _models = new FakeEmbeddingGenerators(Model);
        (_factory, _admin) = await InProcessTestHost.CreateAuthenticatedClientAsync(factory =>
            factory.TestServices = services => services.AddSingleton<IKntEmbeddingGenerators>(_models));

        var service = Service();
        Assert.IsTrue((await service.SystemValues.SaveRepositoryAiModelsAsync(new RepositoryAiModelsDto { EmbeddingModel = Model })).IsValid);
        await AddNoteAsync(service, "Spectrum", "Replaced the keyboard membrane of the Spectrum.");
        var run = await service.SemanticSearch.RunIndexAsync(new SemanticIndexRunRequest());
        Assert.IsTrue(run.IsValid, run.ErrorMessage);
    }

    [ClassCleanup]
    public static async Task ClassCleanup()
    {
        _admin.Dispose();
        await _factory.DisposeAsync();
    }

    [TestMethod]
    public async Task ASearch_AsksTheEngineForTheUpdate_WhichBringsTheNoteUpToDate_AndTheHubSaysWhenItEnds()
    {
        var (guest, token) = await GuestClientAsync();
        using var _ = guest;
        await using var hub = NewConnection(token);
        var ended = new TaskCompletionSource<JobSnapshotDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<JobSnapshotDto>(JobsHubContract.JobChanged, job =>
        {
            if (job.Kind == JobKinds.IndexRefresh && job.Result != null)
                ended.TrySetResult(job);
        });
        await hub.StartAsync();
        var service = Service();
        var pending = await AddNoteAsync(service, "Volcano", "Lava eruption of the volcano in the island.");

        var found = await ReadAsync<SemanticSearchResultDto>(await guest.PostAsJsonAsync("api/semantic/search",
            new SemanticSearchRequestDto { Text = "lava eruption volcano island" }));

        Assert.IsTrue(found.IndexBeingUpdated, "asked for, in the background");
        Assert.IsTrue(found.PendingNotes >= 1);
        var job = await ended.Task.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.AreEqual(EnumJobRunResult.Done, job.Result);
        Assert.AreEqual(RepositoryId, job.RepositoryId);

        var again = await ReadAsync<SemanticSearchResultDto>(await guest.PostAsJsonAsync("api/semantic/search",
            new SemanticSearchRequestDto { Text = "lava eruption volcano island" }));
        Assert.AreEqual(pending.NoteId, again.Notes.First().NoteId);
    }

    [TestMethod]
    public async Task TheJobsOfTheRepository_AreSeenByAnyUser_AndCanceledByWhoAskedOrAnAdmin()
    {
        var jobs = _factory.Services.GetRequiredService<KntJobsService>();
        var blocking = new TestJob("__Blocking__", EnumJobLane.Light, EnumJobPriority.Interactive);
        jobs.Engine.Register(blocking);
        var jobId = jobs.Engine.Enqueue(RepositoryId, blocking.Kind, userName: "someone-else");
        var (guest, _) = await GuestClientAsync();
        using var __ = guest;

        var now = await ReadAsync<List<JobSnapshotDto>>(await guest.GetAsync("api/jobs"));
        var byGuest = await guest.PostAsync($"api/jobs/cancel/{jobId}", null);
        var byAdmin = await _admin.PostAsync($"api/jobs/cancel/{jobId}", null);
        var outcome = await jobs.Engine.CompletionAsync(jobId).WaitAsync(TimeSpan.FromSeconds(10));
        var unknown = await _admin.PostAsync($"api/jobs/cancel/{Guid.NewGuid()}", null);

        var shown = now.Single(j => j.JobId == jobId);
        Assert.AreEqual(("someone-else", RepositoryId), (shown.RequestedBy, shown.RepositoryId));
        Assert.AreEqual(HttpStatusCode.BadRequest, byGuest.StatusCode);
        StringAssert.Contains((await byGuest.Content.ReadFromJsonAsync<Result>())!.ErrorMessage, "Only who asked for this job, or an Admin");
        Assert.AreEqual(HttpStatusCode.OK, byAdmin.StatusCode);
        Assert.AreEqual(EnumJobRunResult.Canceled, outcome.Result);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("api/jobs")).StatusCode);
    }

    [TestMethod]
    public async Task Scheduled_IsSeenByAnyUser_RunNowIsForProjectManagersAndUp()
    {
        var (guest, _) = await GuestClientAsync();
        using var __ = guest;
        using var manager = await NewClientAsync(nameof(EnumRoles.ProjectManager));

        var rows = await ReadAsync<List<JobScheduledDto>>(await guest.GetAsync("api/jobs/scheduled"));
        var purge = rows.Single(r => r.Kind == JobKinds.HistoryPurge);
        Assert.IsTrue(purge.RunsHere);
        Assert.AreEqual(TimeSpan.FromHours(3), purge.Settings.Schedule.At);
        Assert.IsFalse(string.IsNullOrEmpty(purge.HandledBy));

        Assert.AreEqual(HttpStatusCode.Forbidden, (await guest.PostAsync($"api/jobs/run/{JobKinds.HistoryPurge}", null)).StatusCode);
        var jobId = await ReadAsync<Guid>(await manager.PostAsync($"api/jobs/run/{JobKinds.HistoryPurge}", null));
        var jobs = _factory.Services.GetRequiredService<KntJobsService>();
        var outcome = await jobs.Engine.CompletionAsync(jobId).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.AreNotEqual(EnumJobRunResult.Failed, outcome.Result, outcome.Message);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await manager.PostAsync($"api/jobs/run/{JobKinds.SemanticIndex}", null)).StatusCode,
            "only the periodic jobs of this Server");
    }

    [TestMethod]
    public async Task TheRunsOfTheServersJobs_AreInRepositoryChanges_ForAnyUser_WithTheNotesTheyTouched()
    {
        // An old row of a job (past the 90 days) and a note: «Run now» of the purge deletes the row and notes its own run (T.3c).
        var service = Service();
        var note = await AddNoteAsync(service, "Touched by a job", "Text");
        var old = new KLogDto
        {
            KLogId = Guid.NewGuid(), EntityName = HistoryEntities.Job, EntityId = JobLogRules.JobId(JobKinds.Resources),
            ActionType = nameof(EnumHistoryAction.Ran), Origin = nameof(EnumHistoryOrigin.KNote), RegistryDateTime = DateTime.Now.AddDays(-120),
            LastDateTime = DateTime.Now.AddDays(-120), RegistryMessage = "1 run", EntityTitle = "Process pending resources",
            ChangeDetails = new JobRunDetailsDto { Runs = 1, Notes = { new JobNoteDto { NoteId = note.NoteId, NoteNumber = note.NoteNumber, Topic = note.Topic } } }.ToJson()
        };
        Assert.IsTrue((await service.Repository.History.WriteAsync(new KLogWriteDto { Row = old })).IsValid);
        var recent = new KLogDto
        {
            KLogId = Guid.NewGuid(), EntityName = HistoryEntities.Job, EntityId = JobLogRules.JobId(JobKinds.DocumentProcess),
            ActionType = nameof(EnumHistoryAction.Ran), Origin = nameof(EnumHistoryOrigin.KNote), RegistryDateTime = DateTime.Now.AddMinutes(-5),
            LastDateTime = DateTime.Now.AddMinutes(-5), RegistryMessage = "1 run", EntityTitle = "Summaries, extractions and cards",
            ChangeDetails = new JobRunDetailsDto { Runs = 1, Notes = { new JobNoteDto { NoteId = note.NoteId, NoteNumber = note.NoteNumber, Topic = note.Topic } } }.ToJson()
        };
        Assert.IsTrue((await service.Repository.History.WriteAsync(new KLogWriteDto { Row = recent })).IsValid);
        using var manager = await NewClientAsync(nameof(EnumRoles.ProjectManager));
        var jobId = await ReadAsync<Guid>(await manager.PostAsync($"api/jobs/run/{JobKinds.HistoryPurge}", null));
        var outcome = await _factory.Services.GetRequiredService<KntJobsService>().Engine.CompletionAsync(jobId).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.AreEqual(EnumJobRunResult.Done, outcome.Result, outcome.Message);

        var (guest, _) = await GuestClientAsync();
        using var __ = guest;
        var page = await ReadAsync<RepositoryChangesPageDto>(await guest.PostAsJsonAsync("api/history/changes",
            new RepositoryChangesQueryDto { EntityName = HistoryEntities.Job, From = DateTime.Today.AddDays(-200) }));

        Assert.IsFalse(page.Rows.Any(r => r.KLogId == old.KLogId), "deleted by the purge");
        var purge = page.Rows.First(r => r.EntityTitle == "History purge");
        StringAssert.Contains(purge.RegistryMessage, "job row removed");
        Assert.IsFalse(string.IsNullOrEmpty(purge.UserName), "asked for by the manager");
        Assert.AreEqual(nameof(EnumHistoryOrigin.KNote), purge.Origin);
        CollectionAssert.AreEqual(new[] { note.NoteId },
            JobLogRules.NotesToOpen(page.Rows.Single(r => r.KLogId == recent.KLogId), page.ExistingNotes).Select(n => n.NoteId).ToList());
    }

    [TestMethod]
    public async Task TheSettings_AreForAdmins_AndAJobLeftAsItsDefaults_IsNotKept()
    {
        using var manager = await NewClientAsync(nameof(EnumRoles.ProjectManager));
        Assert.AreEqual(HttpStatusCode.Forbidden, (await manager.GetAsync("api/jobs/settings")).StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, (await manager.PutAsJsonAsync("api/jobs/settings", new List<JobSettingsDto>())).StatusCode);

        var settings = await ReadAsync<List<JobSettingsDto>>(await _admin.GetAsync("api/jobs/settings"));
        var purge = settings.Single(s => s.Kind == JobKinds.HistoryPurge);
        purge.Schedule.At = TimeSpan.FromHours(4);
        await ReadAsync<List<JobSettingsDto>>(await _admin.PutAsJsonAsync("api/jobs/settings", new List<JobSettingsDto> { purge }));

        var rows = await ReadAsync<List<JobScheduledDto>>(await _admin.GetAsync("api/jobs/scheduled"));
        Assert.AreEqual("Every day at 04:00", JobTexts.Schedule(rows.Single(r => r.Kind == JobKinds.HistoryPurge).Settings));
        using (var service = _factory.CreateServiceForRepository(0))
            Assert.AreEqual(TimeSpan.FromHours(4), (await service.Jobs.GetSettingsAsync()).Entity.Jobs.Single(j => j.Kind == JobKinds.HistoryPurge).Schedule.At);

        purge.Schedule.At = TimeSpan.FromHours(3);
        await ReadAsync<List<JobSettingsDto>>(await _admin.PutAsJsonAsync("api/jobs/settings", new List<JobSettingsDto> { purge }));
        using (var service = _factory.CreateServiceForRepository(0))
            Assert.IsFalse((await service.Jobs.GetSettingsAsync()).Entity.Jobs.Any(j => j.Kind == JobKinds.HistoryPurge), "back to its defaults (T34)");

        purge.Schedule = new JobScheduleDto();
        Assert.AreEqual(HttpStatusCode.BadRequest, (await _admin.PutAsJsonAsync("api/jobs/settings", new List<JobSettingsDto> { purge })).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await _admin.PutAsJsonAsync("api/jobs/settings",
            new List<JobSettingsDto> { new() { Kind = JobKinds.SemanticIndex, Schedule = new JobScheduleDto { EveryMinutes = 5 } } })).StatusCode);
    }

    [TestMethod]
    public async Task TheEmailAlarms_AreOffInTheRepositoryUntilAnAdminTurnsThemOn_AndThenWaitForTheEmailAccountOfTheServer()
    {
        // T40: turned on and scheduled in the repository, not in the Server's configuration; off by default, with a lease.
        var rows = await ReadAsync<List<JobScheduledDto>>(await _admin.GetAsync("api/jobs/scheduled"));
        var alarms = rows.Single(r => r.Kind == JobKinds.EmailAlarms);
        Assert.IsFalse(alarms.Settings.Enabled);
        Assert.AreEqual(1, alarms.Settings.Schedule.EveryMinutes);
        Assert.AreEqual(JobTexts.Off, JobTexts.Schedule(alarms.Settings));

        // «Run now» of the alarms turned off sends nothing.
        using var manager = await NewClientAsync(nameof(EnumRoles.ProjectManager));
        var jobs = _factory.Services.GetRequiredService<KntJobsService>();
        var jobId = await ReadAsync<Guid>(await manager.PostAsync($"api/jobs/run/{JobKinds.EmailAlarms}", null));
        var outcome = await jobs.Engine.CompletionAsync(jobId).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.AreEqual((EnumJobRunResult.NothingToDo, JobTexts.TurnedOff), (outcome.Result, outcome.Message));

        // Turned on: without the Server's email account (the "Email" section of the tests is empty), it waits and says why.
        var on = alarms.Settings.Copy();
        on.Kind = JobKinds.EmailAlarms;
        on.Enabled = true;
        try
        {
            await ReadAsync<List<JobSettingsDto>>(await _admin.PutAsJsonAsync("api/jobs/settings", new List<JobSettingsDto> { on }));
            JobScheduledDto row = null;
            for (var i = 0; i < 50 && row?.Reason?.Contains("email account") != true; i++)
            {
                if (i > 0)
                    await Task.Delay(100);
                row = (await ReadAsync<List<JobScheduledDto>>(await _admin.GetAsync("api/jobs/scheduled"))).Single(r => r.Kind == JobKinds.EmailAlarms);
            }
            Assert.IsTrue(row!.Settings.Enabled);
            Assert.AreEqual((EnumJobState.Waiting, "The email account of this Server is not configured (the \"Email\" section: Host, FromAddress)"),
                (row.State, row.Reason));
        }
        finally
        {
            // Back to its defaults: not kept.
            await ReadAsync<List<JobSettingsDto>>(await _admin.PutAsJsonAsync("api/jobs/settings", new List<JobSettingsDto> { alarms.Settings }));
        }
    }

    private const string Password = "InProcess-Test-Password-1!";

    // KNote Atlas, stage 3a (A8): with the maintenance of the index on and kept by this Server, the search does not ask for the update and
    // says who brings the notes up to date.
    [TestMethod]
    public async Task WithTheIndexMaintenanceOn_TheSearchDoesNotAskForTheUpdate_AndSaysThisServerBringsTheNotesUpToDate()
    {
        var service = Service();
        var engine = _factory.Services.GetRequiredService<KntJobsService>().Engine;
        var settings = (await service.Jobs.GetSettingsAsync()).Entity;
        try
        {
            settings.Jobs.Add(new JobSettingsDto
            {
                Kind = JobKinds.IndexMaintenance, Enabled = true, Schedule = new JobScheduleDto { EveryMinutes = 15 }, MaxItems = 50
            });
            Assert.IsTrue((await service.Jobs.SaveSettingsAsync(settings)).IsValid);
            await engine.RefreshAsync(RepositoryId);
            await engine.TickAsync();
            await JobTestWaits.Until(() => engine.Keeper(RepositoryId, JobKinds.IndexMaintenance).Mine
                && engine.Snapshot().Any(j => j.Kind == JobKinds.IndexMaintenance && j.State == EnumJobState.Scheduled),
                "the Server keeps the maintenance and its first run ends");
            var (guest, _) = await GuestClientAsync();
            using var client = guest;
            await AddNoteAsync(service, "Glacier", "Ice of the glacier in the high mountains.");

            var found = await ReadAsync<SemanticSearchResultDto>(await guest.PostAsJsonAsync("api/semantic/search",
                new SemanticSearchRequestDto { Text = "glacier ice mountains" }));

            Assert.IsTrue(found.PendingNotes >= 1);
            Assert.AreEqual(("this Server", false), (found.IndexMaintainedBy, found.IndexBeingUpdated));
        }
        finally
        {
            settings.Jobs.RemoveAll(j => j.Kind == JobKinds.IndexMaintenance);
            Assert.IsTrue((await service.Jobs.SaveSettingsAsync(settings)).IsValid);
            await engine.RefreshAsync(RepositoryId);
        }
    }

    private static async Task<HttpClient> NewClientAsync(string role)
    {
        var id = Guid.NewGuid();
        var userName = $"job-{id:N}"[..24];
        using (var service = _factory.CreateServiceForRepository(0))
        {
            var res = await service.Users.CreateAsync(new UserRegisterDto
            {
                UserName = userName, EMail = $"{id:N}@knote.tests", FullName = $"Jobs user {id:N}"[..24], RoleDefinition = role, Password = Password
            });
            Assert.IsTrue(res.IsValid, res.ErrorMessage);
        }
        var client = _factory.CreateClient();
        var token = await (await client.PostAsJsonAsync("api/users/login", new UserCredentialsDto { UserName = userName, Password = Password }))
            .Content.ReadFromJsonAsync<UserTokenDto>();
        Assert.IsTrue(token!.success, token.error);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("bearer", token.token);
        return client;
    }

    private static Guid RepositoryId => _factory.Services.GetRequiredService<KntRepositories>().All.First().RepositoryId;

    private static KntService Service()
    {
        var service = _factory.CreateServiceForRepository(0);
        service.EmbeddingGenerators = _models;
        return service;
    }

    private static async Task<NoteDto> AddNoteAsync(KntService service, string topic, string description)
    {
        var note = (await service.Notes.NewAsync()).Entity;
        note.Topic = topic;
        note.Description = description;
        note.FolderId = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        var saved = await service.Notes.SaveAsync(note);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        return saved.Entity;
    }

    // Registered after the class' Admin: a Guest (KntUsersRegisterAsyncCommand).
    private static async Task<(HttpClient Client, string Token)> GuestClientAsync()
    {
        var client = _factory.CreateClient();
        var token = await (await client.PostAsJsonAsync("api/users/register", new UserRegisterDto
        {
            UserName = $"guest-{Guid.NewGuid():N}"[..24],
            EMail = $"{Guid.NewGuid():N}@knote.tests",
            FullName = "Jobs guest",
            Password = "InProcess-Test-Password-1!"
        })).Content.ReadFromJsonAsync<UserTokenDto>();
        Assert.IsTrue(token!.success, token.error);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("bearer", token.token);
        return (client, token.token);
    }

    private static HubConnection NewConnection(string token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "jobshub"), options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                // The test server has no WebSockets for the SignalR client.
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    private static async Task<T> ReadAsync<T>(HttpResponseMessage httpRes)
    {
        var result = await httpRes.Content.ReadFromJsonAsync<Result<T>>();
        Assert.IsNotNull(result);
        Assert.IsTrue(httpRes.IsSuccessStatusCode && result.IsValid, $"{httpRes.StatusCode}: {result.ErrorMessage}");
        return result.Entity;
    }
}
