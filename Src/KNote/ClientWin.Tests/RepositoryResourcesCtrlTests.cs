using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Interfaces;

namespace KNote.ClientWin.Tests;

/// <summary>
/// RepositoryResourcesCtrl (Â«Process pending resourcesÂ» of the KNote Atlas window, KNote Atlas 4.3) and the Store's run of «Process pending
/// resources» (ResourceProcessingJob): what it shows, a run started after saying what it does (with which model, whether it is
/// paid), the choice for the descriptions written by people, one run of KNote Atlas at a time in the app (also with the index),
/// and the update of the semantic index when a run describes something.
/// </summary>
[TestClass]
public class RepositoryResourcesCtrlTests
{
    private static ResourceProcessingStatusDto Status(int pending = 3, int person = 2, double? pace = 3) =>
        new() { PendingPhotos = pending, PersonPhotos = person, SecondsPerPhoto = pace, LastRunDateTime = pace == null ? null : new DateTime(2026, 11, 9, 10, 0, 0) };

    private static (RepositoryResourcesCtrl ctrl, FakeResourceProcessingView view, FakeKntService service, Store store) CreateCtrl(
        ResourceProcessingStatusDto? status = null)
    {
        var view = new FakeResourceProcessingView();
        var store = new Store(new TestFactoryViews());
        store.Settings.Ai.Providers.Add(new AiProviderRef { Alias = "Paid chat", Provider = EnumAiProvider.OpenAI, Model = "gpt-test", ApiKey = "key" });
        store.FactoryViews.Registry.Register<RepositoryResourcesCtrl, IViewResourceProcessing>(c => view);
        store.FactoryViews.Registry.Register<RepositorySemanticIndexCtrl, IViewSemanticIndex>(c => new FakeSemanticIndexView());

        var service = new FakeKntService { RepositoryRef = new RepositoryRef { Name = "Notes" } };
        var current = status ?? Status();
        service.ResourceContentFake.GetProcessingStatusAsyncImpl = () => Task.FromResult(new Result<ResourceProcessingStatusDto>(current));
        service.SystemValuesFake.GetRepositoryAiModelsAsyncImpl = () => Task.FromResult(new Result<RepositoryAiModelsDto>(new RepositoryAiModelsDto()));
        service.SemanticSearchFake.GetIndexStatusAsyncImpl = () => Task.FromResult(new Result<SemanticIndexStatusDto>(new SemanticIndexStatusDto
        {
            EmbeddingModel = "qwen3-embedding:0.6b", IndexKey = "qwen3-embedding:0.6b", EmbeddingModelAvailable = true,
            Status = EnumSemanticIndexStatus.Ready, TotalNotes = 5, IndexedNotes = 5
        }));
        store.AddServiceRef(TestServiceRefFactory.CreateWithFakeService(service));
        store.GrantAdmin(service);

        return (new RepositoryResourcesCtrl(store), view, service, store);
    }

    [TestMethod]
    public async Task Load_ShowsWhatIsPending_AndTheDescriptionsOfPeople()
    {
        var (ctrl, view, service, _) = CreateCtrl();

        Assert.IsTrue(await ctrl.LoadAsync(service, "Notes"));

        StringAssert.StartsWith(ctrl.CountsText, "Photos: 3 without a description of their own · 2 with one written by a person, not locked.");
        StringAssert.StartsWith(ctrl.LastRunText, "Last run: ");
        Assert.IsTrue(ctrl.HasPersonPhotos);
        Assert.IsTrue(ctrl.CanRun);
        Assert.IsTrue(view.RefreshViewCount > 0);
    }

    [TestMethod]
    public async Task NothingPending_NothingToRun_ButLockingIsSomething()
    {
        var (ctrl, _, service, _) = CreateCtrl(Status(pending: 0, person: 2));
        await ctrl.LoadAsync(service, "Notes");

        Assert.IsFalse(ctrl.CanRun);
        ctrl.PersonDescriptions = EnumPersonDescriptions.Lock;
        Assert.IsTrue(ctrl.CanRun);
        ctrl.PersonDescriptions = EnumPersonDescriptions.Replace;
        Assert.IsTrue(ctrl.CanRun);
    }

    // 4.4c: documents to read are something to do, if the documents (or, 4.5, their scanned pages) are chosen; the photos alone, not.
    [TestMethod]
    public async Task DocumentsToRead_AreSomethingToRun_IfTheDocumentsAreChosen()
    {
        var status = Status(pending: 0, person: 0);
        status.DocumentsToRead = 2;
        var (ctrl, _, service, _) = CreateCtrl(status);
        await ctrl.LoadAsync(service, "Notes");

        Assert.IsTrue(ctrl.CanRun);
        ctrl.Documents = false;
        Assert.IsTrue(ctrl.CanRun, "they are read to find their scanned pages");
        ctrl.ScannedPages = false;
        Assert.IsFalse(ctrl.CanRun);
        Assert.IsFalse(ctrl.Options.Documents);
    }

    // 4.5: the scanned pages, with or without the ones with an OCR layer.
    [TestMethod]
    public async Task ScannedPages_AreSomethingToRun_WithOrWithoutTheOcrOnes()
    {
        var status = Status(pending: 0, person: 0);
        (status.PendingPages, status.OcrPages, status.ScannedDocuments) = (3, 3, 1);
        var (ctrl, _, service, _) = CreateCtrl(status);
        await ctrl.LoadAsync(service, "Notes");

        StringAssert.Contains(ctrl.CountsText, "Scanned pages: 3 to transcribe (3 with an OCR layer) in 1 document.");
        Assert.IsTrue(ctrl.CanRun);
        ctrl.OcrPages = false;
        Assert.IsFalse(ctrl.CanRun, "all of them have an OCR layer");
        Assert.AreEqual((true, false), (ctrl.Options.ScannedPages, ctrl.Options.OcrPages));
    }

