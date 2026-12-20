using System.Net;
using Microsoft.AspNetCore.Components;

namespace KNote.Client.Helpers;

/// <summary>
/// A translated sentence with some markup in its values ({0} in bold): the sentence and the text values are encoded, the
/// MarkupString values (Bold) go as they are.
/// </summary>
public static class KntMarkup
{
    public static MarkupString Bold(string? text) => new($"<b>{WebUtility.HtmlEncode(text ?? "")}</b>");

    public static MarkupString Format(string format, params object?[] values) =>
        new(string.Format(WebUtility.HtmlEncode(format),
            values.Select(v => v is MarkupString markup ? markup.Value : (object)WebUtility.HtmlEncode(v?.ToString() ?? "")).ToArray()));
}
