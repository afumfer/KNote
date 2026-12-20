using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// IKntSavedFilterService: the filters of the notes of each user, kept as system notes. With authorization enforced (as ClientWin) and a
/// Staff user; and the searches and filters of the notes, which leave those notes out.
/// </summary>
[TestClass]
public class SavedFiltersServiceTests
{
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task GetAll_WithoutAnyFilter_CreatesNothing(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "staff1");

        var filters = await service.SavedFilters.GetAllAsync();

        Assert.IsTrue(filters.IsValid, filters.ErrorMessage);
        Assert.IsEmpty(filters.Entity);
        Assert.IsFalse((await service.NoteTypes.GetAllAsync()).Entity.Any(t => t.Name == KntConst.SavedFilterTag));
        Assert.IsFalse((await service.Folders.GetAllAsync()).Entity.Any(f => f.Name == KntConst.SavedFiltersFolderName));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Save_ANewOne_IsANoteOfTheSystemWithATaskOfItsUser(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "staff1");
        var folderId = await FolderAsync(service, "Invoices");

        var saved = await service.SavedFilters.SaveAsync(New("  Pending   invoices ", new NotesFilterDto
        {
            Topic = "invoice", FolderId = folderId, IncludeChildFolders = true, ModifiedFrom = new DateTime(2026, 1, 2), MeaningText = "money"
        }));

        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        Assert.AreEqual("Pending invoices", saved.Entity.Name);
        var note = (await service.Notes.GetExtendedAsync(saved.Entity.NoteId)).Entity;
        Assert.AreEqual("Pending invoices", note.Topic);
        Assert.AreEqual(KntConst.SavedFilterTag, note.NoteTypeDto.Name);
        Assert.AreEqual(KntConst.SavedFiltersFolderName, note.FolderDto.Name);
        Assert.AreEqual((await service.GetCurrentUserAsync()).UserId, note.Tasks.Single().UserId);
        StringAssert.Contains(note.Description, "\"folderName\": \"Invoices\"");

        var read = (await service.SavedFilters.GetAllAsync()).Entity.Single();
        Assert.AreEqual(saved.Entity.NoteId, read.NoteId);
        Assert.AreEqual("Invoices", read.FolderName);
        Assert.AreEqual(folderId, read.Filter.FolderId);
        Assert.IsTrue(read.Filter.IncludeChildFolders);
        Assert.AreEqual(new DateTime(2026, 1, 2), read.Filter.ModifiedFrom);
        Assert.AreEqual("money", read.Filter.MeaningText);
        Assert.IsFalse(SavedNotesFilterRules.IsChanged(read, saved.Entity.Filter));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Save_AnExistingOne_ChangesItsCriteria_AndWithoutThem_OnlyItsName(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "staff1");
        var id = (await service.SavedFilters.SaveAsync(New("One", new NotesFilterDto { Topic = "a" }))).Entity.NoteId;

        var changed = await service.SavedFilters.SaveAsync(new SavedNotesFilterDto { NoteId = id, Name = "One", Filter = new NotesFilterDto { Topic = "b", Tags = "t" } });
        var renamed = await service.SavedFilters.SaveAsync(new SavedNotesFilterDto { NoteId = id, Name = "ONE again" });

        Assert.IsTrue(changed.IsValid, changed.ErrorMessage);
        Assert.AreEqual("b", changed.Entity.Filter.Topic);
        Assert.IsTrue(renamed.IsValid, renamed.ErrorMessage);
        var read = (await service.SavedFilters.GetAllAsync()).Entity.Single();
        Assert.AreEqual("ONE again", read.Name);
        Assert.AreEqual("b", read.Filter.Topic);
        Assert.AreEqual("t", read.Filter.Tags);
        Assert.HasCount(1, (await service.Notes.GetNoteTasksAsync(id)).Entity);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Save_TheNameIsUniqueForItsUser_AndRequired(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "staff1");
        using var other = await ServiceAsync(db, orm, "staff2");
        await service.SavedFilters.SaveAsync(New("Mine", new NotesFilterDto()));
        var second = (await service.SavedFilters.SaveAsync(New("Second", new NotesFilterDto()))).Entity.NoteId;

