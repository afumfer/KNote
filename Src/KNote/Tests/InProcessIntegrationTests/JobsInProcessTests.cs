using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using KNote.Model;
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
