using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace KNote.Model.Core;

/// <summary>
/// The classes of the cards of the knowledge base (stage 5, K1): the profile says them, one per line (or several in a line, separated by
/// commas) in its section «Knowledge base classes». A card has several or none, in its attribute Classes (TagsValue), whose list KNote
/// keeps from the profile, only adding: a class removed from the profile stays in the list and in the cards that have it, until a person
/// removes it. Two classes are the same without case or accents; the profile's way of writing one wins.
/// </summary>
public static class KnowledgeClasses
{
    public const string ProfileSection = "Knowledge base classes";
    public const int MaxLength = 60;
    public const int MaxClasses = 50;

    private static readonly Regex Comment = new(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Heading = new(@"^\s*#{1,6}\s+(.*?)\s*#*\s*$", RegexOptions.Compiled);
    private static readonly Regex ListMark = new(@"^\s*(?:[-*+•]|\d+[.)])\s+", RegexOptions.Compiled);

    /// <summary>The classes the profile says, in its order, each once (at most MaxClasses, each one cut to MaxLength).</summary>
    public static List<string> FromProfile(string profile)
    {
        var classes = new List<string>();
        var inSection = false;
        foreach (var line in Comment.Replace((profile ?? "").Replace("\r\n", "\n"), "").Split('\n'))
        {
            var heading = Heading.Match(line);
            if (heading.Success)
            {
                inSection = string.Equals(GlossaryTable.Normalize(heading.Groups[1].Value.Trim(' ', '*', ':')), GlossaryTable.Normalize(ProfileSection),
                    StringComparison.Ordinal);
                continue;
            }
            if (!inSection)
                continue;
            foreach (var name in ListMark.Replace(line, "").Split(','))
            {
                var cleaned = Clean(name);
                if (cleaned.Length > 0 && !classes.Any(c => Same(c, cleaned)))
                    classes.Add(cleaned);
            }
        }
        return classes.Take(MaxClasses).ToList();
    }

    /// <summary>Two classes are the same without case or accents.</summary>
    public static bool Same(string a, string b) => string.Equals(GlossaryTable.Normalize(a), GlossaryTable.Normalize(b), StringComparison.Ordinal);

    /// <summary>The classes of the profile the list of the attribute doesn't have yet: the ones KNote adds (it never removes one).</summary>
    public static List<string> Missing(IEnumerable<string> profile, IEnumerable<string> listed)
    {
        var known = (listed ?? Enumerable.Empty<string>()).ToList();
        return (profile ?? Enumerable.Empty<string>()).Where(c => !known.Any(k => Same(k, c))).ToList();
    }

    /// <summary>
    /// The classes asked for, clean and each once, as the profile writes them (the others as they are written): the value of the attribute
    /// Classes of a card.
    /// </summary>
    public static List<string> AsInProfile(IEnumerable<string> classes, IEnumerable<string> profile)
    {
        var known = (profile ?? Enumerable.Empty<string>()).ToList();
        var result = new List<string>();
        foreach (var name in (classes ?? Enumerable.Empty<string>()).Select(Clean).Where(c => c.Length > 0))
        {
            var written = known.FirstOrDefault(k => Same(k, name)) ?? name;
            if (!result.Any(r => Same(r, written)))
                result.Add(written);
        }
        return result;
    }

    /// <summary>A class in one line, without the commas that separate the values of the attribute, cut to MaxLength.</summary>
    public static string Clean(string name)
    {
        var text = Regex.Replace((name ?? "").Replace(",", " "), @"\s+", " ").Trim(' ', '*', '_', '`');
        return text.Length <= MaxLength ? text : text[..MaxLength].TrimEnd();
    }
}
