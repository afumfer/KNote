using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Tests;

/// <summary>
/// JobScheduler (KNote's job engine, J4, J5): a job at a time in each lane, the most urgent first and in order of arrival inside each
/// urgency, and yielding (a Maintenance or Idle job to a more urgent one, the Ai lane to a person using the model; never an Interactive one).
/// </summary>
[TestClass]
public class JobSchedulerTests
{
    private static long _arrival;

    private static JobScheduler.Queued Queued(EnumJobLane lane, EnumJobPriority priority) => new(Guid.NewGuid(), lane, priority, ++_arrival);

    private static JobScheduler.Running Running(EnumJobLane lane, EnumJobPriority priority, bool yielding = false) =>
        new(Guid.NewGuid(), lane, priority, ++_arrival, yielding);

    private static JobScheduler.Decision Next(IReadOnlyCollection<JobScheduler.Queued> queue, IReadOnlyCollection<JobScheduler.Running>? running = null,
        bool person = false, Dictionary<EnumJobLane, int>? capacity = null) =>
        JobScheduler.Next(queue, running ?? Array.Empty<JobScheduler.Running>(), capacity ?? new Dictionary<EnumJobLane, int>(), person);

    [TestMethod]
    public void OneAtATimeInEachLane_AndBothLanesAtOnce()
    {
        var summary = Queued(EnumJobLane.Ai, EnumJobPriority.Interactive);
        var index = Queued(EnumJobLane.Ai, EnumJobPriority.Interactive);
        var purge = Queued(EnumJobLane.Light, EnumJobPriority.Maintenance);

        var decision = Next(new[] { summary, index, purge });

        CollectionAssert.AreEquivalent(new[] { summary.JobId, purge.JobId }, decision.Start.ToList());
        Assert.AreEqual(0, decision.Yield.Count);
    }

    [TestMethod]
    public void ABusyLane_StartsNothing_AndTheOtherOneGoesOn()
    {
        var waiting = Queued(EnumJobLane.Ai, EnumJobPriority.Interactive);
        var alarms = Queued(EnumJobLane.Light, EnumJobPriority.Maintenance);

        var decision = Next(new[] { waiting, alarms }, new[] { Running(EnumJobLane.Ai, EnumJobPriority.Interactive) });

        CollectionAssert.AreEqual(new[] { alarms.JobId }, decision.Start.ToList());
        Assert.AreEqual(0, decision.Yield.Count, "an Interactive job never yields");
    }

    [TestMethod]
    public void TheMostUrgentFirst_AndInsideEachOne_InOrderOfArrival()
    {
        var idle = Queued(EnumJobLane.Ai, EnumJobPriority.Idle);
        var first = Queued(EnumJobLane.Ai, EnumJobPriority.Maintenance);
        var second = Queued(EnumJobLane.Ai, EnumJobPriority.Maintenance);
        var person = Queued(EnumJobLane.Ai, EnumJobPriority.Interactive);

        CollectionAssert.AreEqual(new[] { person.JobId, first.JobId, second.JobId, idle.JobId },
            JobScheduler.InOrder(new[] { idle, second, first, person }).Select(q => q.JobId).ToList());
        CollectionAssert.AreEqual(new[] { person.JobId }, Next(new[] { idle, second, first, person }).Start.ToList());
    }

    [TestMethod]
    public void AMaintenanceJob_YieldsToAMoreUrgentOne_ButNotToOneAsUrgent()
    {
        var maintenance = Running(EnumJobLane.Ai, EnumJobPriority.Maintenance);

        var toPerson = Next(new[] { Queued(EnumJobLane.Ai, EnumJobPriority.Interactive) }, new[] { maintenance });
        var toAnother = Next(new[] { Queued(EnumJobLane.Ai, EnumJobPriority.Maintenance) }, new[] { maintenance });

        CollectionAssert.AreEqual(new[] { maintenance.JobId }, toPerson.Yield.ToList());
        Assert.AreEqual(0, toPerson.Start.Count, "it starts when the lane is free, after the unit of work");
        Assert.AreEqual(0, toAnother.Yield.Count);
    }

    [TestMethod]
    public void AnIdleJob_YieldsToMaintenance_AndOneAlreadyYielding_IsNotAskedAgain()
    {
        var idle = Running(EnumJobLane.Ai, EnumJobPriority.Idle);
        var yielding = Running(EnumJobLane.Ai, EnumJobPriority.Idle, yielding: true);

        CollectionAssert.AreEqual(new[] { idle.JobId }, Next(new[] { Queued(EnumJobLane.Ai, EnumJobPriority.Maintenance) }, new[] { idle }).Yield.ToList());
        Assert.AreEqual(0, Next(new[] { Queued(EnumJobLane.Ai, EnumJobPriority.Maintenance) }, new[] { yielding }).Yield.Count);
    }

    [TestMethod]
    public void APersonUsingTheModel_MakesTheAiLaneYield_AndStartsOnlyWhatAPersonAskedFor()
    {
        var maintenance = Running(EnumJobLane.Ai, EnumJobPriority.Maintenance);
        var light = Running(EnumJobLane.Light, EnumJobPriority.Maintenance);
        var queuedMaintenance = Queued(EnumJobLane.Ai, EnumJobPriority.Maintenance);
        var queuedLight = Queued(EnumJobLane.Light, EnumJobPriority.Idle);

        var busy = Next(new[] { queuedMaintenance }, new[] { maintenance, light }, person: true);
        var free = Next(new[] { queuedMaintenance, queuedLight }, person: true);
        var asked = Queued(EnumJobLane.Ai, EnumJobPriority.Interactive);

        CollectionAssert.AreEqual(new[] { maintenance.JobId }, busy.Yield.ToList(), "the light lane does not use the model");
        CollectionAssert.AreEqual(new[] { queuedLight.JobId }, free.Start.ToList());
        CollectionAssert.AreEqual(new[] { asked.JobId }, Next(new[] { queuedMaintenance, asked }, person: true).Start.ToList());
    }

    [TestMethod]
    public void TheCapacityOfALane_IsTheInstallations()
    {
        var a = Queued(EnumJobLane.Ai, EnumJobPriority.Interactive);
        var b = Queued(EnumJobLane.Ai, EnumJobPriority.Interactive);
        var c = Queued(EnumJobLane.Ai, EnumJobPriority.Interactive);

        var decision = Next(new[] { a, b, c }, capacity: new Dictionary<EnumJobLane, int> { [EnumJobLane.Ai] = 2 });

        CollectionAssert.AreEqual(new[] { a.JobId, b.JobId }, decision.Start.ToList());
        Assert.AreEqual(1, JobScheduler.CapacityOf(new Dictionary<EnumJobLane, int> { [EnumJobLane.Ai] = 0 }, EnumJobLane.Ai));
    }
}
