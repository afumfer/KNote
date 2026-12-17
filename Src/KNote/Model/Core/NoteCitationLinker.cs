using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace KNote.Model;

/// <summary>
/// Turns the citations of notes (#123) of an HTML already made safe into links (KNote Atlas, D14), without looking at
/// whether the note exists: it runs each time an answer of the AI is drawn, and in the browser in the web. Only in text: not
/// inside a tag, a link or code; not in #urgent, C#123, #0 or the numeric entities (&amp;#123;). What a click does is the
/// app's: the web opens the note's viewer (url), ClientWin stops the navigation to DesktopUrl.
/// <para>
/// The mark of the citations is the repository's (NOTE_CITATION_MARK, RepositoryInfoDto.CitationMark): "#" by default, or a few letters
/// and "#" (KN#123) where #123 already means something else in the notes, such as the tickets of another program. A citation with
/// another mark is just text. Every method takes it; without one, "#".
/// </para>
/// </summary>
public static class NoteCitationLinker
{
    public const string LinkClass = "knt-note-link";

    /// <summary>The mark of the citations of a repository that doesn't say another one.</summary>
    public const string DefaultMark = "#";

    /// <summary>At most this many letters before the "#" of a mark.</summary>
    public const int MaxMarkLetters = 4;

    private const string DesktopScheme = "knt-note:";

    private static readonly Regex ValidMark = new(@"^[A-Za-z]{0,4}#$", RegexOptions.Compiled);

    // A citation: the mark (not after a letter, a digit, "&", "#" or "/") and a number not followed by a letter, a digit or "-". The
    // letters of a mark, in capitals or not.
    private static readonly ConcurrentDictionary<string, Regex> CitationPatterns = new(StringComparer.Ordinal);

    // A link of Markdown, [text](url) or ![image](url), and an autolink <scheme:...>: a citation in them is not one (as in the
    // viewers, which leave the links alone), e.g. «[Redmine issue: #4567](https://...)» written by the import from Redmine.
    private static readonly Regex MarkdownLink = new(
        @"!?\[(?:[^\[\]\r\n]|\[[^\[\]\r\n]*\])*\]\([^()\r\n]*(?:\([^()\r\n]*\)[^()\r\n]*)*\)|<[A-Za-z][A-Za-z0-9+.-]*:[^<>\s]*>",
        RegexOptions.Compiled);

