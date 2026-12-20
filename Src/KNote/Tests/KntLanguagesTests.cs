using System.Globalization;
using System.Xml.Linq;
using KNote.Model.Core;

namespace KNote.Tests;

/// <summary>
/// KntLanguages: the languages of the interface, and which one is shown: the one chosen, else the system's (or one of the same
/// language), else English.
/// </summary>
[TestClass]
public class KntLanguagesTests
{
    [TestMethod]
    [DataRow("de", "es-ES", "de")]
    [DataRow("DE", "es-ES", "de")]
    [DataRow(" pt-br ", "es-ES", "pt-BR")]
    [DataRow("", "es-ES", "es")]
    [DataRow(null, "es-MX", "es")]
    [DataRow("nl", "fr-CA", "fr")]
    [DataRow(null, "zh-CN", "zh-Hans")]
    [DataRow(null, "zh-SG", "zh-Hans")]
    [DataRow(null, "zh-TW", "zh-Hant")]
    [DataRow(null, "zh-HK", "zh-Hant")]
    [DataRow(null, "zh", "zh-Hans")]
    [DataRow(null, "pt-PT", "pt-BR")]
    [DataRow(null, "en-GB", "en")]
    [DataRow(null, "nl-NL", "en")]
    [DataRow(null, "", "en")]
    public void TheLanguageShown_IsTheChosenOne_ElseTheSystems_ElseEnglish(string? chosen, string system, string expected)
    {
        Assert.AreEqual(expected, KntLanguages.Resolve(chosen, CultureInfo.GetCultureInfo(system)));
    }

    [TestMethod]
    public void WithNoSystemCulture_ItIsEnglish()
    {
        Assert.AreEqual("en", KntLanguages.Resolve(null, null));
    }

    [TestMethod]
    public void EveryLanguage_IsACultureOfDotNet_Once()
    {
        CollectionAssert.AllItemsAreUnique(KntLanguages.All.Select(l => l.Code.ToLowerInvariant()).ToList());
        foreach (var language in KntLanguages.All)
        {
            Assert.AreEqual(language.Code, CultureInfo.GetCultureInfo(language.Code).Name, language.Code);
            Assert.IsFalse(string.IsNullOrWhiteSpace(language.NativeName), language.Code);
        }
        Assert.AreEqual(KntLanguages.Neutral, KntLanguages.All[0].Code);
    }

    [TestMethod]
    public void TheBuild_KeepsTheSatelliteAssembliesOfEveryLanguage()
    {
        var props = XDocument.Load(Path.Combine(SourceFolder.Root, "Directory.Build.props"));
        var kept = props.Descendants("SatelliteResourceLanguages").Single().Value.Split(';', StringSplitOptions.TrimEntries);

        foreach (var language in KntLanguages.All)
            CollectionAssert.Contains(kept, language.Code, $"Directory.Build.props, SatelliteResourceLanguages: {language.Code}");
    }
}
