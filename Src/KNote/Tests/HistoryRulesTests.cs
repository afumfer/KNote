using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// HistoryRules (the history of the notes): when a change goes into the row of its session (H5), which versions the retention
/// empties (H7), the trash of the deleted notes (H8), and the tags of PatchChangeTags (NoteChangeRules.ChangeTag).
/// </summary>
[TestClass]
public class HistoryRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 25, 12, 0, 0);

    private static KLogDto Last(string action = "Updated", string user = "armando", string origin = "Desktop", int minutesAgo = 3) => new()
    {
        KLogId = Guid.NewGuid(), ActionType = action, UserName = user, Origin = origin, LastDateTime = Now.AddMinutes(-minutesAgo)
    };

    [TestMethod]
    public void TheSameUserOriginAndNote_WithinTenMinutes_Group()
    {
        Assert.IsTrue(HistoryRules.CanGroup(Last(), "Armando", EnumHistoryOrigin.Desktop, Now));
        Assert.IsTrue(HistoryRules.CanGroup(Last("Created"), "armando", EnumHistoryOrigin.Desktop, Now));
        Assert.IsTrue(HistoryRules.CanGroup(Last(minutesAgo: 9), "armando", EnumHistoryOrigin.Desktop, Now));
    }

    [TestMethod]
    public void AnotherUserOriginOrAction_OrTenMinutesLater_DontGroup()
    {
        Assert.IsFalse(HistoryRules.CanGroup(null, "armando", EnumHistoryOrigin.Desktop, Now));
        Assert.IsFalse(HistoryRules.CanGroup(Last(user: "marta"), "armando", EnumHistoryOrigin.Desktop, Now));
        Assert.IsFalse(HistoryRules.CanGroup(Last(), "armando", EnumHistoryOrigin.Web, Now));
        Assert.IsFalse(HistoryRules.CanGroup(Last(minutesAgo: 10), "armando", EnumHistoryOrigin.Desktop, Now));
        Assert.IsFalse(HistoryRules.CanGroup(Last(minutesAgo: -1), "armando", EnumHistoryOrigin.Desktop, Now));
        Assert.IsFalse(HistoryRules.CanGroup(Last("Deleted"), "armando", EnumHistoryOrigin.Desktop, Now));
        Assert.IsFalse(HistoryRules.CanGroup(Last("Restored"), "armando", EnumHistoryOrigin.Desktop, Now));
    }

    [TestMethod]
    public void Timestamp_IsToTheMillisecond()
    {
        var moment = new DateTime(2026, 11, 25, 10, 31, 12, 987).AddTicks(1234);
        Assert.AreEqual(new DateTime(2026, 11, 25, 10, 31, 12, 987), HistoryRules.Timestamp(moment));
    }

    [TestMethod]
    public void Retention_KeepsAllForThreeMonths_ThenOneADay_ThenOneAMonth()
    {
        var rows = new List<KLogDto>
        {
            Copy(Now.AddDays(-1)), Copy(Now.AddDays(-1).AddHours(1)),                       // all of them
            Copy(Now.AddMonths(-4)), Copy(Now.AddMonths(-4).AddHours(2)),                  // one that day: the first
            Copy(Now.AddMonths(-4).AddDays(1)),                                             // another day
            Copy(new DateTime(2025, 6, 3)), Copy(new DateTime(2025, 6, 20)),               // one that month: the first
            Copy(new DateTime(2025, 5, 2)),
            new KLogDto { KLogId = Guid.NewGuid(), RegistryDateTime = Now.AddMonths(-5) }   // no version
        };

        var empty = HistoryRules.CopiesToEmpty(rows, new HistoryRetentionDto(), Now);

        CollectionAssert.AreEquivalent(new[] { rows[3].KLogId, rows[6].KLogId }, empty);
    }

    [TestMethod]
    public void Retention_AboveTheMaximum_EmptiesTheOldest()
    {
        var rows = Enumerable.Range(0, 6).Select(i => Copy(Now.AddDays(-i))).ToList();

        var empty = HistoryRules.CopiesToEmpty(rows, new HistoryRetentionDto { MaxCopiesPerNote = 4 }, Now);

        CollectionAssert.AreEquivalent(new[] { rows[5].KLogId, rows[4].KLogId }, empty);
    }

    [TestMethod]
    public void TheRetention_ReadsWithItsDefaults()
    {
        var defaults = HistoryRetentionDto.FromJson(null);
        Assert.AreEqual(3, defaults.KeepAllMonths);
        Assert.AreEqual(12, defaults.DailyUntilMonths);
        Assert.AreEqual(2, defaults.MaxContentSizeMB);
        Assert.AreEqual(500, defaults.MaxCopiesPerNote);
        Assert.AreEqual(30, defaults.DeletedNotesDays);
        Assert.AreEqual(30, HistoryRetentionDto.FromJson("not json").DeletedNotesDays);

        var stored = HistoryRetentionDto.FromJson("{\"keepAllMonths\":6,\"dailyUntilMonths\":2,\"deletedNotesDays\":7}");
        Assert.AreEqual(6, stored.KeepAllMonths);
        Assert.AreEqual(6, stored.DailyUntilMonths, "never shorter than the period with all of them");
        Assert.AreEqual(Now.AddDays(-7), HistoryRules.DeletedNotesLimit(stored, Now));
    }

    [TestMethod]
    public void TheRetention_ValidatesItsLimits_AndItsJsonHasOnlyItsValues()
    {
        Assert.IsTrue(new HistoryRetentionDto().IsValid());
        Assert.IsFalse(new HistoryRetentionDto { KeepAllMonths = -1 }.IsValid());
        Assert.IsFalse(new HistoryRetentionDto { MaxCopiesPerNote = 0 }.IsValid());
        Assert.IsFalse(new HistoryRetentionDto { DeletedNotesDays = HistoryRetentionDto.MaxDeletedNotesDays + 1 }.IsValid());
        Assert.IsFalse(new HistoryRetentionDto { KeepAllMonths = 6, DailyUntilMonths = 3 }.IsValid());

        Assert.AreEqual("{\"keepAllMonths\":3,\"dailyUntilMonths\":12,\"maxContentSizeMB\":2,\"maxCopiesPerNote\":500,\"deletedNotesDays\":30,\"jobLogDays\":90}",
            new HistoryRetentionDto().ToJson());
        Assert.AreEqual(90, HistoryRetentionDto.FromJson("{\"keepAllMonths\":3}").JobLogDays, "a retention saved before T.3c reads 90 days");
    }

    [TestMethod]
    public void ABigNote_IsNotedWithoutItsCopy()
    {
        var retention = new HistoryRetentionDto { MaxContentSizeMB = 1 };
        Assert.IsTrue(HistoryRules.FitsCopy(1024 * 1024, retention));
        Assert.IsFalse(HistoryRules.FitsCopy(1024 * 1024 + 1, retention));
        Assert.AreEqual(5, HistoryRules.ContentSize("ñañ"));
    }

    [TestMethod]
    public void NoteTitle()
    {
        Assert.AreEqual("#340 Amstrad CPC 464", HistoryRules.NoteTitle(340, "Amstrad CPC 464"));
        Assert.AreEqual(KLogDto.MaxEntityTitleLength, HistoryRules.NoteTitle(1, new string('x', 1000)).Length);
    }

    [TestMethod]
    public void ChangeTag_AsTheRepositoriesDidIt()
    {
        Assert.AreEqual("a b", NoteChangeRules.ChangeTag("a", null, "b"));
        Assert.AreEqual("a", NoteChangeRules.ChangeTag("a", "", "a"));
        Assert.AreEqual("b", NoteChangeRules.ChangeTag(null, null, "b"));
        Assert.AreEqual("x c", NoteChangeRules.ChangeTag("a c", "a", "x"));
        Assert.AreEqual("c", NoteChangeRules.ChangeTag("a c", "a", null));
    }

    [TestMethod]
    public void TheVersionAfterAChange_IsTheCopyOfTheNextRowWithOne_OrTheNoteNow()
    {
        var created = Row(1, "Created", copy: false, EnumHistoryFields.None);
        var edited = Row(2, "Updated", copy: true, EnumHistoryFields.Description);
        var taskOnly = Row(3, "Updated", copy: false, EnumHistoryFields.Tasks);
        var renamed = Row(4, "Updated", copy: true, EnumHistoryFields.Topic);
        var rows = new[] { renamed, created, taskOnly, edited };

        Assert.AreEqual(edited, HistoryRules.VersionAfter(rows, created.KLogId).CopyRow, "how the note was before the next change");
        var afterEdit = HistoryRules.VersionAfter(rows, edited.KLogId);
        Assert.AreEqual(renamed, afterEdit.CopyRow, "a row of its tasks only has no copy and doesn't count");
        Assert.IsTrue(afterEdit.Exact);
        var last = HistoryRules.VersionAfter(rows, renamed.KLogId);
        Assert.IsTrue(last.CurrentNote);
        Assert.IsTrue(last.Exact);
        Assert.IsNull(HistoryRules.VersionAfter(rows, Guid.NewGuid()));
    }

    [TestMethod]
    public void WithoutACopyInBetween_TheVersionIncludesLaterChanges()
    {
        var first = Row(1, "Updated", copy: true, EnumHistoryFields.Topic);
        var emptied = Row(2, "Updated", copy: false, EnumHistoryFields.Description); // its copy emptied by the retention
        var next = Row(3, "Updated", copy: true, EnumHistoryFields.Topic);

        var version = HistoryRules.VersionAfter(new[] { first, emptied, next }, first.KLogId);

        Assert.AreEqual(next, version.CopyRow);
        Assert.IsFalse(version.Exact);
        Assert.AreEqual(emptied.LastDateTime, version.IncludesUntil);
        StringAssert.StartsWith(HistoryRules.VersionNotice(version.IncludesUntil), "Includes later changes, up to ");
        Assert.IsNull(HistoryRules.VersionNotice(null));
    }

    [TestMethod]
    public void TheVersionAtTheEndOfAPeriod_IsTheCopyOfTheFirstLaterRowWithOne_OrTheNoteNow()
    {
        // 3a.3 (A10): the period ends at the minute 10.
        var end = Now.AddMinutes(10);
        var before = Row(2, "Updated", copy: true, EnumHistoryFields.Description);
        var taskOnly = Row(12, "Updated", copy: false, EnumHistoryFields.Tasks);
        var edited = Row(15, "Updated", copy: true, EnumHistoryFields.Description);
        var renamed = Row(20, "Updated", copy: true, EnumHistoryFields.Topic);

        var version = HistoryRules.VersionAt(new[] { renamed, before, edited, taskOnly }, end);
        Assert.AreEqual(edited, version.CopyRow, "how the note was before its first change after the end; a row of its parts doesn't count");
        Assert.IsTrue(version.Exact);

        var unchanged = HistoryRules.VersionAt(new[] { before, taskOnly }, end);
        Assert.IsTrue(unchanged.CurrentNote, "not changed after the end: the note now");
        Assert.IsTrue(unchanged.Exact);
        Assert.IsTrue(HistoryRules.VersionAt(null, end).CurrentNote);
    }

    [TestMethod]
    public void AtTheEndOfAPeriod_AChangeWithoutCopyAfterIt_OrASessionThatWentOn_IsNotExact()
    {
        var end = Now.AddMinutes(10);
        var emptied = Row(12, "Updated", copy: false, EnumHistoryFields.Description); // its copy emptied by the retention
        var next = Row(15, "Updated", copy: true, EnumHistoryFields.Topic);

        var version = HistoryRules.VersionAt(new[] { emptied, next }, end);
        Assert.AreEqual(next, version.CopyRow);
        Assert.IsFalse(version.Exact);
        Assert.AreEqual(emptied.LastDateTime, version.IncludesUntil);

        var withoutCopies = HistoryRules.VersionAt(new[] { emptied }, end);
        Assert.IsTrue(withoutCopies.CurrentNote);
        Assert.IsFalse(withoutCopies.Exact);

        // A session from the minute 8 to the minute 13: its copy is how the note was before the minute 8; it is read after it.
        var session = new KLogDto
        {
            KLogId = Guid.NewGuid(), ActionType = "Updated", Fields = EnumHistoryFields.Description, PreviousContentSize = 10,
            RegistryDateTime = Now.AddMinutes(8), LastDateTime = Now.AddMinutes(13)
        };
        var straddling = HistoryRules.VersionAt(new[] { session, next }, end);
        Assert.AreEqual(next, straddling.CopyRow);
        Assert.IsFalse(straddling.Exact);
        Assert.AreEqual(session.LastDateTime, straddling.IncludesUntil);
        Assert.IsTrue(HistoryRules.VersionAt(new[] { session }, end) is { CurrentNote: true, Exact: false });
    }

    [TestMethod]
    public void WhenText_IsAMomentOrASession()
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo("es-ES");
        var moment = new KLogDto { RegistryDateTime = new DateTime(2026, 11, 25, 10, 5, 0), LastDateTime = new DateTime(2026, 11, 25, 10, 5, 30) };
        var session = new KLogDto { RegistryDateTime = new DateTime(2026, 11, 25, 10, 5, 0), LastDateTime = new DateTime(2026, 11, 25, 10, 31, 0) };

        Assert.AreEqual("25/11/2026 10:05", HistoryRules.WhenText(moment, culture));
        Assert.AreEqual("25/11/2026 10:05–10:31", HistoryRules.WhenText(session, culture));
    }

    [TestMethod]
    public void Compare_IsForTheChangesOfTheNotesOwnData()
    {
        Assert.IsTrue(HistoryRules.CanCompare(Row(1, "Created", copy: false, EnumHistoryFields.None)));
        Assert.IsTrue(HistoryRules.CanCompare(Row(2, "Updated", copy: true, EnumHistoryFields.Description)));
        Assert.IsTrue(HistoryRules.CanCompare(Row(3, "Restored", copy: true, EnumHistoryFields.Topic)));
        Assert.IsFalse(HistoryRules.CanCompare(Row(4, "Updated", copy: false, EnumHistoryFields.Tasks)), "only its parts");
        Assert.IsFalse(HistoryRules.CanCompare(Row(5, "Deleted", copy: true, EnumHistoryFields.None)));
        Assert.IsFalse(HistoryRules.CanCompare(null));
    }

    [TestMethod]
    public void TheNoteBeforeAChange_IsItsCopy_OrAnEmptyNote()
    {
        var created = Row(1, "Created", copy: false, EnumHistoryFields.None);
        var edited = Row(2, "Updated", copy: true, EnumHistoryFields.Description);
        var emptied = Row(3, "Updated", copy: false, EnumHistoryFields.Description);

        Assert.IsTrue(HistoryRules.VersionBefore(created).EmptyNote);
        Assert.AreEqual(edited, HistoryRules.VersionBefore(edited).CopyRow);
        Assert.IsNull(HistoryRules.VersionBefore(emptied), "its copy is gone");
    }

    [TestMethod]
    public void TheRowsWithALaterCopy_CanBeRestored()
    {
        var created = Row(1, "Created", copy: false, EnumHistoryFields.None);
        var edited = Row(2, "Updated", copy: true, EnumHistoryFields.Description);
        var taskOnly = Row(3, "Updated", copy: false, EnumHistoryFields.Tasks);
        var renamed = Row(4, "Updated", copy: true, EnumHistoryFields.Topic);
        var last = Row(5, "Updated", copy: false, EnumHistoryFields.Tasks);

        var restorable = HistoryRules.Restorable(new[] { last, renamed, created, taskOnly, edited });

        CollectionAssert.AreEquivalent(new[] { created.KLogId, edited.KLogId, taskOnly.KLogId }, restorable.ToArray(),
            "the last copy is how the note was before «renamed»: after it, the note now");
    }

    [TestMethod]
    public void ADeletedNote_HasNothingToRestore()
    {
        var edited = Row(1, "Updated", copy: true, EnumHistoryFields.Description);
        var renamed = Row(2, "Updated", copy: true, EnumHistoryFields.Topic);
        var deleted = Row(3, "Deleted", copy: true, EnumHistoryFields.None);

        Assert.AreEqual(0, HistoryRules.Restorable(new[] { edited, renamed, deleted }).Count, "it is recovered from «Deleted notes» (H24)");
    }

    [TestMethod]
    public void ARestore_SaysWhichVersion()
    {
        var details = new NoteChangeDetailsDto
        {
            Restored = new HistoryRestoredDto { VersionOf = new DateTime(2026, 11, 25, 10, 31, 0) },
            Topic = new HistoryValueChangeDto { Before = "B", After = "A" }
        };

        Assert.AreEqual("Restored the version of 2026-11-25 10:31 · Topic: «B» → «A»", NoteChangeDescriber.Render(details));
        Assert.AreEqual(EnumHistoryFields.Topic, details.Fields);
    }

    [TestMethod]
    public void AShorterRetention_IsToldBeforeSaving()
    {
        var before = new HistoryRetentionDto();
        var shorter = new HistoryRetentionDto { KeepAllMonths = 1, DailyUntilMonths = 12, MaxCopiesPerNote = 100, DeletedNotesDays = 7 };

        var lines = HistoryRules.RetentionReductions(before, shorter);

        CollectionAssert.AreEqual(new[]
        {
            "All the versions: 3 → 1 months. Older ones keep one a day.",
            "Versions per note: 500 → 100. The oldest ones above it are emptied.",
            "Days in the deleted notes: 30 → 7. Notes deleted before can no longer be recovered."
        }, lines);
        Assert.AreEqual(0, HistoryRules.RetentionReductions(before, new HistoryRetentionDto { KeepAllMonths = 6, DailyUntilMonths = 24 }).Count,
            "keeping more says nothing");
    }

    [TestMethod]
    public void TheDaysOfTheJobsLog_90ByDefault_0To3650_AndAShorterOneIsTold()
    {
        var before = new HistoryRetentionDto();
        Assert.AreEqual(90, before.JobLogDays);
        Assert.IsTrue(string.IsNullOrEmpty(new HistoryRetentionDto { JobLogDays = 0 }.GetErrorMessage()));
        Assert.IsFalse(string.IsNullOrEmpty(new HistoryRetentionDto { JobLogDays = HistoryRetentionDto.MaxJobLogDays + 1 }.GetErrorMessage()));
        Assert.AreEqual(HistoryRetentionDto.MaxJobLogDays, new HistoryRetentionDto { JobLogDays = 99999 }.Normalized().JobLogDays);

        CollectionAssert.AreEqual(new[] { "Days of the background jobs log: 90 → 30. Older rows of the jobs are deleted." },
            HistoryRules.RetentionReductions(before, new HistoryRetentionDto { JobLogDays = 30 }));
        CollectionAssert.AreEqual(new[] { "Days of the background jobs log: 90 → 0. The jobs are no longer noted, and their rows are deleted." },
            HistoryRules.RetentionReductions(before, new HistoryRetentionDto { JobLogDays = 0 }));
        Assert.AreEqual(0, HistoryRules.RetentionReductions(before, new HistoryRetentionDto { JobLogDays = 365 }).Count);
    }

    [TestMethod]
    public void TheNumberAndTopic_OfATitle()
    {
        Assert.AreEqual(340, HistoryRules.NoteNumberOf("#340 Amstrad CPC 464"));
        Assert.AreEqual("Amstrad CPC 464", HistoryRules.NoteTopicOf("#340 Amstrad CPC 464"));
        Assert.AreEqual(0, HistoryRules.NoteNumberOf("Equipment"));
        Assert.AreEqual("Equipment", HistoryRules.NoteTopicOf("Equipment"));
        Assert.AreEqual(0, HistoryRules.NoteNumberOf(null));
    }

    [TestMethod]
    public void TheSummaryOfTheChanges_SaysWhenTheHistoryStarts()
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo("es-ES");
        var since = new DateTime(2026, 11, 25, 9, 30, 0);

        Assert.AreEqual("37 changes from 25/11/2026 to 26/11/2026",
            HistoryRules.ChangesSummary(37, new DateTime(2026, 11, 25), new DateTime(2026, 11, 26), since, culture));
        Assert.AreEqual("1 change from 1/11/2026 to 26/11/2026 (the history starts on 25/11/2026)",
            HistoryRules.ChangesSummary(1, new DateTime(2026, 11, 1), new DateTime(2026, 11, 26), since, culture),
            "a period before the history shows nothing more: it says why");
        Assert.AreEqual("No changes from 20/11/2026 to 26/11/2026",
            HistoryRules.ChangesSummary(0, new DateTime(2026, 11, 20), new DateTime(2026, 11, 26), null, culture));
    }

    [TestMethod]
    public void AVersion_CanBeSeenUnlessItsCopyIsGoneForGood()
    {
        KLogDto NoteRow(string action, bool copy) => new()
        {
            KLogId = Guid.NewGuid(), EntityName = HistoryEntities.Note, ActionType = action, PreviousContentSize = copy ? 10 : null
        };

        Assert.IsTrue(HistoryRules.CanSeeVersion(NoteRow("Updated", copy: false), noteExists: false), "a later row may keep it");
        Assert.IsTrue(HistoryRules.CanSeeVersion(NoteRow("Deleted", copy: true), noteExists: false), "as it was deleted");
        Assert.IsTrue(HistoryRules.CanSeeVersion(NoteRow("Deleted", copy: false), noteExists: true), "recovered since: the note now");
        Assert.IsFalse(HistoryRules.CanSeeVersion(NoteRow("Deleted", copy: false), noteExists: false), "emptied by the trash or removed");
        Assert.IsFalse(HistoryRules.CanSeeVersion(NoteRow("Removed", copy: false), noteExists: false));
        Assert.IsFalse(HistoryRules.CanSeeVersion(new KLogDto { EntityName = HistoryEntities.Folder, ActionType = "Updated" }, false));

        Assert.IsTrue(HistoryRules.IsPermanentVersionError(HistoryRules.VersionCopyNotKept));
        Assert.IsTrue(HistoryRules.IsPermanentVersionError("Error.\n" + HistoryRules.VersionNotInHistory));
        Assert.IsFalse(HistoryRules.IsPermanentVersionError("Error. The web server could not be reached."), "this one, «Retry»");
        Assert.AreEqual("Removed permanently from the deleted notes", NoteChangeDescriber.Render(new NoteChangeDetailsDto { RemovedPermanently = true }));
    }

    [TestMethod]
    public void ARecovery_SaysWhenTheNoteWasDeleted()
    {
        var details = new NoteChangeDetailsDto { Restored = new HistoryRestoredDto { Recovered = true, VersionOf = new DateTime(2026, 11, 20, 9, 0, 0) } };

        Assert.AreEqual("Recovered from the deleted notes (deleted 2026-11-20 09:00)", NoteChangeDescriber.Render(details));
    }

    private static KLogDto Row(int minute, string action, bool copy, EnumHistoryFields fields) => new()
    {
        KLogId = Guid.NewGuid(), ActionType = action, Fields = fields, PreviousContentSize = copy ? 10 : null,
        RegistryDateTime = Now.AddMinutes(minute), LastDateTime = Now.AddMinutes(minute).AddSeconds(20)
    };

    private static KLogDto Copy(DateTime when) => new()
    {
        KLogId = Guid.NewGuid(), RegistryDateTime = when, LastDateTime = when, PreviousContentSize = 100
    };
}
