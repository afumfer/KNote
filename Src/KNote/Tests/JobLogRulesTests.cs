using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;

namespace KNote.Tests;

/// <summary>
/// JobLogRules (KNote's background jobs, T.3c, T42-T48): which runs are noted, when a run goes into the row of the day of its job, what that
/// row keeps (its runs, items, failures, last errors and the notes it touched, the newest first), its line in words and the notes that
/// «Open note ...» offers; and how «Repository changes» shows those rows.
/// </summary>
[TestClass]
public class JobLogRulesTests
{
    private static readonly DateTime Today = new(2026, 12, 6, 10, 0, 0);

    private static JobLogRules.JobRun Run(EnumJobRunResult result = EnumJobRunResult.Done, string message = "Emptied 40 copies of 12 notes",
        int items = 40, int failures = 0, string installation = "pc-1", string user = null, params JobNoteDto[] notes) =>
        new(JobKinds.HistoryPurge, result, message, items, failures, installation, "SERVER01", EnumJobHosts.Server, user, notes);

    private static JobNoteDto Note(int number) => new() { NoteId = Guid.NewGuid(), NoteNumber = number, Topic = $"Note {number}" };

    private static KLogDto Row(JobRunDetailsDto details, string action = nameof(EnumHistoryAction.Ran), DateTime? last = null, string user = null) => new()
    {
        KLogId = Guid.NewGuid(), EntityId = JobLogRules.JobId(JobKinds.HistoryPurge), EntityName = HistoryEntities.Job, ActionType = action,
        UserName = user, EntityTitle = "History purge", LastDateTime = last ?? Today, RegistryDateTime = last ?? Today, ChangeDetails = details.ToJson()
    };

    [TestMethod]
    public void TheIdOfAJob_IsTheSameForItsKind_WithoutCase()
    {
        Assert.AreEqual(JobLogRules.JobId(JobKinds.HistoryPurge), JobLogRules.JobId("historypurge"));
        Assert.AreNotEqual(JobLogRules.JobId(JobKinds.HistoryPurge), JobLogRules.JobId(JobKinds.SemanticIndex));
        Assert.AreNotEqual(Guid.Empty, JobLogRules.JobId(JobKinds.HistoryPurge));
    }

    [TestMethod]
    public void ARunIsNoted_IfItFailed_OrDidSomething_NeverWithNothingToDo()
    {
        Assert.IsTrue(JobLogRules.IsNoted(EnumJobRunResult.Failed, 0));
        Assert.IsTrue(JobLogRules.IsNoted(EnumJobRunResult.Done, 3));
        Assert.IsTrue(JobLogRules.IsNoted(EnumJobRunResult.MoreWork, 50));
        Assert.IsTrue(JobLogRules.IsNoted(EnumJobRunResult.Canceled, 1), "canceled after doing something");
        Assert.IsFalse(JobLogRules.IsNoted(EnumJobRunResult.Canceled, 0));
        Assert.IsFalse(JobLogRules.IsNoted(EnumJobRunResult.Done, 0));
        Assert.IsFalse(JobLogRules.IsNoted(EnumJobRunResult.NothingToDo, 5));
    }

    [TestMethod]
    public void ARunGoesIntoTheRowOfItsDay_SameInstallationAndUser_WithoutFailures()
    {
        var row = Row(JobLogRules.Add(null, Run()));

        Assert.IsTrue(JobLogRules.CanGroup(row, Run(), Today.AddHours(5)));
        Assert.IsFalse(JobLogRules.CanGroup(row, Run(), Today.AddDays(1)), "another day");
        Assert.IsFalse(JobLogRules.CanGroup(row, Run(installation: "pc-2"), Today), "another installation");
        Assert.IsFalse(JobLogRules.CanGroup(row, Run(user: "marta"), Today), "another user");
        Assert.IsFalse(JobLogRules.CanGroup(row, Run(EnumJobRunResult.Failed, "Timeout"), Today), "a failure opens its own row");
        Assert.IsFalse(JobLogRules.CanGroup(Row(JobLogRules.Add(null, Run(EnumJobRunResult.Failed, "Timeout")), nameof(EnumHistoryAction.Failed)),
            Run(), Today), "and the runs after it open a new one");
        Assert.IsFalse(JobLogRules.CanGroup(null, Run(), Today));

        var asked = Row(JobLogRules.Add(null, Run(user: "marta")), user: "MARTA");
        Assert.IsTrue(JobLogRules.CanGroup(asked, Run(user: "marta"), Today), "the user without case");
    }

