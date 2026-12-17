using KNote.Model;
using KNote.Model.Dto;
using KNote.Repository;
using KNote.Tests.Helpers;

namespace KNote.Tests.RepositoryParityTests;

/// <summary>
/// The filter of notes by an attribute (NotesFilterDto.AttributesFilter): a Tags Value attribute ("A, B") is found by any one of its
/// values (the first, one in the middle, the last) and by the whole value; another type only by the whole value. The same with both
/// ORMs (Dapper writes the SQL by hand, EF translates LINQ).
/// </summary>
[TestClass]
public class NoteAttributeFilterParityTests
{
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ATagsValue_IsFoundByOneOfItsValues_AnotherTypeOnlyByTheWholeValue(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);
        var folder = await repo.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), FolderNumber = 0, Name = $"Classes {Guid.NewGuid():N}" });
        Assert.IsTrue(folder.IsValid, folder.ErrorMessage);
        var folderId = folder.Entity.FolderId;
        var classes = await AddAttributeAsync(repo, "Classes", EnumKAttributeDataType.TagsValue);
        var text = await AddAttributeAsync(repo, "Text", EnumKAttributeDataType.String);
        await AddNoteAsync(repo, folderId, "one", (classes, "Computers"));
        await AddNoteAsync(repo, folderId, "three", (classes, "Manufacturers, Computers, Software houses"));
        await AddNoteAsync(repo, folderId, "last", (classes, "People, Computers"));
        await AddNoteAsync(repo, folderId, "similar", (classes, "Home computers, Computers games"));
        await AddNoteAsync(repo, folderId, "other", (classes, "People"));
        await AddNoteAsync(repo, folderId, "text", (text, "Manufacturers, Computers"));

        async Task<string> TopicsAsync(Guid attribute, string value)
        {
            var res = await repo.Notes.GetFilterMinimalAsync(new NotesFilterDto
            {
                FolderId = folderId, AttributesFilter = new List<AtrFilterDto> { new() { AtrId = attribute, Value = value } }
            });
            Assert.IsTrue(res.IsValid, res.ErrorMessage);
            return string.Join(" ", res.Entity.Select(n => n.Topic).OrderBy(t => t));
        }

        Assert.AreEqual("last one three", await TopicsAsync(classes, "Computers"));
        Assert.AreEqual("last", await TopicsAsync(classes, "People, Computers"), "the whole value");
        Assert.AreEqual("last other", await TopicsAsync(classes, "People"));
        Assert.AreEqual("three", await TopicsAsync(classes, "Software houses"));
        Assert.AreEqual("", await TopicsAsync(classes, "Computer"), "a part of a value is not a value");
        Assert.AreEqual("", await TopicsAsync(text, "Computers"), "not a Tags Value: only the whole value");
        Assert.AreEqual("text", await TopicsAsync(text, "Manufacturers, Computers"));
    }

    private static async Task<Guid> AddAttributeAsync(IKntRepository repository, string name, EnumKAttributeDataType type)
    {
        var attribute = await repository.KAttributes.AddAsync(new KAttributeDto
        {
            KAttributeId = Guid.NewGuid(), Name = $"{name} {Guid.NewGuid():N}", KAttributeDataType = type
        });
        Assert.IsTrue(attribute.IsValid, attribute.ErrorMessage);
        return attribute.Entity.KAttributeId;
    }

    private static async Task AddNoteAsync(IKntRepository repository, Guid folderId, string topic, (Guid Attribute, string Value) value)
    {
        var noteId = Guid.NewGuid();
        var note = await repository.Notes.AddAsync(new NoteDto
        {
            NoteId = noteId, Topic = topic, FolderId = folderId, CreationDateTime = DateTime.Now, ModificationDateTime = DateTime.Now,
            KAttributesDto = new List<NoteKAttributeDto>
            {
                new() { NoteKAttributeId = Guid.NewGuid(), NoteId = noteId, KAttributeId = value.Attribute, Value = value.Value }
            }
        });
        Assert.IsTrue(note.IsValid, note.ErrorMessage);
    }
}
