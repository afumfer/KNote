using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The texts of the WinForms designer in the language of the interface (Docs/Dev/Localizacion.md): each form with a
/// <c>Form.Texts.cs</c> sets its texts from the resources in <c>ApplyTexts</c>, and the designer keeps the English ones. These tests
/// keep both in step: a text changed or added in the designer fails until its resource says the same.
/// </summary>
[TestClass]
public class FormTextsTests
{
    // The designer splits a long text in several literals («"..." + "..."»).
    private static readonly Regex DesignerText = new(
        @"^\s*(?:this\.)?(?:(?<member>[A-Za-z_]\w*)\.)?(?<prop>Text|ToolTipText|PlaceholderText)\s*=\s*(?<lit>@?""(?:[^""\\]|\\.)*"")(?:\s*\+\s*(?<lit>@?""(?:[^""\\]|\\.)*""))*\s*;",
        RegexOptions.Multiline);

    private static readonly Regex DesignerToolTip = new(
        @"^\s*(?:this\.)?\w+\.SetToolTip\((?:this\.)?(?<member>[A-Za-z_]\w*),\s*(?<lit>@?""(?:[^""\\]|\\.)*"")\);", RegexOptions.Multiline);

    private static readonly Regex AppliedText = new(@"^\s*(?:(?<member>\w+)\.)?(?<prop>Text|ToolTipText|PlaceholderText) = \w+\.(?<key>\w+);", RegexOptions.Multiline);

    private static readonly Regex AppliedToolTip = new(@"^\s*\w+\.SetToolTip\((?<member>\w+), \w+\.(?<key>\w+)\);", RegexOptions.Multiline);

    // Texts of the designer that are not translated: names, and placeholders the code replaces before they are seen.
    private static readonly HashSet<string> NotTranslated =
    [
        "KNote", "KNote Atlas", "KNote ServerCOM", "KntScript", "Markdown", "Microsoft SQL Server", "SqLite", "H", "S", "X", "checkAtribute", "toolStripDropDownTools"
    ];

    // The projects with forms whose texts are resources, and the resources of their texts.
    private static readonly (string Folder, string Resources)[] Projects =
    [
        ("ClientWin", @"ClientWin\Resources\WinTexts.resx"),
        ("HtmlEditorControl", @"HtmlEditorControl\Resources\HtmlEditorTexts.resx")
    ];

    [TestMethod]
    public void EveryDesignerText_IsAppliedFromTheResources_WithTheSameEnglish()
    {
        var problems = new List<string>();
        var forms = 0;
        foreach (var (folder, resources) in Projects)
        {
            var neutral = Neutral(Path.Combine(SourceRoot, resources));
            foreach (var texts in Directory.GetFiles(Path.Combine(SourceRoot, folder), "*.Texts.cs", SearchOption.AllDirectories))
            {
                forms++;
                var name = Path.GetFileName(texts);
                var english = EnglishOf(texts.Replace(".Texts.cs", ".Designer.cs"));
                var applied = Applied(File.ReadAllText(texts));

                foreach (var (target, key) in applied)
                {
                    if (!english.TryGetValue(target, out var en))
                        problems.Add($"{name}: {target} has no text in the designer.");
                    else if (!neutral.TryGetValue(key, out var value))
                        problems.Add($"{name}: {key} is not in {Path.GetFileName(resources)}.");
                    else if (value != en)
                        problems.Add($"{name}: {key} is «{value}» and the designer says «{en}».");
                }
                foreach (var target in english.Keys.Where(t => !applied.ContainsKey(t)))
                    problems.Add($"{name}: {target} («{english[target]}») is not in ApplyTexts.");
            }
        }

        Assert.IsTrue(forms > 50, $"Only {forms} forms with texts were found.");
        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    // member.Property (ToolTip:member for a SetToolTip) → the English text, from the designer file or, for a localizable control,
    // from its resx.
    private static Dictionary<string, string> EnglishOf(string designer)
    {
        var src = File.ReadAllText(designer);
        var english = new Dictionary<string, string>();
        foreach (Match m in DesignerText.Matches(src))
            AddText(english, Target(m.Groups["member"].Value, m.Groups["prop"].Value), string.Concat(m.Groups["lit"].Captures.Select(c => Unquote(c.Value))));
        foreach (Match m in DesignerToolTip.Matches(src))
            AddText(english, "ToolTip:" + m.Groups["member"].Value, Unquote(m.Groups["lit"].Value));

        var resx = designer.Replace(".Designer.cs", ".resx");
        if (src.Contains("ComponentResourceManager") && File.Exists(resx))
            foreach (var data in XDocument.Load(resx).Root!.Elements("data").Where(d => d.Attribute("type") == null))
            {
                var parts = ((string)data.Attribute("name")!).Split('.');
                if (parts.Length == 2 && parts[0] != "$this" && parts[1] is "Text" or "ToolTipText")
                    AddText(english, Target(parts[0], parts[1]), (string)data.Element("value")! ?? "");
            }
        return english;
    }

    private static Dictionary<string, string> Applied(string texts)
    {
        var applied = new Dictionary<string, string>();
        foreach (Match m in AppliedText.Matches(texts))
            applied[Target(m.Groups["member"].Value, m.Groups["prop"].Value)] = m.Groups["key"].Value;
        foreach (Match m in AppliedToolTip.Matches(texts))
            applied["ToolTip:" + m.Groups["member"].Value] = m.Groups["key"].Value;
        return applied;
    }

    private static void AddText(Dictionary<string, string> english, string target, string text)
    {
        // The same rule as the tool that wrote the Texts.cs: a text has a letter and isn't a designer name (button1).
        if (Regex.IsMatch(text, @"\p{L}") && !Regex.IsMatch(text, @"^[a-z]+[A-Za-z]*\d+$") && !NotTranslated.Contains(text.Trim()))
            english[target] = text;
    }

    private static string Target(string member, string property) => member.Length > 0 ? $"{member}.{property}" : property;

    private static Dictionary<string, string> Neutral(string resx) =>
        XDocument.Load(resx).Root!.Elements("data").ToDictionary(d => (string)d.Attribute("name")!, d => (string)d.Element("value")! ?? "");

    private static string Unquote(string literal)
    {
        if (literal.StartsWith('@'))
            return literal[2..^1].Replace("\"\"", "\"");
        var text = new StringBuilder();
        var body = literal[1..^1];
        for (var i = 0; i < body.Length; i++)
        {
            if (body[i] != '\\')
            {
                text.Append(body[i]);
                continue;
            }
            var c = body[++i];
            text.Append(c switch { 'n' => '\n', 'r' => '\r', 't' => '\t', '0' => '\0', _ => c });
        }
        return text.ToString();
    }

    private static string SourceRoot
    {
        get
        {
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
                if (File.Exists(Path.Combine(folder.FullName, "KNote.slnx")))
                    return folder.FullName;
            throw new InvalidOperationException($"KNote.slnx was not found above {AppContext.BaseDirectory}.");
        }
    }
}