        var repeated = await service.SavedFilters.SaveAsync(New("mine", new NotesFilterDto()));
        var renamed = await service.SavedFilters.SaveAsync(new SavedNotesFilterDto { NoteId = second, Name = "MINE" });
        var ofOther = await other.SavedFilters.SaveAsync(New("Mine", new NotesFilterDto()));
        var without = await service.SavedFilters.SaveAsync(New(" ", new NotesFilterDto()));
        var nothing = await service.SavedFilters.SaveAsync(New("Nothing", null));

        Assert.AreEqual(SavedNotesFilterRules.NameInUse("mine"), repeated.ErrorMessage.Trim());
        Assert.AreEqual(SavedNotesFilterRules.NameInUse("MINE"), renamed.ErrorMessage.Trim());
        Assert.IsTrue(ofOther.IsValid, ofOther.ErrorMessage);
        StringAssert.Contains(without.ErrorMessage, SavedNotesFilterRules.NameRequired);
        Assert.IsFalse(nothing.IsValid);
        CollectionAssert.AreEqual(new[] { "Mine", "Second" }, (await service.SavedFilters.GetAllAsync()).Entity.Select(f => f.Name).ToArray());
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task EachUser_HasOnlyTheirs(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "staff1");
        using var other = await ServiceAsync(db, orm, "staff2");
        var id = (await service.SavedFilters.SaveAsync(New("Mine", new NotesFilterDto { Topic = "a" }))).Entity.NoteId;

        var list = await other.SavedFilters.GetAllAsync();
        var save = await other.SavedFilters.SaveAsync(new SavedNotesFilterDto { NoteId = id, Name = "Stolen", Filter = new NotesFilterDto() });
        var delete = await other.SavedFilters.DeleteAsync(id);

        Assert.IsEmpty(list.Entity);
        Assert.AreEqual(SavedNotesFilterRules.NotFound, save.ErrorMessage.Trim());
        Assert.IsTrue(delete.IsValid, "Not there for this user: nothing to delete.");
        Assert.AreEqual("Mine", (await service.SavedFilters.GetAllAsync()).Entity.Single().Name);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task Delete_TheNoteAndItsTask_OutOfTheHistory(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "staff1");
        var id = (await service.SavedFilters.SaveAsync(New("Mine", new NotesFilterDto { Topic = "a" }))).Entity.NoteId;

        var first = await service.SavedFilters.DeleteAsync(id);
        var again = await service.SavedFilters.DeleteAsync(id);

        Assert.IsTrue(first.IsValid, first.ErrorMessage);
        Assert.IsTrue(again.IsValid, again.ErrorMessage);
        Assert.IsEmpty((await service.SavedFilters.GetAllAsync()).Entity);
        Assert.IsEmpty((await service.Notes.GetNoteTasksAsync(id)).Entity);
        Assert.IsFalse((await service.History.GetDeletedNotesAsync()).Entity.Any(n => n.Topic == "Mine"));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task AFolderDeletedMeanwhile_IsTold_AndANoteAPersonBroke_IsLeftOut(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "staff1");
        var folderId = await FolderAsync(service, "Invoices");
        await service.SavedFilters.SaveAsync(New("With folder", new NotesFilterDto { Topic = "a", FolderId = folderId }));
        var broken = (await service.SavedFilters.SaveAsync(New("Broken", new NotesFilterDto { Topic = "b" }))).Entity.NoteId;
        Assert.IsTrue((await service.Repository.Folders.DeleteAsync(folderId)).IsValid);
        var note = (await service.Notes.GetAsync(broken)).Entity;
        note.Description = "not a filter";
        Assert.IsTrue((await service.Notes.SaveAsync(note)).IsValid);

        var read = (await service.SavedFilters.GetAllAsync()).Entity.Single();

