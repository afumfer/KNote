using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>The types of the system (their name starts with '@'): people read them, with KNote's description, and never change them.</summary>
[TestClass]
public class SystemTypesServiceTests
{
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task NoteTypes_OfTheSystem_AreNotCreated_ChangedNorDeleted(string orm)
    {
        using var db = new RepositoryTestDatabase();
        var service = new KntService(db.CreateRepository(orm), activateMessageBroker: false);
        var template = (await service.AddSystemNoteTypeAsync(KntConst.TemplateTag)).Entity;
        var mine = (await service.NoteTypes.SaveAsync(new NoteTypeDto { Name = "Computer" })).Entity;

        Refused(await service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.GlossaryTag }), SystemTypes.ProtectedTypeMessage);
        Refused(await service.NoteTypes.SaveAsync(new NoteTypeDto { Name = "@Mine" }), SystemTypes.ReservedNameMessage);
        Refused(await service.NoteTypes.SaveAsync(new NoteTypeDto { NoteTypeId = mine.NoteTypeId, Name = "@Mine" }), SystemTypes.ReservedNameMessage);
        Refused(await service.NoteTypes.SaveAsync(new NoteTypeDto { NoteTypeId = template.NoteTypeId, Name = "Template" }), SystemTypes.ProtectedTypeMessage);
        Refused(await service.NoteTypes.DeleteAsync(template.NoteTypeId), SystemTypes.ProtectedTypeMessage);

        CollectionAssert.AreEquivalent(new[] { KntConst.TemplateTag, "Computer" }, (await service.NoteTypes.GetAllAsync()).Entity.Select(t => t.Name).ToArray());
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ATypeOfThePeople_ThatAlreadyStartedWithTheMark_IsRenamedOrDeleted(string orm)
    {
        using var db = new RepositoryTestDatabase();
        var service = new KntService(db.CreateRepository(orm), activateMessageBroker: false);
        var renamed = (await service.AddSystemNoteTypeAsync("@Mine")).Entity;
        var deleted = (await service.AddSystemNoteTypeAsync("@Other")).Entity;

        Refused(await service.NoteTypes.SaveAsync(new NoteTypeDto { NoteTypeId = renamed.NoteTypeId, Name = "@Mine", Description = "Changed" }),
            SystemTypes.ReservedNameMessage);
        var saved = await service.NoteTypes.SaveAsync(new NoteTypeDto { NoteTypeId = renamed.NoteTypeId, Name = "Mine" });
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        Assert.IsTrue((await service.NoteTypes.DeleteAsync(deleted.NoteTypeId)).IsValid);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheTypesOfTheSystem_AreRead_WithTheDescriptionOfTheCatalog(string orm)
    {
        using var db = new RepositoryTestDatabase();
        var service = new KntService(db.CreateRepository(orm), activateMessageBroker: false);
        var typeId = Guid.NewGuid();
        var relationTypeId = Guid.NewGuid();
        await service.Repository.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = typeId, Name = KntConst.SummaryTag, Description = "An old one" });
        await service.Repository.TraceNoteTypes.AddAsync(new TraceNoteTypeDto { TraceNoteTypeId = relationTypeId, Name = KntConst.IncludeCode, Description = "An old one" });
        await service.NoteTypes.SaveAsync(new NoteTypeDto { Name = "Computer", Description = "Mine" });

        var summary = SystemTypes.FindNoteType(KntConst.SummaryTag).Description;
        var includeCode = SystemTypes.FindTraceNoteType(KntConst.IncludeCode).Description;
        var types = (await service.NoteTypes.GetAllAsync()).Entity;
        Assert.AreEqual(summary, types.Single(t => t.NoteTypeId == typeId).Description);
        Assert.AreEqual("Mine", types.Single(t => t.Name == "Computer").Description);
        Assert.AreEqual(summary, (await service.NoteTypes.GetAsync(typeId)).Entity.Description);
        Assert.AreEqual(includeCode, (await service.TraceNoteTypes.GetAllAsync()).Entity.Single().Description);
        Assert.AreEqual(includeCode, (await service.TraceNoteTypes.GetAsync(relationTypeId)).Entity.Description);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task AddSystemType_AddsOnce_OnlyTheOnesPeopleUse(string orm)
    {
        using var db = new RepositoryTestDatabase();
        var service = new KntService(db.CreateRepository(orm), activateMessageBroker: false);

        var added = await service.NoteTypes.AddSystemTypeAsync(KntConst.TemplateTag);
        Assert.IsTrue(added.IsValid, added.ErrorMessage);
        Assert.AreEqual(SystemTypes.FindNoteType(KntConst.TemplateTag).Description, added.Entity.Description);
        Assert.AreEqual(added.Entity.NoteTypeId, (await service.NoteTypes.AddSystemTypeAsync(KntConst.TemplateTag)).Entity.NoteTypeId);
        Assert.AreEqual(1, (await service.NoteTypes.GetAllAsync()).Entity.Count);

        var relation = await service.TraceNoteTypes.AddSystemTypeAsync(KntConst.IncludeCode);
        Assert.IsTrue(relation.IsValid, relation.ErrorMessage);
        Assert.AreEqual(relation.Entity.TraceNoteTypeId, (await service.TraceNoteTypes.AddSystemTypeAsync(KntConst.IncludeCode)).Entity.TraceNoteTypeId);

        Refused(await service.NoteTypes.AddSystemTypeAsync(KntConst.GlossaryTag), SystemTypes.NotForPeopleMessage);
        Refused(await service.NoteTypes.AddSystemTypeAsync("@Mine"), SystemTypes.NotForPeopleMessage);
        Refused(await service.NoteTypes.AddSystemTypeAsync(KntConst.IncludeCode), SystemTypes.NotForPeopleMessage);
        Refused(await service.TraceNoteTypes.AddSystemTypeAsync(KntConst.SimilarTraceNoteType), SystemTypes.NotForPeopleMessage);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task RelationTypes_OfTheSystem_AreNotCreated_ChangedNorDeleted(string orm)
    {
        using var db = new RepositoryTestDatabase();
        var service = new KntService(db.CreateRepository(orm), activateMessageBroker: false);
        var includeCode = (await service.TraceNoteTypes.AddSystemTypeAsync(KntConst.IncludeCode)).Entity;

        Refused(await service.TraceNoteTypes.SaveAsync(new TraceNoteTypeDto { Name = "@Mine" }), SystemTypes.ReservedNameMessage);
        Refused(await service.TraceNoteTypes.SaveAsync(new TraceNoteTypeDto { TraceNoteTypeId = includeCode.TraceNoteTypeId, Name = "Include" }), SystemTypes.ProtectedTypeMessage);
        Refused(await service.TraceNoteTypes.DeleteAsync(includeCode.TraceNoteTypeId), SystemTypes.ProtectedTypeMessage);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheAttributes_OfTheTypesOfTheSystem_AreNotCreated_ChangedNorDeleted(string orm)
    {
        using var db = new RepositoryTestDatabase();
        var service = new KntService(db.CreateRepository(orm), activateMessageBroker: false);
        var systemTypeId = (await service.AddSystemNoteTypeAsync(KntConst.ChatSessionsTag)).Entity.NoteTypeId;
        var mineId = (await service.NoteTypes.SaveAsync(new NoteTypeDto { Name = "Computer" })).Entity.NoteTypeId;
        var model = await service.Repository.KAttributes.AddAsync(new KAttributeDto { KAttributeId = Guid.NewGuid(), Name = "AiModel", NoteTypeId = systemTypeId });
        Assert.IsTrue(model.IsValid, model.ErrorMessage);
        var mine = (await service.KAttributes.SaveAsync(new KAttributeDto { Name = "Processor", NoteTypeId = mineId })).Entity;

        Refused(await service.KAttributes.SaveAsync(new KAttributeDto { Name = "Other", NoteTypeId = systemTypeId }), SystemTypes.ProtectedAttributeMessage);
        Refused(await service.KAttributes.SaveAsync(new KAttributeDto { KAttributeId = model.Entity.KAttributeId, Name = "AiModel", NoteTypeId = mineId }),
            SystemTypes.ProtectedAttributeMessage);
        Refused(await service.KAttributes.SaveAsync(new KAttributeDto { KAttributeId = mine.KAttributeId, Name = "Processor", NoteTypeId = systemTypeId }),
            SystemTypes.ProtectedAttributeMessage);
        Refused(await service.KAttributes.DeleteAsync(model.Entity.KAttributeId), SystemTypes.ProtectedAttributeMessage);
        Assert.IsTrue((await service.KAttributes.DeleteAsync(mine.KAttributeId)).IsValid);
    }

    private static void Refused<T>(Result<T> result, string message)
    {
        Assert.IsFalse(result.IsValid, "it was not refused");
        StringAssert.Contains(result.ErrorMessage, message);
    }
}
