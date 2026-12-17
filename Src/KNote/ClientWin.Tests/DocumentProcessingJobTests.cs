using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;

namespace KNote.ClientWin.Tests;

/// <summary>
/// Store.DocumentProcessing (KNote Atlas, stage 2, 2.1a and 2.1b; T.3a): the summaries and translations of long documents in ClientWin, several
/// one after another in the queue of the Ai lane (T.2b, T24), with their progress published on Store.Events and in the status bar, and their end.
/// </summary>
[TestClass]
public class DocumentProcessingJobTests
{
    [TestMethod]
    public async Task ASummary_PublishesItsProgress_UntilItsNote()
    {
        var store = new Store(new TestFactoryViews());
        var service = new FakeKntService();
        var release = new TaskCompletionSource<Result<DocumentProcessProgressDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var published = 0;
        store.Events.Subscribe<DocumentProcessingProgressChanged>(_ => Interlocked.Increment(ref published));
        store.DocumentProcessing.Runner = (_, _, request, progress, _) =>
        {
            progress.Report(new DocumentProcessProgressDto { ResourceId = request.ResourceId, FileName = "manual.pdf", Phase = EnumDocumentProcessPhase.Reading, CallsDone = 3, CallsTotal = 12 });
            reported.TrySetResult();
            return release.Task;
        };

        Assert.IsTrue(store.DocumentProcessing.Start(service, "Notes", new AiProviderRef { Model = "qwen3.5:9b" },
            new DocumentProcessRequestDto { ResourceId = Guid.NewGuid() }, hasSemanticIndex: false).IsValid);
        await reported.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsTrue(store.DocumentProcessing.IsRunning);
        Assert.IsTrue(store.Jobs.AiLaneBusy, "a job of the Ai lane of the app's engine");
        Assert.AreEqual("Extended summary of manual.pdf: 3/12", store.DocumentProcessing.StatusBarText);

        release.SetResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Completed, NoteNumber = 42 }));
        await store.DocumentProcessing.Completion;

        Assert.IsFalse(store.DocumentProcessing.IsRunning);
        Assert.IsNull(store.DocumentProcessing.StatusBarText);
        Assert.AreEqual(42, store.DocumentProcessing.Progress.NoteNumber);
        Assert.AreEqual("Notes", store.DocumentProcessing.Progress.RepositoryName);
        Assert.IsGreaterThanOrEqualTo(2, published);
    }

    // KNote Atlas, stage 5 (5.1b): an extraction of knowledge, one more run of the queue, named by its request while it waits and while it
    // goes on; two extractions of different requests are two runs.
    [TestMethod]
    public async Task AnExtraction_IsNamedByItsRequest()
    {
        var store = new Store(new TestFactoryViews());
        var service = new FakeKntService();
        var release = new TaskCompletionSource<Result<DocumentProcessProgressDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.DocumentProcessing.Runner = async (_, _, request, progress, _) =>
        {
            await running.Task;
            progress.Report(new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Extraction, FileName = ExtractionDocument.Topic(request.Extraction.Request),
                Phase = EnumDocumentProcessPhase.FindingSources });
            reported.TrySetResult();
            return await release.Task;
        };
        DocumentProcessRequestDto Extraction(string text) =>
            new() { Kind = EnumDocumentProcessKind.Extraction, Extraction = new ExtractionRequestDto { Request = text } };
        var model = new AiProviderRef { Model = "qwen3.5:9b" };

        var first = store.DocumentProcessing.Start(service, "Notes", model, Extraction("The history of\nthe CPC"), false).Entity;
        var second = store.DocumentProcessing.Start(service, "Notes", model, Extraction("The prices of the CPC"), false).Entity;

        Assert.AreNotSame(first, second);
        Assert.AreEqual("The history of the CPC", first.Progress.FileName, "named by its request in one line while it waits");
        running.SetResult();
        await reported.Task.WaitAsync(TimeSpan.FromSeconds(5));
        StringAssert.StartsWith(store.DocumentProcessing.StatusBarText, "Extraction «The history of the CPC»: finding the notes");

        release.SetResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto { Kind = EnumDocumentProcessKind.Extraction, Phase = EnumDocumentProcessPhase.Completed }));
        await store.DocumentProcessing.Completion;
        Assert.IsNull(store.DocumentProcessing.StatusBarText);
    }

    // T.2b and T.3a (T24): with another run of KNote Atlas going on (here the resources), a summary is not refused: it waits in the queue of
    // the Ai lane, says its place, and runs when the other one ends. Several summaries are queued one after another (exactly the same request
    // gives the run there is), 5 at most; each one is followed and canceled on its own.
    [TestMethod]
    public async Task SeveralSummaries_WaitInTheQueue_OneAfterAnother()
    {
        var store = new Store(new TestFactoryViews());
        var service = new FakeKntService();
        var busy = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var busyRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var other = store.Jobs.RunAsync(JobKinds.Resources, service, async _ => { busyRunning.TrySetResult(); await busy.Task; });
        await busyRunning.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var started = new List<Guid>();
        store.DocumentProcessing.Runner = (_, _, request, _, _) =>
        {
            lock (started)
                started.Add(request.ResourceId);
            return Task.FromResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Completed }));
        };
        var model = new AiProviderRef { Model = "qwen3.5:9b" };
        var document = Guid.NewGuid();
        Result<DocumentProcessRun> Start(Guid resourceId, string language = "") =>
            store.DocumentProcessing.Start(service, "Notes", model, new DocumentProcessRequestDto { ResourceId = resourceId, Language = language }, false);

        var first = Start(document).Entity;
        var again = Start(document).Entity;
        var spanish = Start(document, "Spanish").Entity;

        Assert.AreSame(first, again, "exactly the same request: the run there is");
        Assert.AreNotSame(first, spanish, "the same document into another language: another run");
        Assert.AreEqual(EnumDocumentProcessPhase.Queued, first.Progress.Phase);
        Assert.AreEqual(1, first.Progress.QueuePosition);
        Assert.AreEqual(2, spanish.Progress.QueuePosition);
        Assert.AreEqual(3, store.Jobs.AiJobsAhead(), "the resources and the two summaries");
        Assert.AreSame(spanish, store.DocumentProcessing.Find(service, document, EnumDocumentProcessKind.Summarize), "the newest one going on");
        Assert.IsTrue(started.Count == 0, "they wait for the resources");

        var third = Start(Guid.NewGuid()).Entity;
        Assert.IsTrue(Start(Guid.NewGuid()).IsValid);
        Assert.IsTrue(Start(Guid.NewGuid()).IsValid);
        var tooMany = Start(Guid.NewGuid());
        Assert.IsFalse(tooMany.IsValid, "5 at most");
        Assert.AreEqual(SummaryTexts.TooMany, tooMany.ErrorMessage);
        StringAssert.EndsWith(store.DocumentProcessing.StatusBarText, "(+4 queued)");

        // Canceling one, the others go on.
        store.DocumentProcessing.Cancel(third);
        busy.SetResult();
        await other.WaitAsync(TimeSpan.FromSeconds(5));
        await store.DocumentProcessing.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(EnumDocumentProcessPhase.Canceled, third.Progress.Phase);
        Assert.IsFalse(started.Contains(third.Request.ResourceId));
        Assert.AreEqual(4, started.Count);
        Assert.AreEqual(document, started[0], "in the order they were queued");
        Assert.IsTrue(store.DocumentProcessing.Runs.Where(r => r != third).All(r => r.Progress.Phase == EnumDocumentProcessPhase.Completed));
        Assert.IsFalse(store.DocumentProcessing.IsRunning);
    }

    // 2.1b: a translation, the same job; canceled, what was translated is in its note.
    [TestMethod]
    public async Task ATranslation_SaysItsPage_AndCanceledKeepsItsNote()
    {
        var store = new Store(new TestFactoryViews());
        var release = new TaskCompletionSource<Result<DocumentProcessProgressDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.DocumentProcessing.Runner = (_, _, request, progress, _) =>
        {
            progress.Report(new DocumentProcessProgressDto
            {
                Kind = request.Kind, FileName = "manual.pdf", Phase = EnumDocumentProcessPhase.Translating, Page = 41, PagesCount = 138
            });
            reported.TrySetResult();
            return release.Task;
        };

        Assert.IsTrue(store.DocumentProcessing.Start(new FakeKntService(), "Notes", new AiProviderRef { Model = "qwen3.5:9b" },
            new DocumentProcessRequestDto { ResourceId = Guid.NewGuid(), Kind = EnumDocumentProcessKind.Translate, Language = "Spanish" }, hasSemanticIndex: false).IsValid);
        await reported.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual("Translating manual.pdf: page 41/138", store.DocumentProcessing.StatusBarText);

        release.SetResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Canceled, NoteNumber = 43 }));
        await store.DocumentProcessing.Completion;

        Assert.AreEqual(EnumDocumentProcessKind.Translate, store.DocumentProcessing.Progress.Kind);
        Assert.AreEqual("Canceled: what was translated is in the note #43; «Continue» goes on with it.", SummaryTexts.Progress(store.DocumentProcessing.Progress));
    }

    // T.2b: «Process pending resources» going on doesn't refuse a summary any more: it is queued behind it.
    [TestMethod]
    public async Task ASummary_StartedWhileTheResourcesRun_IsQueuedBehindThem()
    {
        var store = new Store(new TestFactoryViews());
        var service = new FakeKntService();
        var held = new TaskCompletionSource<Result<ResourceProcessingProgressDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resourcesRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.ResourceProcessing.Runner = (_, _, _, _, _) => { resourcesRunning.TrySetResult(); return held.Task; };
        store.DocumentProcessing.Runner = (_, _, _, _, _) =>
            Task.FromResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Completed }));
        Assert.IsTrue(store.ResourceProcessing.Start(service, "Notes", new AiProviderRef(), new ResourceProcessingOptionsDto(), false));
        await resourcesRunning.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsTrue(store.DocumentProcessing.Start(service, "Notes", new AiProviderRef(), new DocumentProcessRequestDto(), false).IsValid);
        Assert.AreEqual(EnumDocumentProcessPhase.Queued, store.DocumentProcessing.Progress.Phase);

        held.SetResult(new Result<ResourceProcessingProgressDto>(new ResourceProcessingProgressDto { Phase = EnumResourceProcessingPhase.Completed }));
        await store.ResourceProcessing.Completion;
        await store.DocumentProcessing.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, store.DocumentProcessing.Progress.Phase);
    }

    [TestMethod]
    public async Task AFailedSummary_SaysWhy()
    {
        var store = new Store(new TestFactoryViews());
        var failed = new Result<DocumentProcessProgressDto>();
        failed.AddErrorMessage("The document has no text to summarize.");
        store.DocumentProcessing.Runner = (_, _, _, _, _) => Task.FromResult(failed);

        Assert.IsTrue(store.DocumentProcessing.Start(new FakeKntService(), "Notes", new AiProviderRef(), new DocumentProcessRequestDto(), false).IsValid);
        await store.DocumentProcessing.Completion;

        Assert.AreEqual(EnumDocumentProcessPhase.Failed, store.DocumentProcessing.Progress.Phase);
        Assert.AreEqual("The document has no text to summarize.", store.DocumentProcessing.Progress.Message);
    }
}