    // Their content is left as it is.
    private static readonly HashSet<string> SkippedElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "code", "pre", "kbd", "samp", "script", "style", "textarea", "button"
    };

    /// <summary>Whether mark can be the mark of the citations: "#", or 1 to MaxMarkLetters letters and "#" (KN#). Spaces around are
    /// ignored.</summary>
    public static bool IsValidMark(string mark) => mark != null && ValidMark.IsMatch(mark.Trim());

    /// <summary>The mark as it is kept: without spaces and in capitals; "#" if it is not a valid one (or there is none).</summary>
    public static string NormalizeMark(string mark) => IsValidMark(mark) ? mark.Trim().ToUpperInvariant() : DefaultMark;

    /// <summary>How a note is cited with the mark, as the prompts say it: KN#N. Never a number: a small model copied the #123 of the
    /// example as a citation, and the note 123 existed (stage 5, the quality of the extractions).</summary>
    public static string Example(string mark) => NormalizeMark(mark) + "N";

    /// <summary>Citations written together (#46#781), separated by a space: the second one, after a digit, is not a citation. A small
    /// model wrote them so in an extraction (stage 5).</summary>
    public static string SeparateGlued(string text, string mark = DefaultMark)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? "";
        // Each pass separates the first of each run (#12#13#14 → #12 #13#14): the next one is a citation only once separated.
        var m = Regex.Escape(NormalizeMark(mark));
        string previous;
        do
        {
            previous = text;
            text = Regex.Replace(text, $@"(?<=(?<![\w&#/]){m}[1-9][0-9]{{0,8}})(?={m}[1-9])", " ", RegexOptions.IgnoreCase);
        }
        while (text != previous);
        return text;
    }

    /// <summary>The numbers of the notes a text (Markdown or plain) cites with #123, each once (KNote Atlas, stage 2: the citations
    /// from other notes of the selection of a summary). Not in its links.</summary>
    public static HashSet<int> CitedNumbers(string text, string mark = DefaultMark) => new(Citations(text, mark));

    /// <summary>Every citation #123 of a text (Markdown or plain), in order and repeated as often as it is written (KNote Atlas, stage
    /// 3b: the suggested relations @Mentions, RelationSuggestionRules). Not in its links.</summary>
    public static List<int> Citations(string text, string mark = DefaultMark)
    {
        var numbers = new List<int>();
        if (string.IsNullOrEmpty(text) || !text.Contains('#'))
            return numbers;
        foreach (Match match in CitationOf(mark).Matches(MarkdownLink.Replace(text, " ")))
            if (int.TryParse(match.Groups[1].Value, out var number))
                numbers.Add(number);
        return numbers;
    }

    /// <summary>Every citation #123 of an HTML, in order, only where Link would link it: in its text, not inside a tag, a link or code.</summary>
    public static List<int> CitationsInHtml(string html, string mark = DefaultMark)
    {
        var numbers = new List<int>();
        Link(html, number =>
        {
            numbers.Add(number);
            return "";
        }, mark);
        return numbers;
    }

    /// <summary>A text (Markdown or plain) with each citation #123 replaced by what replace gives for its number and text (KNote
    /// Atlas, stage 2, 2.6: SummaryCitationRules).</summary>
    public static string ReplaceCitations(string text, Func<int, string, string> replace, string mark = DefaultMark)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('#'))
            return text;
        return CitationOf(mark).Replace(text, match => replace(int.Parse(match.Groups[1].Value), match.Value));
    }

    public static string Link(string html, Func<int, string> url, string mark = DefaultMark)
    {
        if (string.IsNullOrEmpty(html) || !html.Contains('#'))
            return html;
        var citation = CitationOf(mark);

        var result = new StringBuilder(html.Length + 64);
        var skipped = 0;
        var position = 0;
        while (position < html.Length)
        {
            var tag = html.IndexOf('<', position);
            var textEnd = tag < 0 ? html.Length : tag;
            var text = html.Substring(position, textEnd - position);
            result.Append(skipped > 0 ? text : LinkText(text, url, citation));
            if (tag < 0)
                break;

            var tagEnd = FindTagEnd(html, tag);
            UpdateSkipped(html, tag, tagEnd, ref skipped);
            result.Append(html, tag, tagEnd - tag);
            position = tagEnd;
        }
        return result.ToString();
    }

    /// <summary>The link of a citation in ClientWin's views, which stop the navigation to it (TryGetDesktopNumber).</summary>
    public static string DesktopUrl(int noteNumber) => DesktopScheme + noteNumber;

    public static string LinkForDesktop(string html, string mark = DefaultMark) => Link(html, DesktopUrl, mark);

    public static bool TryGetDesktopNumber(string url, out int noteNumber)
    {
        noteNumber = 0;
        return url != null && url.StartsWith(DesktopScheme, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(url.Substring(DesktopScheme.Length), out noteNumber);
    }

    private static Regex CitationOf(string mark) =>
        CitationPatterns.GetOrAdd(NormalizeMark(mark), m => new Regex(
            @"(?<![\w&#/])" + Regex.Escape(m) + @"([1-9][0-9]{0,8})(?![\w-])", RegexOptions.Compiled | RegexOptions.IgnoreCase));

    private static string LinkText(string text, Func<int, string> url, Regex citation) =>
        citation.Replace(text, match =>
        {
            var number = int.Parse(match.Groups[1].Value);
            return $"<a class=\"{LinkClass}\" href=\"{url(number)}\" data-note-number=\"{number}\">{match.Value}</a>";
        });

    // Where what starts at '<' ends: a comment, or a tag, where a '>' inside an attribute's quotes does not end it.
    private static int FindTagEnd(string html, int start)
    {
        if (string.CompareOrdinal(html, start, "<!--", 0, 4) == 0)
        {
            var commentEnd = html.IndexOf("-->", start, StringComparison.Ordinal);
            return commentEnd < 0 ? html.Length : commentEnd + 3;
        }

        char? quote = null;
        for (var i = start + 1; i < html.Length; i++)
        {
            var c = html[i];
            if (quote != null)
            {
                if (c == quote)
                    quote = null;
            }
            else if (c == '"' || c == '\'')
                quote = c;
            else if (c == '>')
                return i + 1;
        }
        return html.Length;
    }

    private static void UpdateSkipped(string html, int start, int end, ref int skipped)
    {
        var closing = start + 1 < html.Length && html[start + 1] == '/';
        var nameStart = start + (closing ? 2 : 1);
        var nameEnd = nameStart;
        while (nameEnd < end && char.IsLetterOrDigit(html[nameEnd]))
            nameEnd++;
        if (!SkippedElements.Contains(html.Substring(nameStart, nameEnd - nameStart)))
            return;

        if (closing)
            skipped = Math.Max(0, skipped - 1);
        else if (html[end - 1] != '>' || html[end - 2] != '/')
            skipped++;
    }
}
