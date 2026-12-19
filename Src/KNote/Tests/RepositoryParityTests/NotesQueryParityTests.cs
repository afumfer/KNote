using System.Linq;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Tests.Helpers;

namespace KNote.Tests.RepositoryParityTests;

/// <summary>
/// Behavioral parity: the same query is run against a repository built for ONE ORM at a time
/// (each against its own freshly provisioned database), and the SAME precise assertions are
/// checked - the assertions themselves are the contract both Dapper's hand-written SQL and EF's
/// LINQ translation must satisfy identically. See CrudRoundTripParityTests for the complementary
/// cross-ORM read/write technique.
///
/// This targets NotesController.Filter/Search/HomeNotes specifically because they are the
/// highest-risk area for silent drift: Dapper builds SQL by hand (Repository.Dapper/
/// KntNoteRepository.cs, GetWhereFilterNotesInfoDto/GetFilterPrivateAsync) while EF translates
/// LINQ (Repository.EntityFramework/KntNoteRepository.cs, GetFilterPrivateAsync) - two independent
/// implementations of the same pagination/ordering/matching contract.
/// </summary>
[TestClass]
public class NotesQueryParityTests
{
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task HomeNotes_ReturnsSeededHomeFolderNotes_OrderedByPriorityThenTopic(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var res = await repo.Notes.HomeNotesAsync();

        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        // ModelBuilderExtensions.Seed() seeds exactly 2 notes in the Home folder: priority 90
        // ("... documentation") and priority 100 ("Wellcome to KNote").
        Assert.AreEqual(2, res.Entity.Count);
        Assert.IsTrue(res.Entity[0].Priority < res.Entity[1].Priority);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_ByDates_IncludesTheFirstAndTheLastDay(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var folder = (await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Dates" })).Entity;

        async Task AddAsync(string topic, DateTime created, DateTime modified)
        {
            var res = await repo.Notes.AddAsync(new NoteDto
            {
                NoteId = Guid.NewGuid(), Topic = topic, FolderId = folder.FolderId, CreationDateTime = created, ModificationDateTime = modified
            });
            Assert.IsTrue(res.IsValid, res.ErrorMessage);

            // Adding a note sets its dates to now in Dapper.
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db.DatabaseFilePath}");
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Notes SET CreationDateTime = @created, ModificationDateTime = @modified WHERE Topic = @topic;";
            cmd.Parameters.AddWithValue("@created", created);
            cmd.Parameters.AddWithValue("@modified", modified);
            cmd.Parameters.AddWithValue("@topic", topic);
            Assert.AreEqual(1, cmd.ExecuteNonQuery());
        }

        await AddAsync("before", new DateTime(2026, 1, 1), new DateTime(2026, 8, 31, 23, 59, 59));
        await AddAsync("first", new DateTime(2026, 2, 1), new DateTime(2026, 9, 1, 0, 0, 0));
        await AddAsync("last", new DateTime(2026, 3, 1), new DateTime(2026, 9, 30, 23, 59, 59));
        await AddAsync("after", new DateTime(2026, 3, 2), new DateTime(2026, 10, 1, 0, 0, 0));

        async Task<string> TopicsAsync(NotesFilterDto filter)
        {
            filter.FolderId = folder.FolderId;
            filter.OrderColumn = "Topic";
            var res = await repo.Notes.GetFilterMinimalAsync(filter);
            Assert.IsTrue(res.IsValid, res.ErrorMessage);
            return string.Join(" ", res.Entity.Select(n => n.Topic));
        }

        // The time of the dates given does not count: the days are whole.
        Assert.AreEqual("first last", await TopicsAsync(new NotesFilterDto
        {
            ModifiedFrom = new DateTime(2026, 9, 1, 12, 0, 0), ModifiedTo = new DateTime(2026, 9, 30, 1, 0, 0)
        }));
        Assert.AreEqual("after first last", await TopicsAsync(new NotesFilterDto { ModifiedFrom = new DateTime(2026, 9, 1) }));
        Assert.AreEqual("before first last", await TopicsAsync(new NotesFilterDto { ModifiedTo = new DateTime(2026, 9, 30) }));
        Assert.AreEqual("first last", await TopicsAsync(new NotesFilterDto { CreatedFrom = new DateTime(2026, 2, 1), CreatedTo = new DateTime(2026, 3, 1) }));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_ExcludeNoteTypeIds_LeavesThemOutButNotTheNotesWithoutAType(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var folder = (await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Types" })).Entity;
        var type = (await repo.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = "Left out" })).Entity;

        foreach (var (topic, noteTypeId) in new[] { ("typed", (Guid?)type.NoteTypeId), ("plain", null) })
            Assert.IsTrue((await repo.Notes.AddAsync(new NoteDto
            {
                NoteId = Guid.NewGuid(), Topic = topic, FolderId = folder.FolderId, NoteTypeId = noteTypeId,
                CreationDateTime = DateTime.Now, ModificationDateTime = DateTime.Now
            })).IsValid);

        var res = await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto
        {
            FolderId = folder.FolderId, ExcludeNoteTypeIds = new List<Guid> { type.NoteTypeId }
        });

        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "plain" }, res.Entity.Select(n => n.Topic).ToList());
        Assert.AreEqual(1, res.TotalCount);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_MatchesTopicCaseInsensitively(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Filter Parity Folder" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);

        string uniqueTopic = $"PARITY_FILTER_{Guid.NewGuid():N}";
        var noteRes = await repo.Notes.AddAsync(new NoteDto
        {
            NoteId = Guid.NewGuid(),
            Topic = uniqueTopic,
            FolderId = folderRes.Entity.FolderId,
            CreationDateTime = DateTime.Now,
            ModificationDateTime = DateTime.Now
        });
        Assert.IsTrue(noteRes.IsValid, noteRes.ErrorMessage);

        // Both Dapper (SQL LIKE, case-insensitive by default under Sqlite) and EF
        // (.ToLower().Contains(...)) are expected to match regardless of case.
        var filter = new NotesFilterDto { Topic = uniqueTopic.ToLowerInvariant(), PageIdentifier = new PageIdentifier() };
        var filterRes = await repo.Notes.GetFilterMinimalAsync(filter);

        Assert.IsTrue(filterRes.IsValid, filterRes.ErrorMessage);
        Assert.IsTrue(filterRes.Entity.Any(n => n.NoteId == noteRes.Entity.NoteId));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_RespectsPageSize(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Pagination Parity Folder" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);

        string sharedTag = $"PARITY_PAGE_{Guid.NewGuid():N}";
        for (int i = 0; i < 3; i++)
        {
            var addRes = await repo.Notes.AddAsync(new NoteDto
            {
                NoteId = Guid.NewGuid(),
                Topic = $"{sharedTag}_{i}",
                FolderId = folderRes.Entity.FolderId,
                CreationDateTime = DateTime.Now,
                ModificationDateTime = DateTime.Now
            });
            Assert.IsTrue(addRes.IsValid, addRes.ErrorMessage);
        }

        var filter = new NotesFilterDto { Topic = sharedTag, PageIdentifier = new PageIdentifier { PageNumber = 1, PageSize = 2 } };
        var filterRes = await repo.Notes.GetFilterMinimalAsync(filter);

        Assert.IsTrue(filterRes.IsValid, filterRes.ErrorMessage);
        Assert.AreEqual(2, filterRes.Entity.Count);
        Assert.AreEqual(3, filterRes.TotalCount);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_MatchesTopicIgnoringAccents(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Accent Filter Parity Folder" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);

        string uniqueToken = $"PARITYACCENT{Guid.NewGuid():N}";
        var noteRes = await repo.Notes.AddAsync(new NoteDto
        {
            NoteId = Guid.NewGuid(),
            Topic = $"José {uniqueToken}",
            FolderId = folderRes.Entity.FolderId,
            CreationDateTime = DateTime.Now,
            ModificationDateTime = DateTime.Now
        });
        Assert.IsTrue(noteRes.IsValid, noteRes.ErrorMessage);

        // Search without the accent must still match "José" - accent-insensitive search
        // (SQLite: overridden "like" function; SQL Server: COLLATE ..._AI in production).
        var filter = new NotesFilterDto { Topic = $"jose {uniqueToken}", PageIdentifier = new PageIdentifier() };
        var filterRes = await repo.Notes.GetFilterMinimalAsync(filter);

        Assert.IsTrue(filterRes.IsValid, filterRes.ErrorMessage);
        Assert.IsTrue(filterRes.Entity.Any(n => n.NoteId == noteRes.Entity.NoteId));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetSearchMinimalAsync_FindsNoteByTopicTokenIgnoringAccents(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Accent Search Parity Folder" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);

        string uniqueToken = $"PARITYSEARCHACCENT{Guid.NewGuid():N}";
        var noteRes = await repo.Notes.AddAsync(new NoteDto
        {
            NoteId = Guid.NewGuid(),
            Topic = $"Café {uniqueToken}",
            FolderId = folderRes.Entity.FolderId,
            CreationDateTime = DateTime.Now,
            ModificationDateTime = DateTime.Now
        });
        Assert.IsTrue(noteRes.IsValid, noteRes.ErrorMessage);

        var searchRes = await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto { TextSearch = $"cafe {uniqueToken}" });

        Assert.IsTrue(searchRes.IsValid, searchRes.ErrorMessage);
        Assert.IsTrue(searchRes.Entity.Any(n => n.NoteId == noteRes.Entity.NoteId));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetSearchMinimalAsync_FindsNoteByTopicToken(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Search Parity Folder" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);

        string uniqueToken = $"PARITYSEARCH{Guid.NewGuid():N}";
        var noteRes = await repo.Notes.AddAsync(new NoteDto
        {
            NoteId = Guid.NewGuid(),
            Topic = $"Note about {uniqueToken}",
            FolderId = folderRes.Entity.FolderId,
            CreationDateTime = DateTime.Now,
            ModificationDateTime = DateTime.Now
        });
        Assert.IsTrue(noteRes.IsValid, noteRes.ErrorMessage);

        var searchRes = await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto { TextSearch = uniqueToken });

        Assert.IsTrue(searchRes.IsValid, searchRes.ErrorMessage);
        Assert.IsTrue(searchRes.Entity.Any(n => n.NoteId == noteRes.Entity.NoteId));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_TaskUserId_MatchesOnlyNotesWithATaskOfThatUser(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        // Seeded users (ModelBuilderExtensions.Seed()).
        var userA = (await repo.Users.GetByUserNameAsync("adminKNote")).Entity;
        var userB = (await repo.Users.GetByUserNameAsync("user1")).Entity;
        Assert.IsNotNull(userA);
        Assert.IsNotNull(userB);

        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Task User Parity Folder" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);
        var folderId = folderRes.Entity.FolderId;

        var noteOfA = await AddNoteAsync(repo, folderId, "Note with a task of A");
        var noteOfB = await AddNoteAsync(repo, folderId, "Note with a task of B");
        var noteOfBoth = await AddNoteAsync(repo, folderId, "Note with tasks of A and B");
        await AddNoteAsync(repo, folderId, "Note without tasks");
        await AddTaskAsync(repo, noteOfA, userA.UserId);
        await AddTaskAsync(repo, noteOfB, userB.UserId);
        await AddTaskAsync(repo, noteOfBoth, userA.UserId);
        await AddTaskAsync(repo, noteOfBoth, userB.UserId);

        var filterRes = await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto { FolderId = folderId, TaskUserId = userA.UserId });

        Assert.IsTrue(filterRes.IsValid, filterRes.ErrorMessage);
        CollectionAssert.AreEquivalent(new[] { noteOfA, noteOfBoth }, filterRes.Entity.Select(n => n.NoteId).ToList());
        Assert.AreEqual(2, filterRes.TotalCount);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetSearchMinimalAsync_ExcludeNoteTypeIds_LeavesOutOnlyThoseTypes(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var excludedType = await repo.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = $"Excluded {Guid.NewGuid():N}" });
        var alsoExcludedType = await repo.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = $"Also excluded {Guid.NewGuid():N}" });
        var otherType = await repo.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = $"Other {Guid.NewGuid():N}" });
        Assert.IsTrue(excludedType.IsValid, excludedType.ErrorMessage);
        Assert.IsTrue(alsoExcludedType.IsValid, alsoExcludedType.ErrorMessage);
        Assert.IsTrue(otherType.IsValid, otherType.ErrorMessage);
        var excludedTypeIds = new List<Guid> { excludedType.Entity.NoteTypeId, alsoExcludedType.Entity.NoteTypeId };

        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Exclude Type Parity Folder" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);
        var folderId = folderRes.Entity.FolderId;

        string uniqueToken = $"PARITYEXCLUDE{Guid.NewGuid():N}";
        var excluded = await AddNoteAsync(repo, folderId, $"{uniqueToken} excluded", excludedType.Entity.NoteTypeId);
        await AddNoteAsync(repo, folderId, $"{uniqueToken} also excluded", alsoExcludedType.Entity.NoteTypeId);
        var ofOtherType = await AddNoteAsync(repo, folderId, $"{uniqueToken} other type", otherType.Entity.NoteTypeId);
        var withoutType = await AddNoteAsync(repo, folderId, $"{uniqueToken} without type");

        var searchRes = await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto
        {
            TextSearch = uniqueToken,
            ExcludeNoteTypeIds = excludedTypeIds
        });

        Assert.IsTrue(searchRes.IsValid, searchRes.ErrorMessage);
        CollectionAssert.AreEquivalent(new[] { ofOtherType, withoutType }, searchRes.Entity.Select(n => n.NoteId).ToList());

        // Also when looking a note up by its number.
        var excludedNumber = (await repo.Notes.GetAsync(excluded)).Entity.NoteNumber;
        var byNumberRes = await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto
        {
            TextSearch = $"#{excludedNumber}",
            ExcludeNoteTypeIds = excludedTypeIds
        });
        Assert.IsTrue(byNumberRes.IsValid, byNumberRes.ErrorMessage);
        Assert.AreEqual(0, byNumberRes.Entity.Count);
    }

    // OrderColumn/OrderAscending: every sortable column, both directions, gives the same order as sorting the
    // notes here, with the note number breaking ties (ascending). The seeded values make each order different
    // from the query's default one, so falling back to the default order is caught too.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_OrdersByEverySortableColumn(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var (folderId, notes) = await SeedOrderingNotesAsync(repo);

        foreach (var column in NoteOrderCriteria.SortableColumns)
        {
            foreach (var ascending in new[] { true, false })
            {
                var res = await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto { FolderId = folderId, OrderColumn = column, OrderAscending = ascending });

                Assert.IsTrue(res.IsValid, res.ErrorMessage);
                CollectionAssert.AreEqual(ExpectedOrder(notes, column, ascending), res.Entity.Select(n => n.NoteId).ToList(),
                    $"{column} {(ascending ? "ASC" : "DESC")}");
            }
        }
    }

    // The Web loads the list page by page while it is scrolled: consecutive pages in an order with ties must
    // neither repeat nor skip notes.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_OrderedPagesDontOverlap(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var (folderId, notes) = await SeedOrderingNotesAsync(repo);

        var pages = new List<Guid>();
        for (int page = 1; page <= notes.Count; page++)
        {
            var res = await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto
            {
                FolderId = folderId,
                OrderColumn = "Priority",
                OrderAscending = false,
                PageIdentifier = new PageIdentifier { PageNumber = page, PageSize = 1 }
            });
            Assert.IsTrue(res.IsValid, res.ErrorMessage);
            pages.AddRange(res.Entity.Select(n => n.NoteId));
        }

        CollectionAssert.AreEqual(ExpectedOrder(notes, "Priority", false), pages);
    }

    // Only a known column name gets into the query (Dapper writes it into the SQL): anything else keeps the
    // default order.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_UnknownOrderColumn_KeepsDefaultOrder(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var (folderId, _) = await SeedOrderingNotesAsync(repo);

        var defaultRes = await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto { FolderId = folderId });
        var unknownRes = await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto { FolderId = folderId, OrderColumn = "Topic; DROP TABLE Notes" });

        Assert.IsTrue(unknownRes.IsValid, unknownRes.ErrorMessage);
        CollectionAssert.AreEqual(defaultRes.Entity.Select(n => n.NoteId).ToList(), unknownRes.Entity.Select(n => n.NoteId).ToList());
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetSearchMinimalAsync_OrdersByRequestedColumn(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var (_, notes) = await SeedOrderingNotesAsync(repo);

        var res = await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto { TextSearch = OrderingMarker, OrderColumn = "Topic", OrderAscending = false });

        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        CollectionAssert.AreEqual(ExpectedOrder(notes, "Topic", false), res.Entity.Select(n => n.NoteId).ToList());
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetSearchMinimalAsync_WithoutOrder_OrdersByTopic(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var (_, notes) = await SeedOrderingNotesAsync(repo);

        var res = await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto { TextSearch = OrderingMarker });

        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        CollectionAssert.AreEqual(ExpectedOrder(notes, "Topic", true), res.Entity.Select(n => n.NoteId).ToList());
    }

    private const string OrderingMarker = "ORDERPARITY";

    // Four notes (note numbers in this order) whose values sort differently for every column, with a tie in
    // Priority. Values are upper case ASCII, so ordinal order is also the database's. Returns them as stored.
    private static async Task<(Guid FolderId, List<NoteMinimalDto> Notes)> SeedOrderingNotesAsync(KNote.Repository.IKntRepository repo)
    {
        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Ordering Parity Folder" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);
        var folderId = folderRes.Entity.FolderId;

        var seed = new[]
        {
            (Topic: "B", Tags: "C_TAG", InternalTags: "A_ITAG", Priority: 2, CreationDays: 2),
            (Topic: "D", Tags: "A_TAG", InternalTags: "D_ITAG", Priority: 1, CreationDays: 0),
            (Topic: "A", Tags: "D_TAG", InternalTags: "B_ITAG", Priority: 2, CreationDays: 3),
            (Topic: "C", Tags: "B_TAG", InternalTags: "C_ITAG", Priority: 3, CreationDays: 1)
        };

        var added = new List<NoteDto>();
        foreach (var s in seed)
        {
            var addRes = await repo.Notes.AddAsync(new NoteDto
            {
                NoteId = Guid.NewGuid(),
                Topic = $"{s.Topic}_{OrderingMarker}",
                Tags = s.Tags,
                InternalTags = s.InternalTags,
                Priority = s.Priority,
                FolderId = folderId,
                CreationDateTime = DateTime.Now,
                ModificationDateTime = DateTime.Now
            });
            Assert.IsTrue(addRes.IsValid, addRes.ErrorMessage);
            added.Add(addRes.Entity);
        }

        // The repositories set the dates when adding: the creation date is set afterwards, and the order of
        // these updates gives the modification dates (3, 0, 2, 1).
        var baseDate = DateTime.Now.AddDays(-10);
        foreach (var i in new[] { 3, 0, 2, 1 })
        {
            await Task.Delay(20);
            var note = (await repo.Notes.GetAsync(added[i].NoteId)).Entity;
            note.CreationDateTime = baseDate.AddDays(seed[i].CreationDays);
            note.ModificationDateTime = DateTime.Now;
            var updateRes = await repo.Notes.UpdateAsync(note);
            Assert.IsTrue(updateRes.IsValid, updateRes.ErrorMessage);
        }

        var stored = await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto { FolderId = folderId });
        Assert.IsTrue(stored.IsValid, stored.ErrorMessage);
        Assert.AreEqual(seed.Length, stored.Entity.Count);
        return (folderId, stored.Entity);
    }

    private static List<Guid> ExpectedOrder(List<NoteMinimalDto> notes, string column, bool ascending)
    {
        var property = typeof(NoteMinimalDto).GetProperty(column)!;
        var comparer = Comparer<object?>.Create((a, b) =>
            a is string sa && b is string sb ? string.CompareOrdinal(sa, sb) : Comparer<object?>.Default.Compare(a, b));
        var ordered = ascending
            ? notes.OrderBy(n => property.GetValue(n), comparer)
            : notes.OrderByDescending(n => property.GetValue(n), comparer);
        return ordered.ThenBy(n => n.NoteNumber).Select(n => n.NoteId).ToList();
    }

    // KNote Atlas, stage 4 (D18, 4.6a): «Search in resources» finds a note by the description of a resource or by the text read of a
    // document (accent-insensitive), only with the option; a "!word" leaves out the notes whose resources have it; the resources of
    // the notes of the excluded types (the system ones) are not looked at, but those notes are still found by their topic.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetSearchMinimalAsync_SearchInResources(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var folderId = (await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Resources search" })).Entity.FolderId;
        var systemType = (await repo.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = $"System {Guid.NewGuid():N}" })).Entity.NoteTypeId;
        var marker = $"RESSEARCH{Guid.NewGuid():N}"[..20];

        var byDescription = await AddNoteAsync(repo, folderId, $"{marker} photo");
        await AddResourceAsync(repo, byDescription, "photo.png", "La abuela Cármen en la playa.", null);
        var byText = await AddNoteAsync(repo, folderId, $"{marker} manual");
        await AddResourceAsync(repo, byText, "manual.pdf", "manual.pdf", "Page one.\fERROR 0x80070005 in the second page.");
        var plain = await AddNoteAsync(repo, folderId, $"{marker} plain");
        var system = await AddNoteAsync(repo, folderId, $"{marker} session", systemType);
        await AddResourceAsync(repo, system, "attachment.png", "carmen and 0x80070005", null);

        async Task<List<Guid>> SearchAsync(string text, bool inResources) =>
            (await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto
            {
                TextSearch = $"{marker} {text}".Trim(), SearchInResources = inResources, ResourcesExcludedNoteTypeIds = [systemType]
            })).Entity.Select(n => n.NoteId).ToList();

        CollectionAssert.AreEquivalent(new[] { byDescription }, await SearchAsync("carmen", true), "the description, without accents");
        CollectionAssert.AreEquivalent(new[] { byText }, await SearchAsync("0x80070005", true), "the text read; not the system note's");
        Assert.AreEqual(0, (await SearchAsync("carmen", false)).Count, "without the option");
        CollectionAssert.AreEquivalent(new[] { byText, plain, system }, await SearchAsync("!carmen", true));
        CollectionAssert.AreEquivalent(new[] { byDescription, byText, plain, system }, await SearchAsync("!carmen", false));
        CollectionAssert.AreEquivalent(new[] { system }, await SearchAsync("session", true), "by its topic, as always");
    }

    // 4.6a: the description only with its option; the token "***" that also turned it on is gone (a word as any other).
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetSearchMinimalAsync_TheDescription_OnlyWithItsOption(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var folderId = (await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Description search" })).Entity.FolderId;
        var marker = $"DESCONLY{Guid.NewGuid():N}"[..20];
        var noteId = await AddNoteAsync(repo, folderId, "A note");
        var note = (await repo.Notes.GetAsync(noteId)).Entity;
        note.Description = $"It says {marker}.";
        Assert.IsTrue((await repo.Notes.UpdateAsync(note)).IsValid);

        async Task<int> CountAsync(string text, bool inDescription) =>
            (await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto { TextSearch = text, SearchInDescription = inDescription })).Entity.Count;

        Assert.AreEqual(1, await CountAsync(marker, true));
        Assert.AreEqual(0, await CountAsync(marker, false));
        Assert.AreEqual(0, await CountAsync($"*** {marker}", false), "*** doesn't turn it on");
    }

    // A "!word" leaves out only the notes that have it: one without tags or description is found (in SQL Server "NULL NOT LIKE" is
    // not true, and the Dapper repository left it out).
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetSearchMinimalAsync_ExcludedWord_FindsTheNotesWithoutTagsOrDescription(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var folderId = (await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Excluded word" })).Entity.FolderId;
        var marker = $"EXCLUDED{Guid.NewGuid():N}"[..20];

        async Task<Guid> AddAsync(string topic, string? tags, string? description)
        {
            var noteId = await AddNoteAsync(repo, folderId, $"{marker} {topic}");
            var note = (await repo.Notes.GetAsync(noteId)).Entity;
            note.Tags = tags;
            note.Description = description;
            Assert.IsTrue((await repo.Notes.UpdateAsync(note)).IsValid);
            return noteId;
        }

        var empty = await AddAsync("empty", null, null);
        var other = await AddAsync("other", "blue", "Nothing here.");
        var inTopic = await AddAsync("secret", null, null);
        var inTags = await AddAsync("tags", "secret", null);
        var inDescription = await AddAsync("description", null, "It is a secret.");

        async Task<List<Guid>> SearchAsync(bool inDescriptionToo) =>
            (await repo.Notes.GetSearchMinimalAsync(new NotesSearchDto { TextSearch = $"{marker} !secret", SearchInDescription = inDescriptionToo }))
                .Entity.Select(n => n.NoteId).ToList();

        CollectionAssert.AreEquivalent(new[] { empty, other, inDescription }, await SearchAsync(false));
        CollectionAssert.AreEquivalent(new[] { empty, other }, await SearchAsync(true));
    }

    // 4.6a: the filter's Description, also in the note's tasks and resources, if chosen.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetFilterMinimalAsync_DescriptionAlsoInTasksAndResources(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var folderId = (await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Filter description" })).Entity.FolderId;
        var marker = $"FILTERDESC{Guid.NewGuid():N}"[..20];

        var inNote = await AddNoteAsync(repo, folderId, "In the note");
        var note = (await repo.Notes.GetAsync(inNote)).Entity;
        note.Description = $"It says {marker}.";
        Assert.IsTrue((await repo.Notes.UpdateAsync(note)).IsValid);
        var inTask = await AddNoteAsync(repo, folderId, "In a task");
        var task = await repo.Notes.AddNoteTaskAsync(new NoteTaskDto
        {
            NoteTaskId = Guid.NewGuid(), NoteId = inTask, UserId = (await repo.Users.GetByUserNameAsync("user1")).Entity.UserId, Description = $"Do {marker}", Tags = "", Priority = 1,
            CreationDateTime = DateTime.Now, ModificationDateTime = DateTime.Now
        });
        Assert.IsTrue(task.IsValid, task.ErrorMessage);
        var inResource = await AddNoteAsync(repo, folderId, "In a resource");
        await AddResourceAsync(repo, inResource, "doc.pdf", "doc.pdf", $"The text of {marker}.");

        async Task<List<Guid>> FilterAsync(bool inTasks, bool inResources) =>
            (await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto
            {
                FolderId = folderId, Description = marker, SearchInNoteTasks = inTasks, SearchInResources = inResources
            })).Entity.Select(n => n.NoteId).ToList();

        CollectionAssert.AreEquivalent(new[] { inNote }, await FilterAsync(false, false));
        CollectionAssert.AreEquivalent(new[] { inNote, inTask }, await FilterAsync(true, false));
        CollectionAssert.AreEquivalent(new[] { inNote, inResource }, await FilterAsync(false, true));
        CollectionAssert.AreEquivalent(new[] { inNote, inTask, inResource }, await FilterAsync(true, true));
    }

    private static async Task AddResourceAsync(KNote.Repository.IKntRepository repo, Guid noteId, string name, string description, string? text)
    {
        var resource = await repo.Notes.AddResourceAsync(new ResourceDto
        {
            ResourceId = Guid.NewGuid(), NoteId = noteId, Name = $"{Guid.NewGuid()}_{name}", Description = description, ContentInDB = true,
            ContentArrayBytes = [1], FileType = name.EndsWith(".pdf") ? "application/pdf" : "image/png", Container = "KntResources"
        });
        Assert.IsTrue(resource.IsValid, resource.ErrorMessage);
        if (text != null)
        {
            var saved = await repo.Notes.SaveResourceTextAsync(resource.Entity.ResourceId, text, EnumExtractedState.Complete, resource.Entity.Name);
            Assert.IsTrue(saved.IsValid && saved.Entity, saved.ErrorMessage);
        }
    }

    private static async Task<Guid> AddNoteAsync(KNote.Repository.IKntRepository repo, Guid folderId, string topic, Guid? noteTypeId = null)
    {
        var noteRes = await repo.Notes.AddAsync(new NoteDto
        {
            NoteId = Guid.NewGuid(),
            Topic = topic,
            FolderId = folderId,
            NoteTypeId = noteTypeId,
            CreationDateTime = DateTime.Now,
            ModificationDateTime = DateTime.Now
        });
        Assert.IsTrue(noteRes.IsValid, noteRes.ErrorMessage);
        return noteRes.Entity.NoteId;
    }

    private static async Task AddTaskAsync(KNote.Repository.IKntRepository repo, Guid noteId, Guid userId)
    {
        var taskRes = await repo.Notes.AddNoteTaskAsync(new NoteTaskDto
        {
            NoteTaskId = Guid.NewGuid(),
            NoteId = noteId,
            UserId = userId,
            Description = "Parity task",
            Tags = ""
        });
        Assert.IsTrue(taskRes.IsValid, taskRes.ErrorMessage);
    }
}