        Assert.AreEqual("With folder", read.Name);
        Assert.IsNull(read.Filter.FolderId);
        Assert.AreEqual("the folder «Invoices»", read.MissingCriteria.Single());
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task AGuest_ReadsNone_AndCannotSave(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "guest", nameof(EnumRoles.Guest));

        var list = await service.SavedFilters.GetAllAsync();
        var save = await service.SavedFilters.SaveAsync(New("Mine", new NotesFilterDto()));

        Assert.IsTrue(list.IsValid, list.ErrorMessage);
        Assert.IsEmpty(list.Entity);
        Assert.IsTrue(save.NotAuthorized);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheNotesOfTheFilters_AreNotFound_UnlessByTheirTypeOrTheirFolder(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var service = await ServiceAsync(db, orm, "staff1");
        var folderId = await FolderAsync(service, "Home");
        var note = (await service.Notes.NewExtendedAsync()).Entity;
        note.Topic = "An invoice";
        note.Description = "invoice of March";
        note.Tags = "";
        note.FolderId = folderId;
        note.FolderDto = (await service.Folders.GetAsync(folderId)).Entity;
        Assert.IsTrue((await service.Notes.SaveExtendedAsync(note)).IsValid);
        await service.SavedFilters.SaveAsync(New("Invoices", new NotesFilterDto { Topic = "invoice", Description = "invoice" }));
        var type = (await service.NoteTypes.GetAllAsync()).Entity.Single(t => t.Name == KntConst.SavedFilterTag);
        var folder = (await service.Folders.GetAllAsync()).Entity.Single(f => f.Name == KntConst.SavedFiltersFolderName);

        async Task<string> Filter(NotesFilterDto filter)
        {
            var minimal = await service.Notes.GetFilterMinimalAsync(filter);
            var full = await service.Notes.GetFilterAsync(filter);
            Assert.IsTrue(minimal.IsValid, minimal.ErrorMessage);
            CollectionAssert.AreEquivalent(minimal.Entity.Select(n => n.NoteId).ToArray(), full.Entity.Select(n => n.NoteId).ToArray());
            Assert.AreEqual(minimal.Entity.Count, minimal.TotalCount);
            return string.Join("|", minimal.Entity.Select(n => n.Topic).Order());
        }

        Assert.AreEqual("An invoice", await Filter(new NotesFilterDto { Topic = "invoice" }));
        Assert.AreEqual("An invoice", await Filter(new NotesFilterDto { Description = "invoice", SearchInNoteTasks = true }));
        Assert.IsFalse((await Filter(new NotesFilterDto())).Split("|").Contains("Invoices"));
        Assert.AreEqual("Invoices", await Filter(new NotesFilterDto { NoteTypeId = type.NoteTypeId }));
        Assert.AreEqual("Invoices", await Filter(new NotesFilterDto { FolderId = folder.FolderId }));
        var search = new NotesSearchDto { TextSearch = "invoice", SearchInDescription = true };
        Assert.AreEqual("An invoice", (await service.Notes.GetSearchMinimalAsync(search)).Entity.Single().Topic);
        Assert.AreEqual("An invoice", (await service.Notes.GetSearchAsync(search)).Entity.Single().Topic);
    }

    private static SavedNotesFilterDto New(string name, NotesFilterDto filter) => new() { Name = name, Filter = filter };

    private static async Task<Guid> FolderAsync(KntService service, string name)
    {
        var res = await service.Repository.Folders.AddAsync(new FolderDto { FolderId = Guid.NewGuid(), Name = name });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity.FolderId;
    }

    private static async Task<KntService> ServiceAsync(RepositoryTestDatabase db, string orm, string userName, string role = nameof(EnumRoles.Staff))
    {
        var service = new KntService(db.CreateRepository(orm)) { UserIdentityName = userName, EnforceAuthorization = true };
        var res = await service.Repository.Users.AddAsync(new UserDto
        {
            UserId = Guid.NewGuid(), UserName = userName, FullName = userName, EMail = $"{userName}@knote.tests", RoleDefinition = role
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return service;
    }
}
