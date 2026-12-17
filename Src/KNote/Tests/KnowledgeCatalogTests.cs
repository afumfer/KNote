using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The catalog of the knowledge base (KNote Atlas, stage 5, K3): a table per class (the profile's first, in its order, as it writes them),
/// a card in each of its classes, «Without class» and the archived ones at the end; and the rules of the name and the settings.
/// </summary>
[TestClass]
public class KnowledgeCatalogTests
{
    private static KnowledgeCardInfoDto Card(int number, string name, string state = KntConst.KnowledgeActive, bool edited = false, params string[] classes) => new()
    {
        NoteId = Guid.NewGuid(), NoteNumber = number, Name = name, State = state, Classes = classes.ToList(), EditedByHand = edited,
        Header = new KnowledgeCardHeaderDto
        {
            Date = number == 1 ? null : new DateTime(2026, 12, number),
            Sources = Enumerable.Range(0, number).Select(_ => new ExtractionHeaderSourceDto { NoteId = Guid.NewGuid() }).ToList()
        }
    };

    [TestMethod]
    public void Build_ATablePerClass_ThenWithoutClass_ThenArchived()
    {
        var cards = new[]
        {
            Card(1, "Microdrives"),
            Card(2, "Psion", KntConst.KnowledgeActive, false, "software houses", "Manufacturers"),
            Card(3, "Sinclair QL", KntConst.KnowledgeActive, true, "Computers"),
            Card(4, "Board games", KntConst.KnowledgeActive, false, "Games"),
            Card(5, "ZX81", KntConst.KnowledgeArchived, false, "Computers")
        };

        var text = KnowledgeCatalog.Build(cards, new[] { "Computers", "Manufacturers", "Software houses", "People" }, new DateTime(2026, 12, 13));

        StringAssert.StartsWith(text, KnowledgeCatalog.HelpComment);
        StringAssert.Contains(text, "> 5 cards (1 archived) · 2026-12-13");
        var order = new[] { "## Computers", "## Manufacturers", "## Software houses", "## Games", KnowledgeCatalog.WithoutClassHeading, KnowledgeCatalog.ArchivedHeading }
            .Select(h => text.IndexOf(h + "\n", StringComparison.Ordinal)).ToList();
        CollectionAssert.DoesNotContain(order, -1);
        CollectionAssert.AreEqual(order.OrderBy(i => i).ToList(), order, "the profile's classes in its order, then the others");
        Assert.IsFalse(text.Contains("## People"), "a class without cards has no table");
        Assert.AreEqual(2, text.Split("#2 Psion").Length - 1, "a card in each of its classes");
        StringAssert.Contains(text, "| #3 Sinclair QL | 3 | 2026-12-03 · edited by hand |");
        StringAssert.Contains(text, "| #1 Microdrives | 1 | not yet |");
        Assert.AreEqual(1, text.Split("ZX81").Length - 1, "an archived card only at the end");
    }

    [TestMethod]
    public void Build_NoCards()
    {
        StringAssert.Contains(KnowledgeCatalog.Build(new List<KnowledgeCardInfoDto>(), null!, new DateTime(2026, 12, 13)), KnowledgeCatalog.NoCards);
    }

    [TestMethod]
    public void NameError_RequiredShortAndUnique_WithoutCaseOrAccents()
    {
        var cards = new[] { Card(7, "Sinclair Research") };

        Assert.IsNotNull(KnowledgeRules.NameError("  ", cards));
        Assert.IsNotNull(KnowledgeRules.NameError(new string('x', KnowledgeRules.MaxNameLength + 1), cards));
        StringAssert.Contains(KnowledgeRules.NameError("SINCLAIR  résearch", cards), "#7");
        Assert.IsNull(KnowledgeRules.NameError("Sinclair Research", cards, cards[0].NoteId), "its own name");
        Assert.IsNull(KnowledgeRules.NameError("Sinclair QL", cards));
    }

    [TestMethod]
    public void Settings_ValidatedAndNormalized()
    {
        Assert.IsEmpty(KnowledgeRules.SettingsErrors(new KnowledgeSettingsDto { Words = 600, MaxSources = 40 }));
        Assert.HasCount(3, KnowledgeRules.SettingsErrors(new KnowledgeSettingsDto { Language = new string('x', 41), Words = 100, MaxSources = 41 }));
        var normalized = KnowledgeRules.Normalized(new KnowledgeSettingsDto { Language = "  ", Words = 0, MaxSources = 0 });
        Assert.AreEqual((null, KnowledgeSettingsDto.DefaultWords, KnowledgeSettingsDto.MaxSourcesLimit), (normalized.Language, normalized.Words, normalized.MaxSources));
        Assert.AreEqual("Spanish", KnowledgeRules.Normalized(new KnowledgeSettingsDto { Language = " Spanish " }).Language);
    }
}
