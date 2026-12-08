using KNote.Model.Jobs;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// IndexRefreshJob (KNote's background jobs, J6, T5): the quick update of the semantic index that a search asks for, now a job of the Ai
/// lane of the engine (Interactive, one for each repository): it brings the pending notes up to date as the search did before, and with
/// nothing pending it does nothing.
/// </summary>
[TestClass]
public class IndexRefreshJobTests
{
    [TestMethod]
    public async Task TheJob_BringsThePendingNotesUpToDate_AndAskingAgainGivesTheSameJob()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await fixture.AddNoteAsync("Spectrum", "Keyboard membrane of a Spectrum.");
        await fixture.RunAsync();
        var first = await fixture.AddNoteAsync("Volcano", "Lava eruption.");
        var second = await fixture.AddNoteAsync("Garden", "Tomatoes and lettuces.");

        var host = new TestJobHost("desktop-1");
        var repositoryId = Guid.NewGuid();
        host.Add(repositoryId, fixture.Service);
        await using var engine = new KntJobEngine(host);
        engine.Register(new IndexRefreshJob());
        var traits = engine.Kinds.Single().Traits;
        Assert.AreEqual((EnumJobLane.Ai, EnumJobPriority.Interactive, false, EnumJobHosts.Both),
            (traits.Lane, traits.Priority, traits.Periodic, traits.RunsOn));

        var job = engine.Enqueue(repositoryId, JobKinds.IndexRefresh, userName: "armando");
        var again = engine.Enqueue(repositoryId, JobKinds.IndexRefresh, userName: "ana");
        var outcome = await engine.CompletionAsync(job).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual(job, again, "one for each repository, queued or running");
        Assert.AreEqual((EnumJobRunResult.Done, 2, "2 notes brought up to date"), (outcome.Result, outcome.Items, outcome.Message));
        Assert.IsFalse(await fixture.IsPendingAsync(first.NoteId));
        Assert.IsFalse(await fixture.IsPendingAsync(second.NoteId));

        var nothing = await engine.CompletionAsync(engine.Enqueue(repositoryId, JobKinds.IndexRefresh)).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.AreEqual(EnumJobRunResult.NothingToDo, nothing.Result);
    }

    [TestMethod]
    public void TheMessage_SaysHowManyNotesAndFailures()
    {
        Assert.AreEqual("1 note brought up to date", IndexRefreshJob.Message(1, 0));
        Assert.AreEqual("4 notes brought up to date · 2 failed", IndexRefreshJob.Message(4, 2));
    }
}
