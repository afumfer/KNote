using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>SavedNotesFilterRules: the criteria that are saved, their description in the note, and when there is something to save.</summary>
[TestClass]
public class SavedNotesFilterRulesTests
{
    private static readonly Guid FolderId = Guid.NewGuid();
    private static readonly Guid TypeId = Guid.NewGuid();
    private static readonly Guid AttributeId = Guid.NewGuid();

    [TestMethod]
    public void WriteThenRead_KeepsEveryCriterionOfThePanel()
    {
        var saved = RoundTrip(Full());

        Assert.IsTrue(SavedNotesFilterRules.SameCriteria(Full(), saved.Filter));
        Assert.AreEqual("Compañía <b>`x`</b> \"y\" & {z}", saved.Filter.Description);
        Assert.AreEqual(new DateTime(2026, 2, 3), saved.Filter.ModifiedFrom);
        Assert.AreEqual(new DateTime(2026, 3, 4), saved.Filter.ModifiedTo);
        Assert.AreEqual("plans", saved.Filter.MeaningText);
        Assert.AreEqual("Folder now", saved.FolderName, "The name it has now.");
        Assert.AreEqual("Type now", saved.NoteTypeName);
        Assert.AreEqual("Attribute now", saved.Filter.AttributesFilter.Single().AtrName);
        Assert.IsEmpty(saved.MissingCriteria);
        Assert.IsNull(SavedNotesFilterRules.MissingNotice(saved));
    }

    [TestMethod]
    public void Write_OnlyThePanel_InACodeBlock_WithCrLf_AndNothingThatBreaksIt()
    {
        var filter = Full();
        filter.TaskUserId = Guid.NewGuid();
        filter.OrderColumn = "Topic";
        filter.PageIdentifier = new PageIdentifier { PageNumber = 3, PageSize = 25 };

        var text = SavedNotesFilterRules.Write(filter, "Folder then", "Type then");

        StringAssert.StartsWith(text, "```json\r\n{");
        StringAssert.EndsWith(text, "}\r\n```\r\n");
        Assert.AreEqual(6, text.Count(c => c == '`'), "Only the marks of the block.");
        Assert.DoesNotContain("<b>", text);
        Assert.AreEqual(0, text.Replace("\r\n", "").Count(c => c is '\r' or '\n'));
        StringAssert.Contains(text, "Compañía", "The accents can be read.");
        StringAssert.Contains(text, "\"modifiedFrom\": \"2026-02-03\"");
        Assert.DoesNotContain("orderColumn", text);
        Assert.DoesNotContain("taskUserId", text);
    }

    [TestMethod]
    public void Write_AnEmptyFilter_CanBeReadAgain()
    {
        var saved = RoundTrip(new NotesFilterDto());

        Assert.IsTrue(SavedNotesFilterRules.SameCriteria(new NotesFilterDto(), saved.Filter));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("A person wrote over it.")]
    [DataRow("{ not json }")]
    [DataRow("} {")]
    public void Read_ADescriptionThatIsNotAFilter_Null(string description) => Assert.IsNull(SavedNotesFilterRules.Read(description));

    [TestMethod]
    public void WhatNoLongerExists_IsLeftOutAndTold()
    {
        var stored = SavedNotesFilterRules.Read(SavedNotesFilterRules.Write(Full(), "Invoices", "Meeting"));

        var saved = stored.ToSavedFilter(Guid.NewGuid(), "Mine", new Dictionary<Guid, string>(), new Dictionary<Guid, string>(), new Dictionary<Guid, string>());

        CollectionAssert.AreEqual(new[] { "the folder «Invoices»", "the note type «Meeting»", "the attribute «Attribute»" }, saved.MissingCriteria);
        Assert.IsNull(saved.Filter.FolderId);
        Assert.IsFalse(saved.Filter.IncludeChildFolders);
        Assert.IsNull(saved.Filter.NoteTypeId);
        Assert.IsEmpty(saved.Filter.AttributesFilter);
        Assert.AreEqual("a topic", saved.Filter.Topic, "The others stay.");
        StringAssert.Contains(SavedNotesFilterRules.MissingNotice(saved), "the folder «Invoices», the note type «Meeting»");
        Assert.IsTrue(SavedNotesFilterRules.IsChanged(saved, saved.Filter), "Saving it keeps it as it is now.");
    }

