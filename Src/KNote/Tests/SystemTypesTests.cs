using System.Globalization;
using System.Reflection;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Tests;

[TestClass]
public class SystemTypesTests
{
    [TestMethod]
    public void EveryTypeOfTheSystem_HasTheMark_ADescription_AndAppearsOnce()
    {
        foreach (var types in new[] { SystemTypes.NoteTypes, SystemTypes.TraceNoteTypes })
        {
            Assert.IsTrue(types.All(t => SystemTypes.IsReservedName(t.Name)));
            Assert.IsTrue(types.All(t => !string.IsNullOrWhiteSpace(t.Description)));
            Assert.AreEqual(types.Count, types.Select(t => t.Name).Distinct().Count());
        }
    }

    [TestMethod]
    public void EveryNameOfKntConst_ThatStartsWithTheMark_IsInTheCatalog()
    {
        var names = typeof(KntConst).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(string))
            .Select(p => (string)p.GetValue(null)!)
            .Where(SystemTypes.IsReservedName);

        CollectionAssert.AreEquivalent(names.ToArray(), SystemTypes.NoteTypes.Concat(SystemTypes.TraceNoteTypes).Select(t => t.Name).ToArray());
    }

    [TestMethod]
    public void TheTypesPeopleUse()
    {
        CollectionAssert.AreEqual(new[] { "@Template", "@Code", "@Prompt", "@Assistant" }, SystemTypes.NoteTypes.Where(t => t.ForPeople).Select(t => t.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "@IncludeCode" }, SystemTypes.TraceNoteTypes.Where(t => t.ForPeople).Select(t => t.Name).ToArray());
    }

    [TestMethod]
    [DataRow("@Mine", true)]
    [DataRow(" @Mine", true)]
    [DataRow("@template", true)]
    [DataRow("Mine@home", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void ReservedNames(string name, bool reserved) => Assert.AreEqual(reserved, SystemTypes.IsReservedName(name));

    [TestMethod]
    [DataRow(null, "Computer", null)]
    [DataRow("Computer", "Laptop", null)]
    [DataRow(null, "@Mine", nameof(SystemTypes.ReservedNameMessage))]
    [DataRow("Computer", "@Mine", nameof(SystemTypes.ReservedNameMessage))]
    [DataRow(null, "@Template", nameof(SystemTypes.ProtectedTypeMessage))]
    [DataRow("@Template", "Template", nameof(SystemTypes.ProtectedTypeMessage))]
    [DataRow("@Template", "@Template", nameof(SystemTypes.ProtectedTypeMessage))]
    [DataRow("@Mine", "@Mine", nameof(SystemTypes.ReservedNameMessage))]
    [DataRow("@Mine", "Mine", null)]
    public void WhatPeopleCanSave(string before, string name, string reason) =>
        Assert.AreEqual(reason == null ? null : typeof(SystemTypes).GetProperty(reason)!.GetValue(null), SystemTypes.ReasonNotToSave(before, name, SystemTypes.FindNoteType));

    [TestMethod]
    public void TheDescriptions_InTheLanguageOfTheInterface_TheOneKept_InEnglish()
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es");
            var template = SystemTypes.FindNoteType(KntConst.TemplateTag);
            Assert.AreEqual("Plantillas de texto para insertar en otras notas.", template.Description);
            Assert.AreEqual("Text templates to insert in other notes.", template.StoredDescription);
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    private static List<NoteTypeDto> Types(params string[] names) =>
        names.Select(n => new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = n }).ToList();

    private static string[] Names(IEnumerable<NoteTypeDto> types) => types.Select(t => t.Name).ToArray();

    [TestMethod]
    public void TheListsOfTheApps()
    {
        var types = Types("@KNoteSummary", "@Template", "@Mine", "Computer");

        CollectionAssert.AreEqual(new[] { "@Mine", "Computer" }, Names(SystemTypes.OfPeople(types)));
        CollectionAssert.AreEqual(new[] { "@Mine", "Computer", "@KNoteSummary", "@Template" }, Names(SystemTypes.PeopleFirst(types)));
        CollectionAssert.AreEqual(new[] { "@Mine", "Computer", "@Template" }, Names(SystemTypes.Offered(types)));
        CollectionAssert.AreEqual(new[] { "@Mine", "Computer", "@KNoteSummary", "@Template" }, Names(SystemTypes.Offered(types, types[0].NoteTypeId)),
            "the one the note has now stays");
    }

    [TestMethod]
    public void TheRelationsOffered_AreTheOnesOfPeople_AndIncludeCodeAtTheEnd()
    {
        var types = new[] { "@DerivedFrom", "@IncludeCode", "Blocks" }.Select(n => new TraceNoteTypeDto { TraceNoteTypeId = Guid.NewGuid(), Name = n }).ToList();

        CollectionAssert.AreEqual(new[] { "Blocks", "@IncludeCode" }, SystemTypes.Offered(types).Select(t => t.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Blocks", "@DerivedFrom", "@IncludeCode" }, SystemTypes.Offered(types, types[0].TraceNoteTypeId).Select(t => t.Name).ToArray());
    }

    [TestMethod]
    public void Rows_TheOnesOfTheRepository_AndTheOnesPeopleCanAdd()
    {
        var rows = SystemTypes.Rows(Types("Computer", "@KNoteSummary", "@Code"));

        CollectionAssert.AreEqual(new[] { "@Template", "@Code", "@Prompt", "@Assistant", "@KNoteSummary" }, rows.Select(r => r.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "@Template", "@Prompt", "@Assistant" }, rows.Where(r => r.CanAdd).Select(r => r.Name).ToArray());
    }

    [TestMethod]
    public void ListDescription_OfAReservedName_SaysWhatToDo()
    {
        Assert.AreEqual("Mine", SystemTypes.ListDescription("Computer", "Mine"));
        Assert.AreEqual("Reserved name: rename it without '@'. Mine", SystemTypes.ListDescription("@Mine", "Mine"));
        Assert.AreEqual("Reserved name: rename it without '@'.", SystemTypes.ListDescription("@Mine", null));
    }
}
