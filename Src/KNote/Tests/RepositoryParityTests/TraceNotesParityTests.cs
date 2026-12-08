using KNote.Model.Dto;
using KNote.Repository;
using KNote.Tests.Helpers;
using Microsoft.Data.Sqlite;

namespace KNote.Tests.RepositoryParityTests;

/// <summary>
/// IKntTraceNoteRepository (Fase 1 of the TraceNotes feature): CRUD round-trip across ORMs
/// (CrudRoundTripParityTests-style) plus behavioral parity for the two directional queries
/// (NotesQueryParityTests-style) - GetAllByFromIdAsync/GetAllByToIdAsync map directly to the
/// two ClientWin lists agreed in Fase 0 (decision 4): "From" list in the UI = incoming
/// relations (ToId == the note being edited, so GetAllByToIdAsync), "To" list = outgoing
/// relations (FromId == the note being edited, so GetAllByFromIdAsync).
/// </summary>
[TestClass]
public class TraceNotesParityTests
{
    private static async Task<Guid> AddNoteAsync(IKntRepository repo, string topic)
    {
        var folderRes = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = $"TraceNote parity folder {Guid.NewGuid():N}" });
        Assert.IsTrue(folderRes.IsValid, folderRes.ErrorMessage);

        var noteId = Guid.NewGuid();
        var noteRes = await repo.Notes.AddAsync(new NoteDto
        {
            NoteId = noteId,
            Topic = topic,
            FolderId = folderRes.Entity.FolderId,
            CreationDateTime = DateTime.Now,
            ModificationDateTime = DateTime.Now
        });
        Assert.IsTrue(noteRes.IsValid, noteRes.ErrorMessage);

        return noteId;
    }

    // Inserted directly via SQL, bypassing IKntTraceNoteTypeRepository (covered separately in
    // CrudRoundTripParityTests), just to have a type id to reference from a TraceNoteDto here.
    //
    // The id parameter is passed as a Guid, not a pre-formatted string: Microsoft.Data.Sqlite gives
    // a raw Guid parameter a different physical storage than an explicit ToString(), and Dapper's/
    // EF's own Guid writes (via KntTraceNoteRepository) go through the same raw-Guid path - passing
    // a string here instead would store this row's id in a format the ORMs' own FK writes then never
    // match, which is exactly the mismatch that broke this test before this comment was added.
    private static void InsertTraceNoteTypeDirectly(RepositoryTestDatabase db, Guid id, string name)
    {
        using var connection = new SqliteConnection($"Data Source={db.DatabaseFilePath}");
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "INSERT INTO TraceNoteTypes (TraceNoteTypeId, Name) VALUES (@id, @name);";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.ExecuteNonQuery();
    }

    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task TraceNote_WrittenByOneOrm_IsReadableByTheOther(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);

        var fromId = await AddNoteAsync(writer, "Parity From Note");
        var toId = await AddNoteAsync(writer, "Parity To Note");

        var traceNoteId = Guid.NewGuid();
        var traceNote = new TraceNoteDto { TraceNoteId = traceNoteId, FromId = fromId, ToId = toId, Order = 3, Weight = 1.5, TraceNoteTypeId = null };

        var addRes = await writer.TraceNotes.AddAsync(traceNote);
        Assert.IsTrue(addRes.IsValid, addRes.ErrorMessage);
        Assert.AreEqual(traceNoteId, addRes.Entity.TraceNoteId);

        var getRes = await reader.TraceNotes.GetAsync(traceNoteId);
        Assert.IsTrue(getRes.IsValid, getRes.ErrorMessage);
        Assert.AreEqual(fromId, getRes.Entity.FromId);
        Assert.AreEqual(toId, getRes.Entity.ToId);
        Assert.AreEqual(3, getRes.Entity.Order);
        Assert.AreEqual(1.5, getRes.Entity.Weight);
        Assert.IsNull(getRes.Entity.TraceNoteTypeId);
    }

    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task TraceNote_UpdatedByOneOrm_IsVisibleToTheOther(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);

        var fromId = await AddNoteAsync(writer, "Parity From Note");
        var toId = await AddNoteAsync(writer, "Parity To Note");

        var typeId = Guid.NewGuid();
        InsertTraceNoteTypeDirectly(db, typeId, $"Parity type {typeId:N}");

        var traceNoteId = Guid.NewGuid();
        var addRes = await writer.TraceNotes.AddAsync(new TraceNoteDto { TraceNoteId = traceNoteId, FromId = fromId, ToId = toId, Order = 0, Weight = 1.0, TraceNoteTypeId = null });
        Assert.IsTrue(addRes.IsValid, addRes.ErrorMessage);

        var updated = addRes.Entity;
        updated.Order = 7;
        updated.Weight = 2.5;
        updated.TraceNoteTypeId = typeId;
        var updateRes = await writer.TraceNotes.UpdateAsync(updated);
        Assert.IsTrue(updateRes.IsValid, updateRes.ErrorMessage);

        var getRes = await reader.TraceNotes.GetAsync(traceNoteId);
        Assert.IsTrue(getRes.IsValid, getRes.ErrorMessage);
        Assert.AreEqual(7, getRes.Entity.Order);
        Assert.AreEqual(2.5, getRes.Entity.Weight);
        Assert.AreEqual(typeId, getRes.Entity.TraceNoteTypeId);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetAllByFromIdAndByToId_SplitRelationsAsAgreedInFase0(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var noteA = await AddNoteAsync(repo, "Note A");
        var noteB = await AddNoteAsync(repo, "Note B");
        var noteC = await AddNoteAsync(repo, "Note C");

        // A -> B (outgoing from A's point of view, incoming from B's), C -> A (incoming to A).
        var aToB = await repo.TraceNotes.AddAsync(new TraceNoteDto { TraceNoteId = Guid.NewGuid(), FromId = noteA, ToId = noteB, Order = 0, Weight = 1.0 });
        Assert.IsTrue(aToB.IsValid, aToB.ErrorMessage);
        var cToA = await repo.TraceNotes.AddAsync(new TraceNoteDto { TraceNoteId = Guid.NewGuid(), FromId = noteC, ToId = noteA, Order = 0, Weight = 1.0 });
        Assert.IsTrue(cToA.IsValid, cToA.ErrorMessage);

        var outgoingFromA = await repo.TraceNotes.GetAllByFromIdAsync(noteA); // "To" list in the ClientWin tab
        Assert.IsTrue(outgoingFromA.IsValid, outgoingFromA.ErrorMessage);
        Assert.HasCount(1, outgoingFromA.Entity);
        Assert.AreEqual(noteB, outgoingFromA.Entity[0].ToId);

        var incomingToA = await repo.TraceNotes.GetAllByToIdAsync(noteA); // "From" list in the ClientWin tab
        Assert.IsTrue(incomingToA.IsValid, incomingToA.ErrorMessage);
        Assert.HasCount(1, incomingToA.Entity);
        Assert.AreEqual(noteC, incomingToA.Entity[0].FromId);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task DeleteAsync_RemovesTheTraceNote(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        var fromId = await AddNoteAsync(repo, "Parity From Note");
        var toId = await AddNoteAsync(repo, "Parity To Note");

        var addRes = await repo.TraceNotes.AddAsync(new TraceNoteDto { TraceNoteId = Guid.NewGuid(), FromId = fromId, ToId = toId, Order = 0, Weight = 1.0 });
        Assert.IsTrue(addRes.IsValid, addRes.ErrorMessage);

        var deleteRes = await repo.TraceNotes.DeleteAsync(addRes.Entity.TraceNoteId);
        Assert.IsTrue(deleteRes.IsValid, deleteRes.ErrorMessage);

        var getRes = await repo.TraceNotes.GetAsync(addRes.Entity.TraceNoteId);
        Assert.IsFalse(getRes.IsValid);
    }

    // KNote Atlas, stage 3b (B2, B7): the relations of KNote out of the readings of always, replaced by type and deleted with their note.

    private static async Task<Guid> AddTraceNoteAsync(IKntRepository repo, Guid fromId, Guid toId, Guid? typeId, int order = 1, double weight = 1)
    {
        var res = await repo.TraceNotes.AddAsync(new TraceNoteDto { TraceNoteId = Guid.NewGuid(), FromId = fromId, ToId = toId, Order = order, Weight = weight, TraceNoteTypeId = typeId });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity.TraceNoteId;
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Readings_WithExcludedTypes_LeaveOutOnlyThoseTypes(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var suggested = Guid.NewGuid();
        var people = Guid.NewGuid();
        InsertTraceNoteTypeDirectly(db, suggested, "@Similar");
        InsertTraceNoteTypeDirectly(db, people, "Depends on");

        var a = await AddNoteAsync(repo, "A");
        var b = await AddNoteAsync(repo, "B");
        var c = await AddNoteAsync(repo, "C");
        var d = await AddNoteAsync(repo, "D");
        await AddTraceNoteAsync(repo, a, b, null);
        await AddTraceNoteAsync(repo, a, c, suggested);
        await AddTraceNoteAsync(repo, a, d, people);
        await AddTraceNoteAsync(repo, c, a, suggested);
        await AddTraceNoteAsync(repo, d, a, null);

        var outgoing = (await repo.TraceNotes.GetAllByFromIdAsync(a, new[] { suggested })).Entity;
        var incoming = (await repo.TraceNotes.GetAllByToIdAsync(a, new[] { suggested })).Entity;
        var all = (await repo.TraceNotes.GetAllByFromIdAsync(a, Array.Empty<Guid>())).Entity;

        CollectionAssert.AreEquivalent(new[] { b, d }, outgoing.Select(t => t.ToId).ToArray());
        CollectionAssert.AreEquivalent(new[] { d }, incoming.Select(t => t.FromId).ToArray());
        Assert.HasCount(3, all);
    }

    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task ReplaceSuggested_ReplacesThatTypeOfTheNoteOnly_AndSkipsNotesThatDoNotExist(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);
        var similar = Guid.NewGuid();
        var mentions = Guid.NewGuid();
        InsertTraceNoteTypeDirectly(db, similar, "@Similar");
        InsertTraceNoteTypeDirectly(db, mentions, "@Mentions");

        var a = await AddNoteAsync(writer, "A");
        var b = await AddNoteAsync(writer, "B");
        var c = await AddNoteAsync(writer, "C");
        var d = await AddNoteAsync(writer, "D");
        await AddTraceNoteAsync(writer, a, b, similar);
        await AddTraceNoteAsync(writer, a, b, mentions);
        await AddTraceNoteAsync(writer, b, a, similar);
        await AddTraceNoteAsync(writer, a, c, null);
        // Read before (EF keeps them tracked in its context): the replacement is what is read after.
        Assert.HasCount(3, (await writer.TraceNotes.GetAllByFromIdAsync(a)).Entity);

        var res = await writer.TraceNotes.ReplaceSuggestedAsync(a, similar, new List<TraceNoteDto>
        {
            new() { ToId = c, Order = 1, Weight = 0.912 },
            new() { ToId = d, Order = 2, Weight = 0.7 },
            new() { ToId = Guid.NewGuid(), Order = 3, Weight = 0.65 },
            new() { ToId = a, Order = 4, Weight = 1 }
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);

        foreach (var repo in new[] { writer, reader })
        {
            var outgoing = (await repo.TraceNotes.GetAllByFromIdAsync(a)).Entity;
            var similarOut = outgoing.Where(t => t.TraceNoteTypeId == similar).OrderBy(t => t.Order).ToList();
            CollectionAssert.AreEqual(new[] { c, d }, similarOut.Select(t => t.ToId).ToArray());
            Assert.AreEqual(0.912, similarOut[0].Weight, 1e-9);
            Assert.AreEqual(2, similarOut[1].Order);
            Assert.AreEqual(1, outgoing.Count(t => t.TraceNoteTypeId == mentions));
            Assert.AreEqual(1, outgoing.Count(t => t.TraceNoteTypeId == null));
            Assert.AreEqual(1, (await repo.TraceNotes.GetAllByFromIdAsync(b)).Entity.Count(t => t.TraceNoteTypeId == similar));
        }

        var cleared = await writer.TraceNotes.ReplaceSuggestedAsync(a, similar, new List<TraceNoteDto>());
        Assert.IsTrue(cleared.IsValid, cleared.ErrorMessage);
        Assert.AreEqual(0, (await reader.TraceNotes.GetAllByFromIdAsync(a)).Entity.Count(t => t.TraceNoteTypeId == similar));
    }

    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task DeleteAllOfType_DeletesEveryRelationOfThatType(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);
        var similar = Guid.NewGuid();
        InsertTraceNoteTypeDirectly(db, similar, "@Similar");

        var a = await AddNoteAsync(writer, "A");
        var b = await AddNoteAsync(writer, "B");
        await AddTraceNoteAsync(writer, a, b, similar);
        await AddTraceNoteAsync(writer, b, a, similar);
        await AddTraceNoteAsync(writer, a, b, null);
        Assert.HasCount(2, (await writer.TraceNotes.GetAllByFromIdAsync(a)).Entity);

        var res = await writer.TraceNotes.DeleteAllOfTypeAsync(similar);

        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        Assert.AreEqual(2, res.Entity);
        foreach (var repo in new[] { writer, reader })
        {
            Assert.HasCount(1, (await repo.TraceNotes.GetAllByFromIdAsync(a)).Entity);
            Assert.IsEmpty((await repo.TraceNotes.GetAllByFromIdAsync(b)).Entity);
        }
    }

    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task DeletingANote_WithTypesOfKNote_DeletesItsRelationsOfThoseTypesInBothWays(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);
        var similar = Guid.NewGuid();
        var mentions = Guid.NewGuid();
        InsertTraceNoteTypeDirectly(db, similar, "@Similar");
        InsertTraceNoteTypeDirectly(db, mentions, "@Mentions");

        var a = await AddNoteAsync(writer, "A");
        var b = await AddNoteAsync(writer, "B");
        var c = await AddNoteAsync(writer, "C");
        await AddTraceNoteAsync(writer, a, b, similar);
        await AddTraceNoteAsync(writer, c, a, mentions);
        await AddTraceNoteAsync(writer, b, c, similar);
        Assert.HasCount(1, (await writer.TraceNotes.GetAllByToIdAsync(a)).Entity);

        var res = await writer.Notes.DeleteAsync(a, null, new[] { similar, mentions });

        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        Assert.IsNull((await reader.Notes.GetAsync(a)).Entity);
        Assert.IsEmpty((await reader.TraceNotes.GetAllByFromIdAsync(c)).Entity);
        Assert.HasCount(1, (await reader.TraceNotes.GetAllByFromIdAsync(b)).Entity);
    }

    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task GetSuggested_GivesBothDirections_Resolved_WithoutThePairsWithAnotherRelation(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);
        var mentions = Guid.NewGuid();
        var similar = Guid.NewGuid();
        var dismissed = Guid.NewGuid();
        InsertTraceNoteTypeDirectly(db, mentions, "@Mentions");
        InsertTraceNoteTypeDirectly(db, similar, "@Similar");
        InsertTraceNoteTypeDirectly(db, dismissed, "@Dismissed");

        var me = await AddNoteAsync(writer, "Me");
        var a = await AddNoteAsync(writer, "A");
        var b = await AddNoteAsync(writer, "B");
        var related = await AddNoteAsync(writer, "Related");
        var gone = await AddNoteAsync(writer, "Dismissed");
        await AddTraceNoteAsync(writer, me, a, mentions, order: 1, weight: 2);
        await AddTraceNoteAsync(writer, b, me, mentions);
        await AddTraceNoteAsync(writer, me, b, similar, order: 1, weight: 0.8);
        await AddTraceNoteAsync(writer, me, related, similar);
        await AddTraceNoteAsync(writer, related, me, null);
        await AddTraceNoteAsync(writer, gone, me, similar);
        await AddTraceNoteAsync(writer, me, gone, dismissed);

        var res = await reader.TraceNotes.GetSuggestedAsync(me, new[] { mentions, similar });

        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        var rows = res.Entity.OrderBy(r => r.TraceNoteTypeName).ThenBy(r => r.OtherNoteNumber)
            .Select(r => (r.FromId, r.ToId, r.TraceNoteTypeName, r.Order, r.Weight, r.OtherNoteId, r.OtherNoteTopic)).ToArray();
        var aNumber = (await reader.Notes.GetAsync(a)).Entity.NoteNumber;
        CollectionAssert.AreEqual(new[]
        {
            (me, a, "@Mentions", 1, 2.0, a, "A"),
            (b, me, "@Mentions", 1, 1.0, b, "B"),
            (me, b, "@Similar", 1, 0.8, b, "B")
        }, rows);
        Assert.AreEqual(aNumber, res.Entity.Single(r => r.OtherNoteId == a).OtherNoteNumber);
        var writerRows = (await writer.TraceNotes.GetSuggestedAsync(me, new[] { mentions, similar })).Entity;
        Assert.HasCount(3, writerRows, "the same with the other ORM");
        Assert.IsEmpty((await reader.TraceNotes.GetSuggestedAsync(me, Array.Empty<Guid>())).Entity);
    }

    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task AddReplacing_ReplacesThoseTypesBetweenThePairInBothWays_Only_WithItsHistory(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);
        var mentions = Guid.NewGuid();
        var similar = Guid.NewGuid();
        var person = Guid.NewGuid();
        InsertTraceNoteTypeDirectly(db, mentions, "@Mentions");
        InsertTraceNoteTypeDirectly(db, similar, "@Similar");
        InsertTraceNoteTypeDirectly(db, person, "Same repair");

        var me = await AddNoteAsync(writer, "Me");
        var a = await AddNoteAsync(writer, "A");
        var b = await AddNoteAsync(writer, "B");
        await AddTraceNoteAsync(writer, me, a, mentions);
        await AddTraceNoteAsync(writer, a, me, similar);
        await AddTraceNoteAsync(writer, me, b, mentions);
        var relation = new TraceNoteDto { TraceNoteId = Guid.NewGuid(), FromId = a, ToId = me, Weight = 1, TraceNoteTypeId = person };
        var row = new KLogDto
        {
            KLogId = Guid.NewGuid(), EntityName = "Note", EntityId = me, EntityTitle = "#1 Me", RegistryDateTime = DateTime.Now,
            LastDateTime = DateTime.Now, UserName = "test", RegistryMessage = "Related to #2 A"
        };

        var res = await writer.TraceNotes.AddReplacingAsync(relation, new[] { mentions, similar }, new[] { new KLogWriteDto { Row = row } });

        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        var between = (await reader.TraceNotes.GetAllByFromIdAsync(a)).Entity.Concat((await reader.TraceNotes.GetAllByToIdAsync(a)).Entity).ToList();
        Assert.AreEqual(relation.TraceNoteId, between.Single().TraceNoteId);
        Assert.AreEqual(mentions, (await reader.TraceNotes.GetAllByFromIdAsync(me)).Entity.Single().TraceNoteTypeId, "the pair with B, untouched");
        Assert.AreEqual("Related to #2 A", (await reader.History.GetLastAsync("Note", me)).Entity.RegistryMessage);
    }
}
