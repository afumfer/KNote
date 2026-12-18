using KNote.Model.Dto;
using KNote.Repository;
using KNote.Tests.Helpers;

namespace KNote.Tests.RepositoryParityTests;

/// <summary>GetForgottenNoteIdsAsync (KNote Atlas, stage 6, L11), the same with both ORMs: written with one and read with the other.</summary>
[TestClass]
public class ForgottenNotesParityTests
{
    [TestMethod]
    [DataRow("Dapper", "EntityFramework")]
    [DataRow("EntityFramework", "Dapper")]
    [DataRow("Dapper", "Dapper")]
    [DataRow("EntityFramework", "EntityFramework")]
    public async Task TheNotes_NotModifiedSince_WithAShorterText(string writerOrm, string readerOrm)
    {
        using var db = new RepositoryTestDatabase();
        using var writer = db.CreateRepository(writerOrm);
        using var reader = db.CreateRepository(readerOrm);
        var folder = await writer.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = "Forgotten" });
        Assert.IsTrue(folder.IsValid, folder.ErrorMessage);
        async Task<Guid> AddAsync(string? description)
        {
            var note = await writer.Notes.AddAsync(new NoteDto { NoteId = Guid.NewGuid(), Topic = "Note", FolderId = folder.Entity.FolderId, Description = description });
            Assert.IsTrue(note.IsValid, note.ErrorMessage);
            return note.Entity.NoteId;
        }
        var nothing = await AddAsync(null);
        var shorter = await AddAsync("123456789");
        var longer = await AddAsync("1234567890");

        var later = (await reader.Notes.GetForgottenNoteIdsAsync(DateTime.Now.AddDays(1), 10)).Entity;
        var before = (await reader.Notes.GetForgottenNoteIdsAsync(DateTime.Now.AddDays(-1), 10)).Entity;

        CollectionAssert.IsSubsetOf(new[] { nothing, shorter }, later);
        CollectionAssert.DoesNotContain(later, longer);
        Assert.IsFalse(before.Contains(nothing) || before.Contains(shorter));
    }
}
