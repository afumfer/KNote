using System;
using System.Collections.Generic;
using System.Linq;

namespace KNote.Model.Core;

/// <summary>
/// The value of an attribute of type TagsValue: several values of its list in one text, «Computers, Manufacturers», as both apps write
/// it. The filter of the notes finds a note by one of its values (the repositories compare them the same way, by the separator), and the
/// screens mark the values a note has. Compared as they are written: the values of an attribute come from its list.
/// </summary>
public static class TagsValueRules
{
    public const string Separator = ", ";

    /// <summary>The values of the text, each once, without the spaces at their ends.</summary>
    public static List<string> Split(string value) =>
        (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>The values in one text, as the apps write them.</summary>
    public static string Join(IEnumerable<string> values) =>
        string.Join(Separator, (values ?? Enumerable.Empty<string>()).Select(v => v?.Trim()).Where(v => !string.IsNullOrEmpty(v)).Distinct(StringComparer.Ordinal));

    /// <summary>Whether the text has this value (whole: «Computers» is not in «Home computers»).</summary>
    public static bool Contains(string value, string tag) =>
        !string.IsNullOrWhiteSpace(tag) && Split(value).Contains(tag.Trim(), StringComparer.Ordinal);

    /// <summary>
    /// The patterns a filter of the notes compares the value of a TagsValue with, besides the value itself (SQL LIKE, in both repositories):
    /// the first value, one in the middle and the last one. A value with a wildcard of LIKE (% _ [) has none: only the whole value.
    /// </summary>
    public static (string First, string Middle, string Last) LikePatterns(string tag)
    {
        var value = tag?.Trim() ?? "";
        if (value.Length == 0 || value.IndexOfAny(new[] { '%', '_', '[' }) >= 0)
            return (null, null, null);
        return ($"{value},%", $"%, {value},%", $"%, {value}");
    }
}
