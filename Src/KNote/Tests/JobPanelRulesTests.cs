using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Tests;

/// <summary>
/// JobPanelRules and the texts of the panel «Background jobs» (KNote's background jobs, T.2b): what the tab Now shows and in which order,
/// what the indicator counts (T15: a job running for 2 s; the short ones never show) and who can cancel a job.
/// </summary>
[TestClass]
public class JobPanelRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);

    private static JobSnapshotDto Job(EnumJobState state, EnumJobLane lane = EnumJobLane.Ai, int? position = null, DateTime? started = null,
        string requestedBy = "armando", bool automatic = false) => new()
    {
        JobId = Guid.NewGuid(), Kind = JobKinds.SemanticIndex, State = state, Lane = lane, QueuePosition = position, Started = started,
        Enqueued = Now.AddMinutes(-5), RequestedBy = requestedBy, Automatic = automatic
    };

    [TestMethod]
    public void Now_IsWhatRunsAndWhatIsQueued_RunningFirst_ThenEachLaneInItsOrder()
    {
        var running = Job(EnumJobState.Running, started: Now.AddSeconds(-30));
        var second = Job(EnumJobState.Ready, position: 2);
        var first = Job(EnumJobState.Ready, position: 1);
        var light = Job(EnumJobState.Ready, EnumJobLane.Light, position: 1);
        var scheduled = Job(EnumJobState.Scheduled);
        var waiting = Job(EnumJobState.Waiting);
        var completed = Job(EnumJobState.Completed);

        var now = JobPanelRules.Now(new[] { second, scheduled, light, completed, first, waiting, running });

        CollectionAssert.AreEqual(new[] { running.JobId, first.JobId, second.JobId, light.JobId }, now.Select(j => j.JobId).ToList(),
            "the periodic ones only scheduled or waiting for their time are of Scheduled (T.3)");
    }

    [TestMethod]
    public void TheIndicator_CountsTheJobsRunningFor2Seconds_AndSaysWhenToLookAgain()
    {
        var long1 = Job(EnumJobState.Running, started: Now.AddSeconds(-10));
        var justStarted = Job(EnumJobState.Running, started: Now.AddMilliseconds(-500));
        var queued = Job(EnumJobState.Ready, position: 1);
        var jobs = new[] { long1, justStarted, queued };

        Assert.AreEqual(1, JobPanelRules.Running(jobs, Now));
        Assert.AreEqual(Now.AddMilliseconds(1500), JobPanelRules.NextCheck(jobs, Now));
        Assert.AreEqual(2, JobPanelRules.Running(jobs, Now.AddSeconds(2)));
        Assert.IsNull(JobPanelRules.NextCheck(jobs, Now.AddSeconds(2)), "nothing left to count");
        Assert.AreEqual(0, JobPanelRules.Running(null!, Now));
    }

    [TestMethod]
    public void TheIndicatorText_IsEmptyWithoutJobs()
    {
        Assert.AreEqual("", JobTexts.Indicator(0));
        Assert.AreEqual("1 job running", JobTexts.Indicator(1));
        Assert.AreEqual("3 jobs running", JobTexts.Indicator(3));
    }

    [TestMethod]
    public void AJob_IsCanceledByWhoAskedForIt_OrByAnAdmin_AndOnlyWhileItRunsOrIsQueued()
    {
        var mine = Job(EnumJobState.Running, started: Now);
        var automatic = Job(EnumJobState.Ready, requestedBy: null!, automatic: true);
        var ended = Job(EnumJobState.Completed);

        Assert.IsTrue(JobPanelRules.CanCancel(mine, "ARMANDO", isAdmin: false), "the user name without case");
        Assert.IsFalse(JobPanelRules.CanCancel(mine, "ana", isAdmin: false));
        Assert.IsTrue(JobPanelRules.CanCancel(mine, "ana", isAdmin: true));
        Assert.IsFalse(JobPanelRules.CanCancel(automatic, "armando", isAdmin: false), "KNote's own: only an Admin");
        Assert.IsTrue(JobPanelRules.CanCancel(automatic, "armando", isAdmin: true));
        Assert.IsFalse(JobPanelRules.CanCancel(ended, "armando", isAdmin: true));
    }

    [TestMethod]
    public void AChange_ReplacesTheJob_OrTakesItOutWhenItEnds()
    {
        var running = Job(EnumJobState.Running, started: Now);
        var queued = Job(EnumJobState.Ready, position: 1);
        var list = JobPanelRules.Now(new[] { running, queued });

        var progress = JobPanelRules.Apply(list, new JobSnapshotDto
        {
            JobId = running.JobId, Kind = running.Kind, State = EnumJobState.Running, Started = Now, Done = 5, Total = 10
        });
        var ended = JobPanelRules.Apply(progress, new JobSnapshotDto { JobId = running.JobId, State = EnumJobState.Completed });

        Assert.AreEqual(5, progress.Single(j => j.JobId == running.JobId).Done);
        CollectionAssert.AreEqual(new[] { queued.JobId }, ended.Select(j => j.JobId).ToList());
    }

    [TestMethod]
    public void TheStateOfAJob_SaysItsProgressItsPlaceOrWhyItWaits()
    {
        Assert.AreEqual("Running · Indexing", JobTexts.State(new JobSnapshotDto { State = EnumJobState.Running, Text = "Indexing" }));
        Assert.AreEqual("Running", JobTexts.State(new JobSnapshotDto { State = EnumJobState.Running }));
        Assert.AreEqual("Next in its lane", JobTexts.State(new JobSnapshotDto { State = EnumJobState.Ready, QueuePosition = 1 }));
        Assert.AreEqual("Queued (3 in its lane)", JobTexts.State(new JobSnapshotDto { State = EnumJobState.Ready, QueuePosition = 3 }));
        Assert.AreEqual("3 of 10", JobTexts.Progress(new JobSnapshotDto { Done = 3, Total = 10 }));
        Assert.AreEqual("KNote", JobTexts.RequestedBy(new JobSnapshotDto { Automatic = true, RequestedBy = "armando" }));
        Assert.AreEqual("Semantic index, quick update", JobTexts.KindName(JobKinds.IndexRefresh));
    }
}
