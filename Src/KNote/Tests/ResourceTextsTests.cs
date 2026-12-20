using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using KNote.Model.Core;
using KNote.Model.Resources;

namespace KNote.Tests;

/// <summary>
/// The texts of the interface (Docs/Dev/Localizacion.md), in every project of the sources: each Resources\XxxTexts.resx (English)
/// and its translations (XxxTexts.es.resx...). A translation has the same texts, none empty, with the same parameters ({0}, {1}...):
/// a translation with a parameter more or less, or a brace out of place, would only fail when the app shows it.
/// </summary>
[TestClass]
public class ResourceTextsTests
{
    private static readonly Regex FileName = new(@"^(?<name>\w+Texts)(\.(?<culture>[A-Za-z]{2,3}(-[A-Za-z0-9]+)*))?\.resx$");
    private static readonly Regex Parameter = new(@"\{(?<index>\d+)[^{}]*\}");

    private sealed record TextsFile(string Path, string Name, string? Culture, IReadOnlyDictionary<string, string> Texts);

    [TestMethod]
    public void EveryTranslation_HasTheTextsOfEnglish_WithTheirParameters()
    {
        var files = ReadTextsFiles();
        var problems = new List<string>();

        Assert.IsTrue(files.Any(f => f.Name == "KntTexts" && f.Culture == null), "Model/Resources/KntTexts.resx was not found.");

        foreach (var file in files)
        {
            foreach (var (key, value) in file.Texts)
            {
                if (string.IsNullOrWhiteSpace(value))
                    problems.Add($"{file.Path}: {key} is empty.");
                else if (!CanBeFormatted(value))
                    problems.Add($"{file.Path}: {key} has a brace out of place: «{value}».");
            }
        }

        foreach (var translation in files.Where(f => f.Culture != null))
        {
            if (!KntLanguages.All.Any(l => l.Code == translation.Culture) || translation.Culture == KntLanguages.Neutral)
                problems.Add($"{translation.Path}: {translation.Culture} is not a language of KntLanguages (or it is English, the neutral one).");

            var english = files.SingleOrDefault(f => f.Culture == null && f.Name == translation.Name &&
                Path.GetDirectoryName(f.Path) == Path.GetDirectoryName(translation.Path));
            if (english == null)
            {
                problems.Add($"{translation.Path}: there is no {translation.Name}.resx next to it.");
                continue;
            }

            foreach (var key in english.Texts.Keys.Except(translation.Texts.Keys))
                problems.Add($"{translation.Path}: {key} is missing.");
            foreach (var key in translation.Texts.Keys.Except(english.Texts.Keys))
                problems.Add($"{translation.Path}: {key} is not in {english.Name}.resx.");

            foreach (var key in english.Texts.Keys.Intersect(translation.Texts.Keys))
            {
                var expected = Parameters(english.Texts[key]);
                var actual = Parameters(translation.Texts[key]);
                if (!expected.SetEquals(actual))
                    problems.Add($"{translation.Path}: {key} has the parameters {{{string.Join(",", actual.Order())}}}, " +
                        $"English {{{string.Join(",", expected.Order())}}}.");
            }
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void TheTranslationsOfModel_AreInItsSatelliteAssemblies()
    {
        var translations = ReadTextsFiles().Where(f => f.Name == nameof(KntTexts) && f.Culture != null &&
            f.Path.StartsWith(Path.Combine(SourceFolder.Root, "Model") + Path.DirectorySeparatorChar)).ToList();

        Assert.AreNotEqual(0, translations.Count);
        foreach (var translation in translations)
        {
            var culture = CultureInfo.GetCultureInfo(translation.Culture);
            foreach (var (key, value) in translation.Texts)
                Assert.AreEqual(value, KntTexts.ResourceManager.GetString(key, culture), $"{translation.Culture}: {key}");
        }
    }

    private static List<TextsFile> ReadTextsFiles()
    {
        var separator = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(SourceFolder.Root, "*Texts*.resx", SearchOption.AllDirectories)
            .Where(path => Path.GetFileName(Path.GetDirectoryName(path)) == "Resources" &&
                !path.Contains($"{separator}bin{separator}") && !path.Contains($"{separator}obj{separator}"))
            .Select(path => (path, match: FileName.Match(Path.GetFileName(path))))
            .Where(f => f.match.Success)
            .Select(f => new TextsFile(f.path, f.match.Groups["name"].Value,
                f.match.Groups["culture"].Success ? f.match.Groups["culture"].Value : null, ReadTexts(f.path)))
            .ToList();
    }

    // The texts of a .resx: its data without a type (the strings).
    private static IReadOnlyDictionary<string, string> ReadTexts(string path) =>
        XDocument.Load(path).Root!.Elements("data")
            .Where(d => d.Attribute("type") == null && d.Attribute("mimetype") == null)
            .ToDictionary(d => d.Attribute("name")!.Value, d => d.Element("value")?.Value ?? "");

    private static HashSet<int> Parameters(string text) =>
        Parameter.Matches(text.Replace("{{", "").Replace("}}", ""))
            .Select(m => int.Parse(m.Groups["index"].Value, CultureInfo.InvariantCulture)).ToHashSet();

    private static bool CanBeFormatted(string text)
    {
        var count = Parameters(text).DefaultIfEmpty(-1).Max() + 1;
        try
        {
            _ = string.Format(CultureInfo.InvariantCulture, text, Enumerable.Repeat<object>("x", count).ToArray());
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
