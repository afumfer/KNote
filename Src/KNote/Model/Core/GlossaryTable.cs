using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The glossary of a repository (KNote Atlas, chapter 20): a note with a Markdown table «Term | Meaning | Also written as»
/// (the variants separated by commas). Parse reads it and tells the problems of its rows; Find gives the terms that appear
/// in some texts (the conversation), in the order they first appear, comparing without case nor accents and by whole
/// word, also by their variants (D7: the AI only receives those).
/// </summary>
public static class GlossaryTable
{
    public const int MaxTerms = 30;

    public const string Template =
        "<!-- The glossary of the repository (KNote Atlas): its terms, acronyms and proper names. The AI only receives " +
        "the terms that appear in what it reads. One row per term: the term, what it means and, optionally, other ways " +
        "of writing it separated by commas. Write in your own language. -->\n" +
        "\n" +
        "| Term | Meaning | Also written as |\n" +
        "|---|---|---|\n";

    /// <summary>The terms of the note's table (the first one in the text) and the problems of its rows. Row is from 1, without the header.</summary>
    public static (List<GlossaryTermDto> Terms, List<string> Issues) Parse(string markdown)
    {
        var terms = new List<GlossaryTermDto>();
        var issues = new List<string>();
        var seen = new Dictionary<string, int>();

        foreach (var (row, cells) in MarkdownTable.Rows(markdown))
        {
            var term = cells.ElementAtOrDefault(0) ?? "";
            var meaning = cells.ElementAtOrDefault(1) ?? "";
            var variants = (cells.ElementAtOrDefault(2) ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (term.Length == 0)
            {
                issues.Add(string.Format(KntTexts.GlossaryTable_RowWithoutATerm, row));
                continue;
            }
            if (meaning.Length == 0)
            {
                issues.Add(string.Format(KntTexts.GlossaryTable_RowHasNoMeaning, row, term));
                continue;
            }
            var key = Normalize(term);
            if (seen.TryGetValue(key, out var first))
            {
                issues.Add(string.Format(KntTexts.GlossaryTable_RowIsRepeatedRow, row, term, first));
                continue;
            }
            seen[key] = row;
            terms.Add(new GlossaryTermDto { Row = row, Term = term, Meaning = meaning, AlsoWrittenAs = variants });
        }

        return (terms, issues);
    }

    /// <summary>
    /// The terms that appear in the texts (by their term or a variant), in the order they first appear in them (the texts
    /// in their order: a conversation from its first prompt), at most max. A conversation that grows only adds terms at
    /// the end.
    /// </summary>
    public static List<GlossaryTermDto> Find(IEnumerable<GlossaryTermDto> terms, IEnumerable<string> texts, int max = MaxTerms)
    {
        var text = Normalize(string.Join("\n", texts ?? Enumerable.Empty<string>()));
        if (text.Length == 0)
            return new List<GlossaryTermDto>();

        return terms
            .Select(t => (Term: t, At: new[] { t.Term }.Concat(t.AlsoWrittenAs ?? new List<string>())
                .Select(form => FirstWholeWord(text, Normalize(form)))
                .Where(at => at >= 0)
                .DefaultIfEmpty(-1)
                .Min()))
            .Where(t => t.At >= 0)
            .OrderBy(t => t.At)
            .ThenBy(t => t.Term.Row)
            .Take(max)
            .Select(t => t.Term)
            .ToList();
    }

    /// <summary>
    /// The terms that appear in each text (by their term or a variant), with the keys of the texts they appear in, in their order
    /// (KNote Atlas, stage 2, 2.6: the index by concepts of a summary, with the notes as keys). Only the terms that appear.
    /// </summary>
    public static List<(GlossaryTermDto Term, List<T> Keys)> KeysPerTerm<T>(IEnumerable<GlossaryTermDto> terms, IEnumerable<(T Key, string Text)> texts)
    {
        var normalized = (texts ?? Enumerable.Empty<(T, string)>()).Select(t => (t.Key, Text: Normalize(t.Text))).Where(t => t.Text.Length > 0).ToList();
        return (terms ?? Enumerable.Empty<GlossaryTermDto>())
            .Select(term =>
            {
                var forms = new[] { term.Term }.Concat(term.AlsoWrittenAs ?? new List<string>()).Select(Normalize).Where(f => f.Length > 0).ToList();
                return (Term: term, Keys: normalized.Where(t => forms.Any(f => FirstWholeWord(t.Text, f) >= 0)).Select(t => t.Key).ToList());
            })
            .Where(t => t.Keys.Count > 0)
            .ToList();
    }

    /// <summary>
    /// The text of the glossary with a row for a new term after the last one of its table (stage 5, K23; without a table, one at the end): the
    /// rest as it is. Null if the term is in the table already, as a term or as a variant; its variants that are there are left out.
    /// </summary>
    public static string Append(string markdown, GlossaryTermDto term)
    {
        var text = markdown ?? "";
        var known = RowForms(text).SelectMany(r => r.Forms).ToHashSet();
        if (!known.Add(Normalize(term.Term)))
            return null;
        var variants = (term.AlsoWrittenAs ?? new List<string>()).Where(v => Normalize(v).Length > 0 && known.Add(Normalize(v)));
        var row = $"| {Cell(term.Term)} | {Cell(term.Meaning)} | {Cell(string.Join(", ", variants))} |".Replace("|  |", "| |");

        var newLine = text.Length == 0 || text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = text.Split('\n').ToList();
        var (start, end) = TableLines(lines);
        if (start < 0)
            return (text.Trim().Length == 0 ? "" : text.TrimEnd() + newLine + newLine) +
                $"| Term | Meaning | Also written as |{newLine}|---|---|---|{newLine}{row}{newLine}";
        // Only the header: without its separator, Markdown doesn't show a table.
        if (start == end)
            row = "|---|---|---|" + newLine + row;
        var ending = newLine == "\r\n" ? "\r" : "";
        if (end == lines.Count - 1)
            lines[end] = lines[end].TrimEnd('\r') + ending;
        lines.InsertRange(end + 1, (row + (end == lines.Count - 1 ? "" : newLine)).TrimEnd('\n').Split('\n'));
        return string.Join("\n", lines);
    }

    /// <summary>
    /// The text of the glossary with another way of writing a term, in the cell «Also written as» of its row (found by the term or by a
    /// variant): its term, its meaning and the other rows as they are. Null if there is no row of that term.
    /// </summary>
    public static string AddVariant(string markdown, string term, string variant)
    {
        var text = markdown ?? "";
        var rows = RowForms(text);
        var at = rows.FindIndex(r => r.Forms.Contains(Normalize(term)));
        if (at < 0)
            return null;
        if (rows[at].Forms.Contains(Normalize(variant)))
            return text;

        var lines = text.Split('\n');
        var line = lines[rows[at].Line];
        var ending = line.EndsWith('\r') ? "\r" : "";
        line = line.TrimEnd();
        var pipes = new List<int>();
        for (var i = 0; i < line.Length; i++)
            if (line[i] == '|' && (i == 0 || line[i - 1] != '\\'))
                pipes.Add(i);
        if (pipes.Count < 4 && !(pipes.Count == 3 && pipes[2] < line.Length - 1))
            // A row of two cells: the third one added.
            line = (pipes.Count == 3 ? line : line + " |") + $" {Cell(variant)} |";
        else
        {
            var from = pipes[2] + 1;
            var to = pipes.Count > 3 ? pipes[3] : line.Length;
            var cell = line[from..to].Trim().TrimEnd(',');
            line = line[..from] + $" {(cell.Length == 0 ? "" : cell + ", ")}{Cell(variant)} " + (pipes.Count > 3 ? line[to..] : "|");
        }
        lines[rows[at].Line] = line + ending;
        return string.Join("\n", lines);
    }

    /// <summary>Whether a term, or a variant, is in the table of the glossary.</summary>
    public static bool Has(string markdown, string term) => RowForms(markdown ?? "").Any(r => r.Forms.Contains(Normalize(term)));

    // The rows of the table (MarkdownTable.Rows) with the line of the text each one is in and its term and variants, normalized.
    private static List<(int Line, HashSet<string> Forms)> RowForms(string text)
    {
        var lines = text.Split('\n').ToList();
        var (start, end) = TableLines(lines);
        var rows = new List<(int, HashSet<string>)>();
        for (var i = start + 1; start >= 0 && i <= end; i++)
        {
            var cells = MarkdownTable.Cells(lines[i].Trim());
            var forms = new[] { cells.ElementAtOrDefault(0) }.Concat((cells.ElementAtOrDefault(2) ?? "").Split(','))
                .Select(Normalize).Where(f => f.Length > 0).ToHashSet();
            if (forms.Count > 0 && !MarkdownTable.IsSeparator(cells))
                rows.Add((i, forms));
        }
        return rows;
    }

    // The first and the last line of the first table of the text; -1, none.
    private static (int Start, int End) TableLines(List<string> lines)
    {
        var start = lines.FindIndex(l => l.TrimStart().StartsWith('|'));
        var end = start;
        while (end >= 0 && end + 1 < lines.Count && lines[end + 1].TrimStart().StartsWith('|'))
            end++;
        return (start, end);
    }

    // A text in a cell: in one line, with its pipes escaped.
    private static string Cell(string text) =>
        string.Join(" ", (text ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('\\').Replace("|", "\\|");

    /// <summary>Whether the form appears as a whole word in a text (both already normalized).</summary>
    public static bool HasWord(string normalizedText, string normalizedForm) => FirstWholeWord(normalizedText ?? "", normalizedForm ?? "") >= 0;

    // Lower case and without accents (á → a, ñ → n).
    public static string Normalize(string value)
    {
        var decomposed = (value ?? "").Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var text = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                text.Append(c);
        return text.ToString().Normalize(NormalizationForm.FormC);
    }

    // Where the form appears first with no letter or digit just before or after it; -1, nowhere.
    private static int FirstWholeWord(string text, string form)
    {
        if (form.Length == 0)
            return -1;
        var at = text.IndexOf(form, StringComparison.Ordinal);
        while (at >= 0)
        {
            var before = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
            var end = at + form.Length;
            var after = end >= text.Length || !char.IsLetterOrDigit(text[end]);
            if (before && after)
                return at;
            at = text.IndexOf(form, at + 1, StringComparison.Ordinal);
        }
        return -1;
    }
}

/// <summary>
/// The rows of the first Markdown table of a text, as their cells (an escaped pipe, \|, is part of a cell): without the
/// header and the separator rows, nor the empty ones. Row is from 1, without the header.
/// </summary>
public static class MarkdownTable
{
    public static IEnumerable<(int Row, List<string> Cells)> Rows(string markdown)
    {
        var row = 0;
        var inTable = false;
        var headerSeen = false;

        foreach (var rawLine in (markdown ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.Trim();
            if (!line.StartsWith('|'))
            {
                if (inTable)
                    yield break; // the first table only
                continue;
            }
            inTable = true;

            var cells = Cells(line);
            if (!headerSeen)
            {
                headerSeen = true;
                continue;
            }
            if (IsSeparator(cells))
                continue; // the separator row

            row++;
            if (cells.All(c => c.Length == 0))
                continue;
            yield return (row, cells);
        }
    }

    /// <summary>The row of dashes between the header and the others.</summary>
    public static bool IsSeparator(List<string> cells) => cells.Count > 0 && cells.All(c => c.Length > 0 && c.All(ch => ch is '-' or ':' or ' '));

    public static List<string> Cells(string line)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '\\' && i + 1 < line.Length && line[i + 1] == '|')
            {
                cell.Append('|');
                i++;
            }
            else if (c == '|')
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
            }
            else
                cell.Append(c);
        }
        cells.Add(cell.ToString().Trim());

        // A row starts (and usually ends) with a pipe: the empty cells outside them are not cells.
        if (cells.Count > 0 && cells[0].Length == 0)
            cells.RemoveAt(0);
        if (cells.Count > 0 && cells[^1].Length == 0 && line.EndsWith('|') && !line.EndsWith("\\|"))
            cells.RemoveAt(cells.Count - 1);
        return cells;
    }
}
