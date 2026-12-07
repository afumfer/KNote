using System.Runtime.CompilerServices;
using KNote.Ai;
using KNote.Ai.Jobs;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The maintenance of the photos and the documents (KNote Atlas, stage 3a, A1, A2, A4, A6): ResourcesMaintenanceJob in the engine, with a
/// fake model. Off by default, at night; on, it processes the pending resources in runs of MaxItems, yields its place between two
/// resources, never replaces what a person wrote, only uses the repository's recommended LLM (without it, or where it is not configured,
/// it waits) and, with a model that doesn't see images, does only the documents. Its commands only work with the job on and its lease here.
/// </summary>
[TestClass]
public class ResourcesMaintenanceJobTests
{
    private static readonly AiProviderRef Ollama = new() { Alias = "Local", Provider = EnumAiProvider.Ollama, Model = "qwen3.5:9b", Host = "http://localhost:11434" };
    private static readonly Guid RepositoryId = Guid.NewGuid();

    private RepositoryTestDatabase db = null!;
    private KntService service = null!;
    private string rootPath = null!;
    private readonly List<KntJobEngine> engines = new();

    [TestInitialize]
    public void TestInitialize()
    {
        db = new RepositoryTestDatabase();
        service = new KntService(db.CreateRepository("Dapper"), activateMessageBroker: false) { DocumentReader = new AiDocumentReader() };

        rootPath = Path.Combine(Path.GetTempPath(), $"knote-maintenance-{Guid.NewGuid():N}");
        Directory.CreateDirectory(rootPath);
        var repositoryRef = service.Repository.RepositoryRef;
        repositoryRef.ResourcesContainer = "KntResources";
        repositoryRef.ResourcesContainerRootPath = rootPath;
        repositoryRef.ResourcesContainerRootUrl = "http://intranet/KNote";
    }

    [TestCleanup]
    public async Task TestCleanup()
    {
        foreach (var engine in engines)
            await engine.StopAsync();
        service?.Dispose();
        db?.Dispose();
        if (rootPath != null && Directory.Exists(rootPath))
            Directory.Delete(rootPath, true);
    }

    [TestMethod]
    public void TheJob_IsOfTheAiLane_Idle_WithLease_Periodic_InBothApps_AtNight_AndOffByDefault()
    {
        var job = new ResourcesMaintenanceJob(() => [], _ => new FakeModel(""));

        Assert.AreEqual((JobKinds.ResourcesMaintenance, "Photos and documents"), (job.Kind, JobTexts.KindName(job.Kind)));
        Assert.AreEqual((EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Idle, true, true, EnumJobHosts.Both),
            (job.Traits.Scope, job.Traits.Lane, job.Traits.Priority, job.Traits.NeedsLease, job.Traits.Periodic, job.Traits.RunsOn));
        var schedule = job.DefaultSettings.Schedule;
        Assert.AreEqual((false, 30, TimeSpan.FromHours(1), TimeSpan.FromHours(6), 20),
            (job.DefaultSettings.Enabled, schedule.EveryMinutes, schedule.WindowFrom, schedule.WindowTo, job.DefaultSettings.MaxItems));
        Assert.IsNull(schedule.GetErrorMessage());
    }

    [TestMethod]
    public async Task Off_ItDoesNothing()
    {
        await SetModelsAsync("qwen3.5:9b");
        var photo = await AddResourceAsync(await AddNoteAsync("Trip"), "beach.png");
        var (engine, model) = Installation();

        await engine.TickAsync();

        var slot = engine.Snapshot().Single();
        Assert.AreEqual((EnumJobState.Waiting, JobTexts.TurnedOff), (slot.State, slot.Reason));
        Assert.AreEqual(0, model.Calls);
        Assert.AreEqual("beach.png", await DescriptionAsync(photo));
    }