    // On a Server the users and the installations interleave: a run goes into the row of its own installation and user, not the newest of the job.
    [TestMethod]
    public void ARunGoesIntoItsOwnRowOfTheDay_AlthoughOthersCameAfter()
    {
        var marta = Row(JobLogRules.Add(null, Run(user: "marta")), last: Today.AddHours(-3), user: "marta");
        var luis = Row(JobLogRules.Add(null, Run(user: "luis")), last: Today.AddHours(-1), user: "luis");
        var otherComputer = Row(JobLogRules.Add(null, Run(installation: "pc-2", user: "marta")), last: Today.AddMinutes(-5), user: "marta");
        var rows = new[] { otherComputer, luis, marta };

        Assert.AreSame(marta, JobLogRules.RowToGroupWith(rows, Run(user: "marta"), Today));
        Assert.AreSame(luis, JobLogRules.RowToGroupWith(rows, Run(user: "LUIS"), Today), "the user without case");
        Assert.IsNull(JobLogRules.RowToGroupWith(rows, Run(user: "sara"), Today), "a user without a row of the day opens one");
        Assert.IsNull(JobLogRules.RowToGroupWith(rows, Run(EnumJobRunResult.Failed, "Timeout", user: "marta"), Today), "a failure, its own row");

        var failed = Row(JobLogRules.Add(null, Run(EnumJobRunResult.Failed, "Timeout", user: "marta")), nameof(EnumHistoryAction.Failed),
            Today.AddMinutes(-2), "marta");
        Assert.IsNull(JobLogRules.RowToGroupWith(rows.Append(failed), Run(user: "marta"), Today), "after its failure, a new row");
        Assert.IsNull(JobLogRules.RowToGroupWith(Array.Empty<KLogDto>(), Run(), Today));
    }

    [TestMethod]
    public void TheRowAddsItsRuns_TheNotesNewestFirstWithoutRepeating_AndTheLastErrors()
    {
        var a = Note(1);
        var b = Note(2);
        var c = Note(3);
        var details = JobLogRules.Add(null, Run(items: 10, notes: new[] { a, b }));
        details = JobLogRules.Add(details, Run(EnumJobRunResult.Canceled, "Stopped", items: 5, failures: 1, notes: new[] { c, a }));

        Assert.AreEqual(2, details.Runs);
        Assert.AreEqual(15, details.Items);
        Assert.AreEqual(1, details.Failures);
        Assert.AreEqual(1, details.Canceled);
        Assert.AreEqual("Stopped", details.LastMessage);
        CollectionAssert.AreEqual(new[] { c.NoteId, a.NoteId, b.NoteId }, details.Notes.Select(n => n.NoteId).ToList());
        Assert.AreEqual("SERVER01", details.Computer);
        Assert.AreEqual(EnumJobHosts.Server, details.Host);

        for (var i = 0; i < JobRunDetailsDto.MaxErrors + 3; i++)
            details = JobLogRules.Add(details, Run(EnumJobRunResult.Failed, $"Error {i}", items: 0));
        Assert.AreEqual(JobRunDetailsDto.MaxErrors, details.Errors.Count);
        Assert.AreEqual($"Error {JobRunDetailsDto.MaxErrors + 2}", details.Errors.Last());
        Assert.AreEqual("Stopped", details.LastMessage, "a failure keeps the last message of a run that worked");

        var many = JobLogRules.Add(null, Run(notes: Enumerable.Range(1, JobRunDetailsDto.MaxNotes + 20).Select(Note).ToArray()));
        Assert.AreEqual(JobRunDetailsDto.MaxNotes, many.Notes.Count);

        var original = JobLogRules.Add(null, Run());
        JobLogRules.Add(original, Run());
        Assert.AreEqual(1, original.Runs, "adding doesn't change the details it receives");
    }

