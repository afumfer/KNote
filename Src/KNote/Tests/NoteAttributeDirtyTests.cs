using System.Text.Json;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The values to choose from of a note's attribute (TabulatedValues) are not data of the note: the Web reads them when it shows the
/// attributes, they arrive changed from the JSON, and the note looked changed (leaving asked to lose changes never made). Only the
/// attribute's own value counts.
/// </summary>
[TestClass]
public class NoteAttributeDirtyTests
{
    [TestMethod]
    public void TheValuesToChooseFrom_DontChangeTheNote()
    {
        var note = Note();
        var json = JsonSerializer.Serialize(new List<KAttributeTabulatedValueDto> { new() { KAttributeTabulatedValueId = Guid.NewGuid(), Value = "Active" } });

        note.KAttributesDto[0].TabulatedValues = JsonSerializer.Deserialize<List<KAttributeTabulatedValueDto>>(json);

        Assert.IsFalse(note.IsDirty());
    }

    [TestMethod]
    public void TheValueOfAnAttribute_ChangesTheNote()
    {
        var note = Note();

        note.KAttributesDto[0].Value = "Archived";

        Assert.IsTrue(note.IsDirty());
    }

    private static NoteExtendedDto Note()
    {
        var note = new NoteExtendedDto
        {
            NoteId = Guid.NewGuid(), Topic = "A card",
            KAttributesDto = new List<NoteKAttributeDto> { new() { NoteKAttributeId = Guid.NewGuid(), Name = "State", Value = "Active" } }
        };
        note.SetIsDirty(false);
        return note;
    }
}
