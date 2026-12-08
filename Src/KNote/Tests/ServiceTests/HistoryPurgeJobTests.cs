using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Repository;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// HistoryPurgeJob (KNote's background jobs, T.2a, C1): the daily purge of the history applies the retention to every note with old copies
/// (until then only to a note that changed again) and empties the trash; the rows stay. It runs when the repository is opened and at 03:00,
/// in the light lane. Dapper and EF.
/// </summary>
[TestClass]
public class HistoryPurgeJobTests
{
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ThePurge_AppliesTheRetentionToEveryOldNote_AndKeepsTheRows(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = new KntService(db.CreateRepository(orm), activateMessageBroker: false) { HistoryOrigin = EnumHistoryOrigin.Desktop };
        var repository = service.Repository;
        var home = (await repository.Folders.GetAsync(KntConst.DefaultFolderNumber)).Entity;
        var note = new NoteDto
        {
            NoteId = Guid.NewGuid(), Topic = "Old note", Description = "Text", Tags = "", FolderId = home.FolderId, ContentType = "markdown",
            CreationDateTime = DateTime.Now.AddYears(-1), ModificationDateTime = DateTime.Now.AddYears(-1)
        };
        Assert.IsTrue((await repository.Notes.AddAsync(note)).IsValid);
        // Two copies of the same day, five months ago: past the months with every version, one a day is kept.
        var day = DateTime.Now.Date.AddMonths(-5).AddHours(10);
        foreach (var at in new[] { day, day.AddHours(2) })
            Assert.IsTrue((await repository.Notes.UpdateAsync(note, history: new KLogWriteDto { Row = Row(note.NoteId, at), PreviousContent = "{}" })).IsValid);

        var host = new TestJobHost("desktop-1");
        var repositoryId = Guid.NewGuid();
        host.Add(repositoryId, service);
        await using var engine = new KntJobEngine(host);
        engine.Register(new HistoryPurgeJob());

        var purge = JobTestWaits.NextJobOf(engine, JobKinds.HistoryPurge);
        await engine.TickAsync();
        var outcome = await purge.Within();

        Assert.AreEqual((EnumJobRunResult.Done, 1, "Emptied 1 copy of 1 note"), (outcome.Result, outcome.Items, outcome.Message));
        var rows = (await repository.History.GetEntityHistoryAsync(HistoryEntities.Note, note.NoteId)).Entity;
        Assert.HasCount(2, rows, "the rows stay");
        Assert.AreEqual(1, rows.Count(r => r.HasPreviousContent));
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "next, at 03:00");
        Assert.AreEqual(TimeSpan.FromHours(3), engine.Snapshot().Single().NextDue!.Value.ToLocalTime().TimeOfDay);
    }

    [TestMethod]
    public void TheMessage_SaysWhatWasEmptied()
    {
        Assert.AreEqual("Emptied 3 copies of 2 notes · 1 deleted note emptied", HistoryPurgeJob.Message(1, 2, 3));
        Assert.AreEqual("2 deleted notes emptied", HistoryPurgeJob.Message(2, 0, 0));
    }

    private static KLogDto Row(Guid noteId, DateTime at) => new()
    {
        KLogId = Guid.NewGuid(), EntityName = HistoryEntities.Note, EntityId = noteId, ActionType = nameof(EnumHistoryAction.Updated),
        UserName = "armando", Origin = nameof(EnumHistoryOrigin.Desktop), RegistryDateTime = at, LastDateTime = at, RegistryMessage = "Changed",
        EntityTitle = "#1 Old note"
    };
}
