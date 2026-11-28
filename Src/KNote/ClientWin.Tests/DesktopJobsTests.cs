using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;

namespace KNote.ClientWin.Tests;

/// <summary>
/// Store.Jobs (KNote's background jobs, T.2a): the job engine of the desktop app. The runs of KNote Atlas of the windows are jobs of its Ai
/// lane (the same windows, the same progress); one canceled while it was queued ends as canceled; the check of the alarms is a job of the
/// light lane, of the installation; and the purge of the history runs when a repository is opened.
/// </summary>
[TestClass]
public class DesktopJobsTests
{
    [TestMethod]
    public async Task ASummaryOfAWindow_IsAJobOfTheAiLane_WithItsUserAndRepository()
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "armando" };
        var service = new FakeKntService();
        var release = new TaskCompletionSource<Result<DocumentProcessProgressDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.DocumentProcessing.Runner = (_, _, _, _, _) =>
        {
            running.TrySetResult();
            return release.Task;
        };

        Assert.IsTrue(store.DocumentProcessing.Start(service, "Notes", new AiProviderRef { Model = "qwen3.5:9b" },
            new DocumentProcessRequestDto { ResourceId = Guid.NewGuid() }, hasSemanticIndex: false));
        await running.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var job = store.Jobs.Engine.Snapshot().Single();
        Assert.AreEqual((JobKinds.DocumentProcess, EnumJobLane.Ai, EnumJobState.Running, "armando", false),
            (job.Kind, job.Lane, job.State, job.RequestedBy, job.Automatic));
        Assert.AreEqual(service.RepositoryRef.RepositoryId, job.RepositoryId);

        release.SetResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Completed }));
        await store.DocumentProcessing.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsFalse(store.DocumentProcessing.IsRunning);
        Assert.AreEqual(0, store.Jobs.Engine.Snapshot().Count);
    }

    [TestMethod]
    public async Task ARunCanceledWhileQueued_EndsAsCanceled_AndTheWindowCanStartAgain()
    {
        var store = new Store(new TestFactoryViews());
        var service = new FakeKntService();
        // The Ai lane, busy with another run.
        var busy = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocker = store.Jobs.RunAsync(JobKinds.Resources, service, _ => busy.Task);
        Assert.IsTrue(store.SemanticIndex.Start(service, "Notes", rebuild: false));
        var queued = store.Jobs.Engine.Snapshot().Single(s => s.Kind == JobKinds.SemanticIndex);
        Assert.AreEqual(EnumJobState.Ready, queued.State);

        Assert.IsTrue(store.Jobs.Engine.Cancel(queued.JobId));
        await store.SemanticIndex.Completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsFalse(store.SemanticIndex.IsRunning);
        Assert.AreEqual(EnumSemanticIndexPhase.Canceled, store.SemanticIndex.Progress.Phase);
        busy.SetResult();
        await blocker.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task TheCheckOfTheAlarms_IsAJobOfTheLightLane_OffTheCallersThread()
    {
        var store = new Store(new TestFactoryViews());
        var callerThread = Environment.CurrentManagedThreadId;
        var workThread = 0;

        var outcome = await store.Jobs.RunAsync(JobKinds.DesktopAlarms, null, _ =>
        {
            workThread = Environment.CurrentManagedThreadId;
            return Task.CompletedTask;
        }, EnumJobPriority.Maintenance).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual(EnumJobRunResult.Done, outcome.Result);
        Assert.AreNotEqual(0, workThread);
        Assert.AreNotEqual(callerThread, workThread, "the engine runs it on a task of its own");
        Assert.IsTrue(store.Jobs.Engine.Kinds.Single(k => k.Kind == JobKinds.DesktopAlarms).Traits is
            { Lane: EnumJobLane.Light, Scope: EnumJobScope.Installation });
    }

    [TestMethod]
    public void ThePurgeOfTheHistory_RunsWhenARepositoryIsOpened_AndTheIdOfTheInstallationIsStable()
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "armando", ComputerName = "LAPTOP" };

        var purge = store.Jobs.Engine.Kinds.Single(k => k.Kind == JobKinds.HistoryPurge);

        Assert.IsTrue(purge.Traits.RunOnOpen && purge.Traits.Periodic);
        Assert.AreEqual(TimeSpan.FromHours(3), purge.DefaultSettings.Schedule.At);
        Assert.AreEqual(store.Jobs.Host.InstallationId, new Store(new TestFactoryViews()) { AppUserName = "armando", ComputerName = "LAPTOP" }.Jobs.Host.InstallationId);
        Assert.AreNotEqual(store.Jobs.Host.InstallationId, new Store(new TestFactoryViews()) { AppUserName = "ana", ComputerName = "LAPTOP" }.Jobs.Host.InstallationId);
        StringAssert.StartsWith(store.Jobs.Host.InstallationId, "desktop-");
    }
}