    [TestMethod]
    public void TheLineOfARow_SaysTheRunsWhereTheItemsTheLastMessageAndTheFailures()
    {
        var one = JobLogRules.Add(null, Run(items: 1));
        Assert.AreEqual("1 run on SERVER01 · 1 item · Emptied 40 copies of 12 notes", JobLogRules.Line(one));

        var three = JobLogRules.Add(JobLogRules.Add(JobLogRules.Add(null, Run(items: 100)), Run(items: 20)),
            Run(EnumJobRunResult.Failed, "The database is locked", items: 0));
        Assert.AreEqual("3 runs on SERVER01 · 120 items · last: Emptied 40 copies of 12 notes · 1 failed: The database is locked",
            JobLogRules.Line(three));

        var canceled = JobLogRules.Add(null, Run(EnumJobRunResult.Canceled, "", items: 2));
        Assert.AreEqual("1 run on SERVER01 · 2 items · 1 canceled", JobLogRules.Line(canceled));
        Assert.AreEqual("", JobLogRules.Line(null));
    }

    [TestMethod]
    public void OpenNote_OffersTheNotesOfTheRowThatStillExist_InItsOrder()
    {
        var a = Note(12);
        var gone = Note(13);
        var b = Note(14);
        var row = Row(JobLogRules.Add(null, Run(notes: new[] { a, gone, b })));

        var notes = JobLogRules.NotesToOpen(row, new[] { b.NoteId, a.NoteId });

        CollectionAssert.AreEqual(new[] { a.NoteId, b.NoteId }, notes.Select(n => n.NoteId).ToList());
        Assert.AreEqual("#12 Note 12", JobLogRules.NoteText(a));
        Assert.AreEqual(0, JobLogRules.NotesToOpen(new KLogDto { EntityName = HistoryEntities.Note, EntityId = a.NoteId }, new[] { a.NoteId }).Count,
            "only the rows of the jobs");
        Assert.AreEqual(0, JobLogRules.NotesToOpen(null, new[] { a.NoteId }).Count);
    }

    [TestMethod]
    public void RepositoryChanges_ShowsTheJobsToEverybody_WithoutState()
    {
        var row = Row(JobLogRules.Add(null, Run()));

        Assert.IsTrue(HistoryRules.ChangeKinds(false).Any(k => k.EntityName == HistoryEntities.Job && k.Text == "Background jobs"));
        Assert.IsTrue(HistoryRules.ChangeKinds(true).Any(k => k.EntityName == HistoryEntities.Job));
        Assert.IsTrue(HistoryRules.ChangeActions.Any(a => a.ActionType == nameof(EnumHistoryAction.Ran)));
        Assert.IsTrue(HistoryRules.ChangeActions.Any(a => a.ActionType == nameof(EnumHistoryAction.Failed)));
        Assert.AreEqual("Background job: History purge", HistoryRules.WhatText(row));
        Assert.AreEqual(EnumHistoryRowState.None, HistoryRowStates.ForChange(row, false, null, true));
        Assert.IsFalse(HistoryRules.CanSeeVersion(row, false));
    }

    [TestMethod]
    public void TheTabLog_SaysWhoAskedAndWhichJob()
    {
        var row = Row(JobLogRules.Add(null, Run()));
        Assert.AreEqual(JobTexts.ScheduledBy, JobTexts.LogRequestedBy(row));
        Assert.AreEqual("marta", JobTexts.LogRequestedBy(Row(JobLogRules.Add(null, Run(user: "marta")), user: "marta")));
        Assert.AreEqual("History purge", JobTexts.LogJob(row));
        Assert.IsFalse(JobTexts.LogFailed(row));
        Assert.IsTrue(JobTexts.LogFailed(Row(JobLogRules.Add(null, Run(EnumJobRunResult.Failed)), nameof(EnumHistoryAction.Failed))));
        Assert.AreEqual("1 row in the last 7 days", JobTexts.LogSummary(1));
        Assert.AreEqual("1,234 rows in the last 7 days", JobTexts.LogSummary(1234).Replace(".", ","));
    }
}
