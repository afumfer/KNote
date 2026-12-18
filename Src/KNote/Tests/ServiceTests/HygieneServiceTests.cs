using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Tests.Helpers;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// What could be tidied up in a repository (KNote Atlas, stage 6, L10-L12) through the Service layer, with both ORMs, and the tool of the
/// assistant that gives it, called by its name as the model does.
/// </summary>
[TestClass]
public class HygieneServiceTests
{
    private static readonly string Long = string.Concat(Enumerable.Repeat("The history of the Cirrus Logic graphics chips. ", 8));

    private sealed class NoHost : IKNoteAiToolsHost
    {
        public Task<AiNoteDestination> GetNewNoteDestinationAsync() => Task.FromResult<AiNoteDestination>(null!);
        public void OnNoteCreated(IKntService service, NoteExtendedDto note, bool openEditor = true) { }
    }

    private static async Task<HygieneReportDto> ReportAsync(SemanticIndexFixture fixture)
    {
        var res = await fixture.Service.Notes.GetHygieneReportAsync();
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity;
    }

    // The notes of the test (not the ones a new repository comes with) as if they had been modified for the last time some months ago.
    private static async Task AgeNotesAsync(SemanticIndexFixture fixture, int months, int fromNumber)
    {
        using var connection = new SqliteConnection($"Data Source={fixture.Db.DatabaseFilePath}");
        await connection.OpenAsync();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE Notes SET ModificationDateTime = @modified WHERE NoteNumber >= @from;";
        cmd.Parameters.AddWithValue("@modified", DateTime.Now.AddMonths(-months));
        cmd.Parameters.AddWithValue("@from", fromNumber);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<string> CallToolAsync(SemanticIndexFixture fixture)
    {
        var tool = new KNoteAiTools(fixture.Service, new NoHost()).GetTools().OfType<AIFunction>().Single(t => t.Name == "check_repository_hygiene");
        var result = await tool.InvokeAsync(new AIFunctionArguments());
        return result is System.Text.Json.JsonElement json ? json.GetString()! : result?.ToString()!;
    }

    private static async Task<Guid> SimilarTypeAsync(SemanticIndexFixture fixture)
    {
        var res = await fixture.Service.Repository.TraceNoteTypes.AddAsync(new TraceNoteTypeDto { TraceNoteTypeId = Guid.NewGuid(), Name = KntConst.SimilarTraceNoteType });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity.TraceNoteTypeId;
    }

    private static async Task RelateAsync(SemanticIndexFixture fixture, NoteDto from, NoteDto to, Guid? typeId, double weight) =>
        Assert.IsTrue((await fixture.Service.Repository.TraceNotes.AddAsync(new TraceNoteDto
        {
            TraceNoteId = Guid.NewGuid(), FromId = from.NoteId, ToId = to.NoteId, TraceNoteTypeId = typeId, Weight = weight
        })).IsValid);

    private static (int, int)[] Pairs(HygieneReportDto report) => report.Duplicates.Select(d => (d.Note.NoteNumber, d.OtherNote.NoteNumber)).ToArray();

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Duplicates_AreTheVerySimilarLongNotes_AndLeaveWhenDismissedOrRelated(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var similar = await SimilarTypeAsync(fixture);
        var one = await fixture.AddNoteAsync("Cirrus", Long);
        var copy = await fixture.AddNoteAsync("Cirrus copy", Long);
        var other = await fixture.AddNoteAsync("Cirrus again", Long);
        var less = await fixture.AddNoteAsync("Graphics chips", Long);
        var cover = await fixture.AddNoteAsync("Cover 1", "![cover](a.jpg)");
        var cover2 = await fixture.AddNoteAsync("Cover 2", "![cover](b.jpg)");
        var summaryType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.SummaryTag })).Entity;
        var summary = await fixture.AddNoteAsync("Summary", Long, noteTypeId: summaryType.NoteTypeId);
        await RelateAsync(fixture, copy, one, similar, 1);
        await RelateAsync(fixture, one, other, similar, 0.96);
        await RelateAsync(fixture, one, less, similar, 0.9);
        await RelateAsync(fixture, cover, cover2, similar, 1);
        await RelateAsync(fixture, one, summary, similar, 1);

        var report = await ReportAsync(fixture);
        CollectionAssert.AreEqual(new[] { (one.NoteNumber, copy.NoteNumber), (one.NoteNumber, other.NoteNumber) }, Pairs(report));
        Assert.AreEqual(2, report.DuplicatesCount);
        Assert.IsFalse(report.SuggestionsOn);

        // L12: «Dismiss» takes the pair out; also a relation of a person, as similar as 1 for the query.
        Assert.IsTrue((await fixture.Service.Relations.DismissAsync(new RelationPairDto { NoteId = one.NoteId, OtherNoteId = copy.NoteId })).IsValid);
        CollectionAssert.AreEqual(new[] { (one.NoteNumber, other.NoteNumber) }, Pairs(await ReportAsync(fixture)));
        await RelateAsync(fixture, other, one, null, 0);
        Assert.AreEqual(0, (await ReportAsync(fixture)).DuplicatesCount);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ForgottenNotes_AreShort_OldAndWithNothingElse(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var empty = await fixture.AddNoteAsync("Only a title");
        // Its stored text is longer than the short notes, but what is read of it is not.
        var html = await fixture.AddNoteAsync("Html", "<p style=\"" + new string('x', 400) + "\">Call the shop</p>", contentType: "html");
        await fixture.AddNoteAsync("Long", Long);
        var withTask = await fixture.AddNoteAsync("With a task", "Buy it");
        Assert.IsTrue((await fixture.Service.Notes.SaveNoteTaskAsync(new NoteTaskDto
        {
            NoteTaskId = Guid.NewGuid(), NoteId = withTask.NoteId, UserId = fixture.UserId, Description = "Buy it"
        }, true)).IsValid);
        var withFile = await fixture.AddNoteAsync("With a file", "A book");
        Assert.IsTrue((await fixture.Service.Repository.Notes.AddResourceAsync(new ResourceDto
        {
            ResourceId = Guid.NewGuid(), NoteId = withFile.NoteId, Name = $"{Guid.NewGuid()}_a.pdf", Description = "a.pdf", ContentInDB = true,
            ContentArrayBytes = [1], FileType = "application/pdf", Container = "KntResources"
        })).IsValid);
        var withAlarm = await fixture.AddNoteAsync("Renew the insurance", "In March");
        var alarmOver = await fixture.AddNoteAsync("An old alarm", "It rang");
        foreach (var (note, on) in new[] { (withAlarm, true), (alarmOver, false) })
            Assert.IsTrue((await fixture.Service.Repository.Notes.AddMessageAsync(new KMessageDto
            {
                KMessageId = Guid.NewGuid(), NoteId = note.NoteId, UserId = fixture.UserId, NotificationType = EnumNotificationType.AppInfo,
                AlarmType = EnumAlarmType.Standard, AlarmActivated = on, AlarmDateTime = DateTime.Now.AddYears(1), Comment = "x"
            })).IsValid);

        await AgeNotesAsync(fixture, 7, empty.NoteNumber);
        var report = await ReportAsync(fixture);

        CollectionAssert.AreEquivalent(new[] { empty.NoteNumber, html.NoteNumber, alarmOver.NoteNumber }, report.ForgottenNotes.Select(n => n.NoteNumber).ToArray());
        Assert.AreEqual(3, report.ForgottenNotesCount);
        Assert.IsTrue(report.ForgottenNotes.All(n => n.FolderPath == report.ForgottenNotes[0].FolderPath && !string.IsNullOrEmpty(n.FolderPath)));
        var two = (await fixture.Service.Notes.GetHygieneReportAsync(2)).Entity;
        Assert.AreEqual((2, 3), (two.ForgottenNotes.Count, two.ForgottenNotesCount), "as many as asked for, and how many there are");
        await AgeNotesAsync(fixture, 5, empty.NoteNumber);
        Assert.AreEqual(0, (await ReportAsync(fixture)).ForgottenNotesCount, "touched in the last six months");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Folders_WithNothingOrOneNote_NeverKNotes(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        async Task<FolderDto> FolderAsync(string name, Guid parentId) => (await fixture.Service.Folders.SaveAsync(new FolderDto { Name = name, ParentId = parentId })).Entity;
        var before = (await fixture.Service.Folders.GetAllAsync()).Entity.Select(f => f.FolderId).ToHashSet();
        var parent = await FolderAsync("Magazines", fixture.HomeId);
        var empty = await FolderAsync("QL World", parent.FolderId);
        var one = await FolderAsync("QL Magazine", parent.FolderId);
        var two = await FolderAsync("Books", parent.FolderId);
        var atlas = (await fixture.Service.Folders.GetAllAsync()).Entity.FirstOrDefault(f => f.Name == KntConst.AtlasFolderName)?.FolderId
            ?? (await FolderAsync(KntConst.AtlasFolderName, fixture.HomeId)).FolderId;
        await FolderAsync("Inside KNote Atlas", atlas);
        var withSystem = await FolderAsync("With one of the system", parent.FolderId);
        var withSummary = await FolderAsync("With a summary", parent.FolderId);
        var systemType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.SearchEvaluationTag })).Entity;
        var summaryType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.SummaryTag })).Entity;
        await fixture.AddNoteAsync("Evaluation", Long, withSystem.FolderId, systemType.NoteTypeId);
        var summary = await fixture.AddNoteAsync("Summary", Long, withSummary.FolderId, summaryType.NoteTypeId);
        var alone = await fixture.AddNoteAsync("Alone", Long, one.FolderId);
        await fixture.AddNoteAsync("Book 1", Long, two.FolderId);
        await fixture.AddNoteAsync("Book 2", Long, two.FolderId);

        var report = await ReportAsync(fixture);

        // Besides the ones a new repository comes with.
        var found = report.Folders.Where(f => !before.Contains(f.FolderId)).ToList();
        CollectionAssert.AreEqual(new[] { empty.FolderId, one.FolderId, withSummary.FolderId, withSystem.FolderId }, found.Select(f => f.FolderId).ToArray());
        Assert.AreEqual(report.FoldersCount, report.Folders.Count);
        Assert.IsNull(found[0].Note);
        Assert.AreEqual((await fixture.Service.Folders.GetPathAsync(empty.FolderId)).Entity, found[0].Path);
        Assert.AreEqual(alone.NoteNumber, found[1].Note.NoteNumber);
        Assert.AreEqual(summary.NoteNumber, found[2].Note.NoteNumber);
        Assert.IsNull(found[3].Note, "one of the system is never shown");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task MissingFiles_AreTheOnesNotInTheFolder_NeverTheOnesInTheDatabase(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var root = Path.Combine(Path.GetTempPath(), $"knote-hygiene-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "Files", "2025"));
        try
        {
            var repositoryRef = fixture.Service.Repository.RepositoryRef;
            repositoryRef.ResourcesContainerRootPath = root;
            async Task<string> AddAsync(Guid noteId, string name, string container, bool inDatabase = false)
            {
                var stored = $"{Guid.NewGuid()}_{name}";
                var res = await fixture.Service.Repository.Notes.AddResourceAsync(new ResourceDto
                {
                    ResourceId = Guid.NewGuid(), NoteId = noteId, Name = stored, Description = name, ContentInDB = inDatabase,
                    ContentArrayBytes = inDatabase ? [1] : null, FileType = "application/pdf", Container = container
                });
                Assert.IsTrue(res.IsValid, res.ErrorMessage);
                return stored;
            }
            var note = await fixture.AddNoteAsync("Magazines", Long);
            var summaryType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.SummaryTag })).Entity;
            var summary = await fixture.AddNoteAsync("Summary", Long, noteTypeId: summaryType.NoteTypeId);
            var systemType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.SearchEvaluationTag })).Entity;
            var system = await fixture.AddNoteAsync("Evaluation", Long, noteTypeId: systemType.NoteTypeId);
            var there = await AddAsync(note.NoteId, "El diseño de la máquina, presentación… (original).pdf", "Files/2025");
            await File.WriteAllBytesAsync(Path.Combine(root, "Files", "2025", there), [1]);
            await AddAsync(note.NoteId, "lost.pdf", @"Files\2025");
            await AddAsync(note.NoteId, "database.pdf", "Files/2025", inDatabase: true);
            await AddAsync(summary.NoteId, "other folder.pdf", "Files/2020");
            await AddAsync(system.NoteId, "system.pdf", "Files/2025");

            var report = await ReportAsync(fixture);
            Assert.IsTrue(report.FilesChecked);
            CollectionAssert.AreEqual(new[] { ("lost.pdf", note.NoteNumber), ("other folder.pdf", summary.NoteNumber) },
                report.MissingFiles.Select(f => (f.Name, f.Note.NoteNumber)).ToArray());
            Assert.AreEqual(2, report.MissingFilesCount);
            Assert.AreEqual(3, report.FilesCount);
            var text = await CallToolAsync(fixture);
            StringAssert.Contains(text, HygieneRules.MissingFilesTitle(2, 2));
            StringAssert.Contains(text, "\"File\":\"lost.pdf\"");

            // Without the folder nothing is said to be lost: a disk not connected, another path in this computer.
            repositoryRef.ResourcesContainerRootPath = Path.Combine(root, "not here");
            report = await ReportAsync(fixture);
            Assert.IsFalse(report.FilesChecked);
            Assert.AreEqual(0, report.MissingFilesCount);
            StringAssert.Contains(await CallToolAsync(fixture), HygieneRules.FilesWarning(false, 0, 3));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public async Task TheTool_GivesTheGroups_AndSaysWhatIsMissing()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();

        // The folders a new repository comes with, filled.
        foreach (var almostEmpty in (await ReportAsync(fixture)).Folders)
            for (var i = 0; i < 2; i++)
                await fixture.AddNoteAsync($"Note {i}", Long, almostEmpty.FolderId);

        var nothing = await CallToolAsync(fixture);
        StringAssert.StartsWith(nothing, HygieneRules.NothingToTidy);
        StringAssert.Contains(nothing, "«Suggested relations»");
        Assert.IsFalse(nothing.Contains(HygieneRules.Guidance));

        var one = await fixture.AddNoteAsync("Cirrus", Long);
        var copy = await fixture.AddNoteAsync("Cirrus copy", Long);
        await RelateAsync(fixture, one, copy, await SimilarTypeAsync(fixture), 0.99);
        var folder = (await fixture.Service.Folders.SaveAsync(new FolderDto { Name = "Empty one", ParentId = fixture.HomeId })).Entity;
        var text = await CallToolAsync(fixture);

        StringAssert.Contains(text, "Possible duplicates: 1 pair");
        StringAssert.Contains(text, $"\"NoteNumber\":{one.NoteNumber}");
        StringAssert.Contains(text, $"\"NoteNumber\":{copy.NoteNumber}");
        StringAssert.Contains(text, folder.Name);
        Assert.IsFalse(text.Contains("Short forgotten notes"), "an empty group is not given");
        StringAssert.Contains(text, HygieneRules.Guidance);
    }

    [TestMethod]
    public async Task OnlyStaff_WithTheAuthorizationOn()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        Assert.IsTrue((await fixture.Service.Repository.Users.AddAsync(new UserDto
        {
            UserId = Guid.NewGuid(), UserName = "guest", EMail = "guest@knote.tests", FullName = "Guest", RoleDefinition = "Guest"
        })).IsValid);
        fixture.Service.UserIdentityName = "guest";
        fixture.Service.EnforceAuthorization = true;

        Assert.IsTrue((await fixture.Service.Notes.GetHygieneReportAsync()).NotAuthorized);
    }
}