    [TestMethod]
    public async Task Run_SaysWhatItDoes_AndCanceledStartsNothing()
    {
        var (ctrl, view, service, store) = CreateCtrl();
        await ctrl.LoadAsync(service, "Notes");
        ctrl.PersonDescriptions = EnumPersonDescriptions.Replace;
        view.ShowInfoImpl = (_, _) => DialogResult.Cancel;

        Assert.IsFalse(await ctrl.RunAsync());

        var question = view.ShownInfo.Single();
        StringAssert.Contains(question, "The AI describes 5 photos with the model gpt-test.");
        StringAssert.Contains(question, "It should take about 15 s.");
        StringAssert.Contains(question, "paid model");
        Assert.IsFalse(store.ResourceProcessing.IsRunning);
    }

    [TestMethod]
    public async Task Run_StartsTheStoresRun_WithTheChoice_AndThenUpdatesTheIndex()
    {
        var (ctrl, view, service, store) = CreateCtrl();
        await ctrl.LoadAsync(service, "Notes");
        ctrl.PersonDescriptions = EnumPersonDescriptions.Lock;
        var release = new TaskCompletionSource<Result<ResourceProcessingProgressDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        ResourceProcessingOptionsDto? options = null;
        AiProviderRef? provider = null;
        store.ResourceProcessing.Runner = (_, p, o, progress, _) =>
        {
            provider = p;
            options = o;
            progress.Report(new ResourceProcessingProgressDto { Phase = EnumResourceProcessingPhase.Processing, PhotosTotal = 3, PhotosDone = 1 });
            return release.Task;
        };
        var indexRuns = 0;
        service.SemanticSearchFake.RunIndexAsyncImpl = _ =>
        {
            Interlocked.Increment(ref indexRuns);
            return Task.FromResult(new Result<SemanticIndexProgressDto>(new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Completed }));
        };

        Assert.IsTrue(await ctrl.RunAsync());
        await WaitForAsync(() => options != null);

        Assert.AreEqual(EnumPersonDescriptions.Lock, options!.PersonDescriptions);
        Assert.AreEqual("gpt-test", provider!.Model);
        Assert.IsTrue(ctrl.IsRunning);
        Assert.IsFalse(ctrl.CanRun, "one run at a time");
        StringAssert.StartsWith(store.ResourceProcessing.StatusBarText, "Describing photos of Notes");

        release.SetResult(new Result<ResourceProcessingProgressDto>(new ResourceProcessingProgressDto
        {
            Phase = EnumResourceProcessingPhase.Completed, PhotosTotal = 3, PhotosDone = 3, PhotosDescribed = 3, PhotosLocked = 2, ElapsedSeconds = 9
        }));
        await store.ResourceProcessing.Completion;
        await WaitForAsync(() => indexRuns > 0);

        Assert.IsFalse(ctrl.IsRunning);
        Assert.AreEqual("Done: 3 photos described in 9 s · 2 locked.", ctrl.ProgressText);
        Assert.IsTrue(view.RefreshProgressCount > 0);
        await store.SemanticIndex.Completion;
    }

    [TestMethod]
    // T.2b: the index and the resources are jobs of the Ai lane of the app's engine: one runs and the other one, started meanwhile, waits
    // in the queue (before, the window refused it); each section says so.
    public async Task TheIndexAndTheResources_OneRuns_AndTheOtherWaitsInTheQueue()
    {
        var (resources, _, service, store) = CreateCtrl();
        await resources.LoadAsync(service, "Notes");
        var index = new RepositorySemanticIndexCtrl(store);
        await index.LoadAsync(service, "Notes");
        var release = new TaskCompletionSource<Result<SemanticIndexProgressDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var indexRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.SemanticSearchFake.RunIndexAsyncImpl = _ => { indexRunning.TrySetResult(); return release.Task; };

        Assert.IsTrue(store.SemanticIndex.Start(service, "Notes", rebuild: true));
        await indexRunning.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsTrue(resources.CanRun, "not refused: it waits");
        StringAssert.Contains(resources.WarningText, "waits in the queue");
        var resourcesStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var held = new TaskCompletionSource<Result<ResourceProcessingProgressDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        store.ResourceProcessing.Runner = (_, _, _, _, _) => { resourcesStarted.TrySetResult(); return held.Task; };
        Assert.IsTrue(store.ResourceProcessing.Start(service, "Notes", new AiProviderRef(), new ResourceProcessingOptionsDto(), false));
        Assert.AreEqual(EnumResourceProcessingPhase.Queued, store.ResourceProcessing.Progress.Phase);
        Assert.IsFalse(resourcesStarted.Task.IsCompleted, "after the index");
        Assert.IsFalse(index.CanUpdate || index.CanRebuild, "one run of the index at a time");
        StringAssert.Contains(index.WarningText, "The resources of Notes are being processed");

        release.SetResult(new Result<SemanticIndexProgressDto>(new SemanticIndexProgressDto { Phase = EnumSemanticIndexPhase.Completed }));
        await store.SemanticIndex.Completion;
        await resourcesStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        held.SetResult(new Result<ResourceProcessingProgressDto>(new ResourceProcessingProgressDto { Phase = EnumResourceProcessingPhase.Completed }));
        await store.ResourceProcessing.Completion;
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
            await Task.Delay(25);
        Assert.IsTrue(condition(), "timed out");
    }
}