    [TestMethod]
    public void IsChanged_WhenAnyCriterionIsAnother()
    {
        var saved = new SavedNotesFilterDto { Name = "Mine", Filter = Full() };
        var changes = new Action<NotesFilterDto>[]
        {
            f => f.Topic = "other", f => f.Description = null, f => f.SearchInNoteTasks = false, f => f.SearchInResources = false, f => f.Tags = "other",
            f => f.NoteTypeId = null, f => f.FolderId = Guid.NewGuid(), f => f.IncludeChildFolders = false, f => f.ModifiedFrom = null,
            f => f.ModifiedTo = f.ModifiedTo.Value.AddDays(1), f => f.AttributesFilter.Clear(), f => f.AttributesFilter[0].Value = "other",
            f => f.MeaningText = "other"
        };

        Assert.IsFalse(SavedNotesFilterRules.IsChanged(saved, Full()));
        Assert.IsFalse(SavedNotesFilterRules.IsChanged(null, Full()), "None chosen: nothing to save in it.");
        for (var i = 0; i < changes.Length; i++)
        {
            var panel = Full();
            changes[i](panel);
            Assert.IsTrue(SavedNotesFilterRules.IsChanged(saved, panel), $"Change {i}");
        }
    }

    [TestMethod]
    public void IsChanged_NotForWhatMeansTheSame()
    {
        var saved = new SavedNotesFilterDto { Name = "Mine", Filter = new NotesFilterDto { ModifiedFrom = new DateTime(2026, 2, 3) } };
        var panel = new NotesFilterDto
        {
            Topic = "  ", Tags = "", MeaningText = " ", IncludeChildFolders = true, ModifiedFrom = new DateTime(2026, 2, 3, 10, 0, 0),
            OrderColumn = "Topic"
        };

        Assert.IsFalse(SavedNotesFilterRules.IsChanged(saved, panel));
    }

    [TestMethod]
    public void Criteria_IsACopy()
    {
        var filter = Full();

        SavedNotesFilterRules.Criteria(filter).AttributesFilter[0].Value = "changed";

        Assert.AreEqual("A value", filter.AttributesFilter[0].Value);
    }

    [TestMethod]
    public void Names()
    {
        Assert.AreEqual("My filter", SavedNotesFilterRules.NormalizeName("  My \t filter "));
        Assert.AreEqual(SavedNotesFilterRules.NameRequired, SavedNotesFilterRules.NameError("  "));
        Assert.AreEqual(SavedNotesFilterRules.NameRequired, SavedNotesFilterRules.NameError(null));
        Assert.AreEqual(SavedNotesFilterRules.NameTooLong, SavedNotesFilterRules.NameError(new string('x', SavedNotesFilterRules.MaxNameLength + 1)));
        Assert.IsNull(SavedNotesFilterRules.NameError(new string('x', SavedNotesFilterRules.MaxNameLength)));
        Assert.IsTrue(SavedNotesFilterRules.SameName("Facturas  pendientes", "facturas PENDIENTES"));
        Assert.AreEqual("Mine *", SavedNotesFilterRules.ListName("Mine", true));
        Assert.AreEqual("Mine", SavedNotesFilterRules.ListName("Mine", false));
    }

    private static SavedNotesFilterDto RoundTrip(NotesFilterDto filter) =>
        SavedNotesFilterRules.Read(SavedNotesFilterRules.Write(filter, "Folder then", "Type then")).ToSavedFilter(Guid.NewGuid(), "Mine",
            new Dictionary<Guid, string> { [FolderId] = "Folder now" }, new Dictionary<Guid, string> { [TypeId] = "Type now" },
            new Dictionary<Guid, string> { [AttributeId] = "Attribute now" });

    private static NotesFilterDto Full() => new()
    {
        Topic = "a topic",
        Description = "Compañía <b>`x`</b> \"y\" & {z}",
        SearchInNoteTasks = true,
        SearchInResources = true,
        Tags = "tag",
        NoteTypeId = TypeId,
        FolderId = FolderId,
        IncludeChildFolders = true,
        ModifiedFrom = new DateTime(2026, 2, 3),
        ModifiedTo = new DateTime(2026, 3, 4),
        AttributesFilter = { new AtrFilterDto { AtrId = AttributeId, AtrName = "Attribute", Value = "A value" } },
        MeaningText = "plans"
    };
}
