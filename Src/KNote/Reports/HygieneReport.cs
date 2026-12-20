using System.Text;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Reports.Resources;
using KNote.Service.Core;

namespace KNote.Reports;

// Printable report of what could be tidied up in a repository (KNote Atlas, stage 6, L10-L12; HygieneRules): the same the assistant
// gives, without the AI and with the whole lists. The number of a note is a link: noteUrl says where it goes in each app.
public static class HygieneReport
{
    public static string Title => ReportTexts.Hygiene_Title;

    public static async Task<Result<ReportDocument>> CreateAsync(IKntService service, string repository, Func<int, string> noteUrl, DateTime generatedAt)
    {
        var result = new Result<ReportDocument>();
        var hygiene = await service.Notes.GetHygieneReportAsync(int.MaxValue);
        if (hygiene.IsValid)
            result.Entity = Build(hygiene.Entity, repository, noteUrl, generatedAt);
        else
        {
            result.AddErrors(hygiene);
            result.NotAuthorized = hygiene.NotAuthorized;
        }
        return result;
    }

    public static ReportDocument Build(HygieneReportDto hygiene, string repository, Func<int, string> noteUrl, DateTime generatedAt)
    {
        ArgumentNullException.ThrowIfNull(hygiene);
        ArgumentNullException.ThrowIfNull(noteUrl);

        var body = new StringBuilder();

        Section(body, ReportTexts.Hygiene_PossibleDuplicates, hygiene.DuplicatesCount, ReportTexts.Hygiene_PossibleDuplicatesHelp,
            HygieneRules.SuggestionsWarning(hygiene.SuggestionsOn, hygiene.SuggestionsComplete),
            [(ReportTexts.Field_Similarity, 12), (ReportTexts.Field_Note, 44), (ReportTexts.Hygiene_OtherNote, 44)],
            hygiene.Duplicates.Select(p => new[] { p.Similarity.ToString("0.00"), Note(p.Note, noteUrl, details: true), Note(p.OtherNote, noteUrl, details: true) }));

        Section(body, ReportTexts.Hygiene_ShortForgotten, hygiene.ForgottenNotesCount,
            string.Format(ReportTexts.Hygiene_ShortForgottenHelp, HygieneRules.ShortNoteCharacters, HygieneRules.ForgottenMonths),
            null, [(ReportTexts.Field_Note, 44), (ReportTexts.Field_Folder, 32), (ReportTexts.Field_Modified, 12), (ReportTexts.Hygiene_Characters, 12)],
            hygiene.ForgottenNotes.Select(n => new[] { Note(n, noteUrl), ReportHtml.Encode(n.FolderPath), n.ModificationDateTime.ToString("d"), n.Characters.ToString() }));

        Section(body, ReportTexts.Hygiene_LonelyFolders, hygiene.FoldersCount, ReportTexts.Hygiene_WithoutSubfolders,
            null, [(ReportTexts.Field_Folder, 50), (ReportTexts.Hygiene_ItsOnlyNote, 50)],
            hygiene.Folders.Select(f => new[]
            {
                ReportHtml.Encode(f.Path),
                f.Notes == 0 ? Muted(ReportTexts.Hygiene_Empty) : f.Note == null ? Muted(ReportTexts.Hygiene_SystemNote) : Note(f.Note, noteUrl)
            }));

        Section(body, ReportTexts.Hygiene_LostFiles, hygiene.FilesChecked ? hygiene.MissingFilesCount : null, ReportTexts.Hygiene_LostFilesHelp,
            HygieneRules.FilesWarning(hygiene.FilesChecked, hygiene.MissingFilesCount, hygiene.FilesCount),
            [(ReportTexts.Hygiene_File, 40), (ReportTexts.Field_Note, 60)],
            hygiene.MissingFiles.Select(f => new[] { ReportHtml.Encode(f.Name), Note(f.Note, noteUrl, details: true) }));

        var report = new ReportDocument
        {
            Title = Title,
            Heading = repository ?? "",
            GeneratedAt = generatedAt,
            FileNameBase = string.IsNullOrWhiteSpace(repository) ? Title : $"{Title} - {repository}",
            BodyHtml = body.ToString()
        };
        report.Meta.Add(new ReportMetaItem(ReportTexts.Field_Generated, generatedAt.ToString("g")));
        return report;
    }

    // count null: it could not be checked (the warning says why).
    private static void Section(StringBuilder body, string title, int? count, string help, string warning, (string Header, int Percent)[] columns,
        IEnumerable<string[]> rows)
    {
        body.AppendLine($"<section class=\"knt-section\"><h2>{ReportHtml.Encode(title)}<span class=\"knt-count\">{count?.ToString() ?? "?"}</span></h2>");
        body.AppendLine($"<p class=\"knt-muted\">{ReportHtml.Encode(help)}</p>");
        if (warning != null)
            body.AppendLine($"<p class=\"knt-notice\">{ReportHtml.Encode(warning)}</p>");
        if (count == 0)
            body.AppendLine($"<p class=\"knt-empty\">{ReportHtml.Encode(ReportTexts.Hygiene_NothingFound)}</p>");
        else if (count > 0)
        {
            body.AppendLine("<table class=\"knt-grid\">");
            body.AppendLine($"<colgroup>{string.Concat(columns.Select(c => $"<col style=\"width:{c.Percent}%\">"))}</colgroup>");
            body.AppendLine($"<thead><tr>{string.Concat(columns.Select(c => $"<th>{ReportHtml.Encode(c.Header)}</th>"))}</tr></thead>");
            body.AppendLine("<tbody>");
            foreach (var row in rows)
                body.AppendLine($"<tr>{string.Concat(row.Select(cell => $"<td>{cell}</td>"))}</tr>");
            body.AppendLine("</tbody></table>");
        }
        body.AppendLine("</section>");
    }

    private static string Muted(string text) => $"<span class=\"knt-muted\">{ReportHtml.Encode(text)}</span>";

    private static string Note(HygieneNoteDto note, Func<int, string> noteUrl, bool details = false)
    {
        if (note == null)
            return "";
        var html = $"<a href=\"{ReportHtml.Encode(noteUrl(note.NoteNumber))}\">#{note.NoteNumber}</a> {ReportHtml.Encode(note.Topic)}";
        return details ? $"{html}<br><span class=\"knt-muted\">{ReportHtml.Encode(note.FolderPath)} · {note.ModificationDateTime:d}</span>" : html;
    }
}
