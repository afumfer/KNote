using System.Globalization;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Repository;
using KNote.Tests.Helpers;

namespace KNote.Tests.RepositoryParityTests;

/// <summary>
/// What the detection of candidates reads (KNote Atlas, stage 5, K10, K11): GetNoteTextsAsync and GetLinkedPairsAsync, the same with both
/// ORMs, written with one and read with the other.
/// </summary>
[TestClass]
public class KnowledgeCandidatesParityTests
{
    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task TheTexts_OfTheNotesAsked_ThatExist(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);
        var folderId = await AddFolderAsync(writer);
        var one = await AddNoteAsync(writer, folderId, "One", "<p>text</p>", "html");
        var two = await AddNoteAsync(writer, folderId, "Two", null, null);
        await AddNoteAsync(writer, folderId, "Not asked", "x", null);

        var texts = (await reader.Notes.GetNoteTextsAsync([one, two, one, Guid.NewGuid()])).Entity;

        Assert.HasCount(2, texts);
        var first = texts.Single(t => t.NoteId == one);
        Assert.AreEqual(("One", "<p>text</p>", "html"), (first.Topic, first.Description, first.ContentType));
        Assert.AreEqual("Two", texts.Single(t => t.NoteId == two).Topic);
        Assert.IsEmpty((await reader.Notes.GetNoteTextsAsync([])).Entity);
        // More ids than the parameters of a query.
        Assert.HasCount(1, (await reader.Notes.GetNoteTextsAsync(Enumerable.Range(0, 2500).Select(_ => Guid.NewGuid()).Append(one).ToList())).Entity);
    }

    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    public async Task ThePairs_TheSimilarOnes_AndTheOnesOfThePeople(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);
        var folderId = await AddFolderAsync(writer);
        var notes = new List<Guid>();
        for (var i = 0; i < 6; i++)
            notes.Add(await AddNoteAsync(writer, folderId, $"Note {i}", "", null));
        var similar = await AddTypeAsync(writer, "@Similar");
        var derived = await AddTypeAsync(writer, "@DerivedFrom");
        var ofPeople = await AddTypeAsync(writer, "@IncludeCode");

        async Task RelateAsync(int from, int to, Guid? typeId, double weight)
        {
            var res = await writer.TraceNotes.AddAsync(new TraceNoteDto
            {
                TraceNoteId = Guid.NewGuid(), FromId = notes[from], ToId = notes[to], TraceNoteTypeId = typeId, Weight = weight
            });
            Assert.IsTrue(res.IsValid, res.ErrorMessage);
        }
        string[] Pairs(Result<List<NotePairDto>> res) => res.Entity
            .Select(p => $"{notes.IndexOf(p.FromId)}-{notes.IndexOf(p.ToId)} {p.Weight.ToString("0.00", CultureInfo.InvariantCulture)}")
            .Order(StringComparer.Ordinal).ToArray();

        await RelateAsync(0, 1, similar, 0.75);
        await RelateAsync(0, 2, similar, 0.74);
        await RelateAsync(0, 3, derived, 1);
        await RelateAsync(0, 4, ofPeople, 0);
        await RelateAsync(5, 0, null, 0);

        CollectionAssert.AreEqual(new[] { "0-1 0.75", "0-4 1.00", "5-0 1.00" },
            Pairs(await reader.TraceNotes.GetLinkedPairsAsync(similar, 0.75, [similar, derived])));
        CollectionAssert.AreEqual(new[] { "0-4 1.00", "5-0 1.00" }, Pairs(await reader.TraceNotes.GetLinkedPairsAsync(null, 0.75, [similar, derived])));
    }

    private static async Task<Guid> AddTypeAsync(IKntRepository repository, string name)
    {
        var res = await repository.TraceNoteTypes.AddAsync(new TraceNoteTypeDto { TraceNoteTypeId = Guid.NewGuid(), Name = name });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity.TraceNoteTypeId;
    }

    private static async Task<Guid> AddFolderAsync(IKntRepository repository)
    {
        var res = await repository.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = $"Candidates {Guid.NewGuid():N}" });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity.FolderId;
    }

    private static async Task<Guid> AddNoteAsync(IKntRepository repository, Guid folderId, string topic, string? description, string? contentType)
    {
        var noteId = Guid.NewGuid();
        var note = await repository.Notes.AddAsync(new NoteDto { NoteId = noteId, Topic = topic, FolderId = folderId, Description = description, ContentType = contentType });
        Assert.IsTrue(note.IsValid, note.ErrorMessage);
        return noteId;
    }
}
