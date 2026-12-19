using System.Reflection;
using KNote.Model;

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
    [DataRow(null, "@Mine", SystemTypes.ReservedNameMessage)]
    [DataRow("Computer", "@Mine", SystemTypes.ReservedNameMessage)]
    [DataRow(null, "@Template", SystemTypes.ProtectedTypeMessage)]
    [DataRow("@Template", "Template", SystemTypes.ProtectedTypeMessage)]
    [DataRow("@Template", "@Template", SystemTypes.ProtectedTypeMessage)]
    [DataRow("@Mine", "@Mine", SystemTypes.ReservedNameMessage)]
    [DataRow("@Mine", "Mine", null)]
    public void WhatPeopleCanSave(string before, string name, string reason) =>
        Assert.AreEqual(reason, SystemTypes.ReasonNotToSave(before, name, SystemTypes.FindNoteType));
}
