using System.Globalization;
using KNote.Client.Resources;
using Radzen;

namespace KNote.Client.Helpers;

/// <summary>
/// The texts of Radzen's own components (pager, filters of the grids, dialogs, date picker...) in the languages Radzen doesn't
/// bring (it brings de, es, fr, it, ja and pt): Resources\RadzenTexts.resx, with Radzen's keys and English texts, and its
/// translations only to those languages. Any other language, or a key not in it, answers null: Radzen's own text is used.
/// </summary>
public sealed class RadzenTextsLocalizer : ILocalizer
{
    public string? Get(string key, CultureInfo culture)
    {
        // Only the culture's own translation (or its parent's: zh-Hant for zh-TW), never the English of the neutral file.
        for (var c = culture; !string.IsNullOrEmpty(c.Name); c = c.Parent)
        {
            var texts = RadzenTexts.ResourceManager.GetResourceSet(c, createIfNotExists: true, tryParents: false);
            if (texts?.GetString(key) is { } text) return text;
        }
        return null;
    }
}