    [TestMethod]
    public async Task WithoutTheRecommendedLlm_OrWithOneNotConfiguredHere_ItWaits_AndDoesNotTakeItsLease()
    {
        await AddResourceAsync(await AddNoteAsync("Trip"), "beach.png");
        await TurnOnAsync();
        var (engine, model) = Installation();

        await engine.TickAsync();
        Assert.AreEqual((EnumJobState.Waiting, JobTexts.NoRecommendedLlm), (engine.Snapshot().Single().State, engine.Snapshot().Single().Reason));

        // Another model than the ones of this installation: not the default one instead (A6, A7).
        await SetModelsAsync("gpt-5");
        var (other, _) = Installation("other");
        await other.TickAsync();
        Assert.AreEqual((EnumJobState.Waiting, JobTexts.ModelNotHere("gpt-5")), (other.Snapshot().Single().State, other.Snapshot().Single().Reason));

        Assert.AreEqual(0, model.Calls);
        Assert.IsNull((await StateAsync())?.Lease);
    }

    [TestMethod]
    public async Task On_ItDescribesThePendingPhotos_InRunsOfItsLimit_AndNeverWhatAPersonWrote()
    {
        await SetModelsAsync("qwen3.5:9b");
        var noteId = await AddNoteAsync("Trip");
        var photos = new[]
        {
            await AddResourceAsync(noteId, "beach.png"),
            await AddResourceAsync(noteId, "sea.png"),
            await AddResourceAsync(noteId, "sand.png")
        };
        var grandma = await AddResourceAsync(noteId, "grandma.png", "La abuela Carmen en Cádiz.");
        await TurnOnAsync(maxItems: 2);
        var (engine, model) = Installation();
        var runs = Runs(engine);

        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the runs end");

        lock (runs)
            CollectionAssert.AreEqual(new[] { (EnumJobRunResult.MoreWork, "2 photos described"), (EnumJobRunResult.Done, "1 photo described") },
                runs.ToArray(), "its limit: the rest, back to the queue at once: " + string.Join(" | ", runs));
        foreach (var photo in photos)
            Assert.AreEqual("A blue photo.", await DescriptionAsync(photo));
        Assert.AreEqual("La abuela Carmen en Cádiz.", await DescriptionAsync(grandma), "what a person wrote, never");
        Assert.AreEqual(3, model.Calls);
        Assert.AreEqual("laptop", (await StateAsync())!.Lease!.InstallationId);

        // Nothing pending: NothingToDo, not noted.
        var nothing = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ResourcesMaintenance)).Within();
        Assert.AreEqual(EnumJobRunResult.NothingToDo, nothing.Result);
        Assert.AreEqual(3, model.Calls);
    }

    [TestMethod]
    public async Task TheFilesThatAreNotHere_DoNotCountForItsLimit_NorAsRead()
    {
        // 3a.2: three photos and a document whose files are in another installation, with a limit of 2. Before, each run tried only those
        // (they took its limit), said «1 document read» and went back to the queue at once, with nothing done.
        await SetModelsAsync("qwen3.5:9b");
        var noteId = await AddNoteAsync("Trip");
        foreach (var name in new[] { "away1.png", "away2.png", "away3.png" })
            await AddResourceAsync(noteId, name);
        await AddResourceAsync(noteId, "away.pdf", fileType: "application/pdf", content: TestDocuments.Pdf("Not here."));
        var beach = await AddResourceAsync(noteId, "beach.png");
        foreach (var file in Directory.GetFiles(rootPath, "*away*", SearchOption.AllDirectories))
            File.Delete(file);
        await TurnOnAsync(maxItems: 2);
        var (engine, model) = Installation();
        var runs = Runs(engine);

        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the run ends");

        lock (runs)
            CollectionAssert.AreEqual(new[] { (EnumJobRunResult.Done, "1 photo described") }, runs.ToArray(), string.Join(" | ", runs));
        Assert.AreEqual("A blue photo.", await DescriptionAsync(beach));
        Assert.AreEqual(1, model.Calls);

        // Only the files that are not here are left: nothing to do, not noted.
        var nothing = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ResourcesMaintenance)).Within();
        Assert.AreEqual(EnumJobRunResult.NothingToDo, nothing.Result);
    }

    [TestMethod]
    public async Task ItYieldsItsPlace_BetweenTwoResources_AndGoesOnAfterTheUrgentJob()
    {
        await SetModelsAsync("qwen3.5:9b");
        var noteId = await AddNoteAsync("Trip");
        var beach = await AddResourceAsync(noteId, "beach.png");
        var sea = await AddResourceAsync(noteId, "sea.png");
        await TurnOnAsync();
        var urgent = new TestJob("Urgent", priority: EnumJobPriority.Interactive) { RunImpl = _ => Task.FromResult(KntJobOutcome.Done(1)) };
        KntJobEngine engine = null!;
        // While it describes the first photo, a person asks for something in the Ai lane.
        var model = new FakeModel("A blue photo.", calls =>
        {
            if (calls == 1)
                engine.Enqueue(RepositoryId, "Urgent");
        });
        (engine, _) = Installation(model: model, more: urgent);
        var runs = Runs(engine);

        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single(j => j.Kind == JobKinds.ResourcesMaintenance).State == EnumJobState.Scheduled,
            "the runs end");

        lock (runs)
            CollectionAssert.AreEqual(new[] { (EnumJobRunResult.MoreWork, "1 photo described"), (EnumJobRunResult.Done, "1 photo described") },
                runs.ToArray(), "the photo it was doing is finished, not canceled: " + string.Join(" | ", runs));
        Assert.AreEqual(1, urgent.Runs);
        Assert.AreEqual(("A blue photo.", "A blue photo."), (await DescriptionAsync(beach), await DescriptionAsync(sea)));
        Assert.AreEqual(2, model.Calls);
    }

    [TestMethod]
    public async Task WithAModelThatDoesNotSeeImages_ItDoesOnlyTheDocuments_AndSaysSo()
    {
        await SetModelsAsync("qwen3.5:9b");
        var noteId = await AddNoteAsync("Trip");
        var photo = await AddResourceAsync(noteId, "beach.png");
        var manual = await AddResourceAsync(noteId, "manual.pdf", fileType: "application/pdf", content: TestDocuments.Pdf("The Q68 user manual."));
        await TurnOnAsync();
        var (engine, model) = Installation(seesImages: false);

        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the run ends");

        var run = engine.Snapshot().Single();
        Assert.AreEqual(EnumJobRunResult.Done, run.Result);
        Assert.AreEqual($"1 document read · 1 document summarized · {JobTexts.NoImages("qwen3.5:9b")}", run.Message);
        Assert.AreEqual("beach.png", await DescriptionAsync(photo), "the photo waits for a model that sees it");
        Assert.AreEqual("A blue photo.", await DescriptionAsync(manual));
        Assert.AreEqual(1, model.Calls);
    }

    [TestMethod]
    public async Task ItsCommands_OnlyWork_WithTheJobOn_AndItsLeaseHere()
    {
        var options = new ResourceProcessingOptionsDto();
        var run = new ResourceProcessingRunDto();
        service.JobHost = new TestJobHost("laptop");

        Assert.AreEqual(JobTexts.TurnedOff, (await service.ResourceContent.PrepareMaintenanceAsync(options)).ErrorMessage);
        Assert.AreEqual(JobTexts.TurnedOff, (await service.ResourceContent.SaveMaintenanceRunAsync(run)).ErrorMessage);

        await TurnOnAsync();
        Assert.AreEqual(JobTexts.NotHeldHere, (await service.ResourceContent.PrepareMaintenanceAsync(options)).ErrorMessage);
        Assert.AreEqual(JobTexts.NotHeldHere, (await service.ResourceContent.SaveMaintenanceRunAsync(run)).ErrorMessage);
    }

    #region Helpers

    private (KntJobEngine Engine, FakeModel Model) Installation(string installationId = "laptop", bool seesImages = true, FakeModel? model = null,
        params IKntJob[] more)
    {
        model ??= new FakeModel("A blue photo.");
        var host = new TestJobHost(installationId);
        host.Add(RepositoryId, service);
        service.JobHost = host;
        var engine = new KntJobEngine(host);
        var chatModel = model;
        engine.Register(new ResourcesMaintenanceJob(() => [Ollama], _ => chatModel, supportsImages: (_, _) => Task.FromResult(seesImages)));
        foreach (var job in more)
            engine.Register(job);
        engines.Add(engine);
        return (engine, model);
    }

    // The result and message of each run of the maintenance, in order: MoreWork goes back to the queue (its entry is Ready again, with
    // that result); the last one is Scheduled (once for each end: the engine may publish it again).
    private static List<(EnumJobRunResult, string)> Runs(KntJobEngine engine)
    {
        var runs = new List<(EnumJobRunResult, string)>();
        var ends = new HashSet<DateTime?>();
        engine.Changed += snapshot =>
        {
            if (snapshot.Kind != JobKinds.ResourcesMaintenance || snapshot.Result is not EnumJobRunResult result)
                return;
            lock (runs)
                if (snapshot.State == EnumJobState.Ready || snapshot.State == EnumJobState.Scheduled && ends.Add(snapshot.Ended))
                    runs.Add((result, snapshot.Message));
        };
        return runs;
    }

    private async Task TurnOnAsync(int maxItems = 20)
    {
        var res = await service.Jobs.SaveSettingsAsync(new JobsSettingsDto
        {
            Jobs = { new JobSettingsDto
            {
                Kind = JobKinds.ResourcesMaintenance, Enabled = true, Schedule = new JobScheduleDto { EveryMinutes = 30 }, MaxItems = maxItems
            } }
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
    }

    private async Task SetModelsAsync(string llmModel)
    {
        var res = await service.SystemValues.SaveRepositoryAiModelsAsync(
            new RepositoryAiModelsDto { EmbeddingModel = "qwen3-embedding:0.6b", LlmModel = llmModel });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
    }

    private async Task<JobStateDto?> StateAsync() =>
        (await service.Jobs.GetStatesAsync()).Entity.SingleOrDefault(s => s.Kind == JobKinds.ResourcesMaintenance);

    private async Task<string> DescriptionAsync(Guid resourceId) => (await service.Notes.GetResourceAsync(resourceId)).Entity.Description;

    // A model that answers a fixed text; during, what happens while it writes (with the number of the call).
    private sealed class FakeModel(string answer, Action<int>? during = null) : IChatClient
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The tasks stream.");

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var calls = Interlocked.Increment(ref _calls);
            during?.Invoke(calls);
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, answer);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    private async Task<Guid> AddResourceAsync(Guid noteId, string name, string? description = null, string fileType = "image/png", byte[]? content = null)
    {
        var saved = await service.Notes.SaveResourceAsync(new ResourceDto
        {
            NoteId = noteId,
            Name = $"{Guid.NewGuid()}_{name}",
            Description = description ?? name,
            FileType = fileType,
            ContentArrayBytes = content ?? Png()
        });
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        return saved.Entity.ResourceId;
    }

    private static byte[] Png()
    {
        using var bitmap = new SkiaSharp.SKBitmap(64, 48);
        bitmap.Erase(SkiaSharp.SKColors.Blue);
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private async Task<Guid> AddNoteAsync(string topic)
    {
        var folder = await service.Repository.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Photos folder" });
        Assert.IsTrue(folder.IsValid, folder.ErrorMessage);

        var noteId = Guid.NewGuid();
        var note = await service.Repository.Notes.AddAsync(new NoteDto
        {
            NoteId = noteId,
            Topic = topic,
            Description = "",
            FolderId = folder.Entity.FolderId
        });
        Assert.IsTrue(note.IsValid, note.ErrorMessage);
        return noteId;
    }

    #endregion
}
