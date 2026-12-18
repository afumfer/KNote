using System.Text;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;

namespace KNote.Reports;

// Printable report of what could be tidied up in a repository (KNote Atlas, stage 6, L10-L12; HygieneRules): the same the assistant
// gives, without the AI and with the whole lists. The number of a note is a link: noteUrl says where it goes in each app.
public static class HygieneReport
{
    public const string Title = "Repository hygiene";

    public static async Task<Result<ReportDocument>> CreateAsync(IKntService service, string repository, Func<int, string> noteUrl, DateTime generatedAt)
    {
        var result = new Result<ReportDocument>();
        var hygiene = await service.Notes.GetHygieneReportAsync(int.MaxValue);
        if (hygiene.IsValid)
            result.Entity = Build(hygiene.Entity, repository, noteUrl, generatedAt);
        else
        {
            result.AddListErrorMessage(hygiene.ListErrorMessage);
            result.NotAuthorized = hygiene.NotAuthorized;
        }
        return result;
    }

    public static ReportDocument Build(HygieneReportDto hygiene, string repository, Func<int, string> noteUrl, DateTime generatedAt)
    {
        ArgumentNullException.ThrowIfNull(hygiene);
        ArgumentNullException.ThrowIfNull(noteUrl);

        var body = new StringBuilder();

        Section(body, "Possible duplicates", hygiene.DuplicatesCount,
            "Pairs of notes that say almost the same; they may also be two versions or a translation. «Dismiss», in the tab «Trace notes» of either " +
            "note, takes a pair out of this list.",
            HygieneRules.SuggestionsWarning(hygiene.SuggestionsOn, hygiene.SuggestionsComplete),
            [("Similarity", 12), ("Note", 44), ("Other note", 44)],
            hygiene.Duplicates.Select(p => new[] { p.Similarity.ToString("0.00"), Note(p.Note, noteUrl, details: true), Note(p.OtherNote, noteUrl, details: true) }));

        Section(body, "Short forgotten notes", hygiene.ForgottenNotesCount,
            $"Less than {HygieneRules.ShortNoteCharacters} characters, without files, tasks or alarms that are on, and not modified for {HygieneRules.ForgottenMonths} months.",
            null, [("Note", 44), ("Folder", 32), ("Modified", 12), ("Characters", 12)],
            hygiene.ForgottenNotes.Select(n => new[] { Note(n, noteUrl), ReportHtml.Encode(n.FolderPath), n.ModificationDateTime.ToString("d"), n.Characters.ToString() }));

        Section(body, "Folders with nothing or only one note", hygiene.FoldersCount, "Without subfolders.",
            null, [("Folder", 50), ("Its only note", 50)],
            hygiene.Folders.Select(f => new[]
            {
                ReportHtml.Encode(f.Path),
                f.Notes == 0 ? "<span class=\"knt-muted\">Empty</span>" : f.Note == null ? "<span class=\"knt-muted\">A note of the system</span>" : Note(f.Note, noteUrl)
            }));

        Section(body, "Lost files", hygiene.FilesChecked ? hygiene.MissingFilesCount : null,
            "Files that their note still lists but that are not in the resources folder. Copy them there from a backup or, if there is none, attach them " +
            "again or delete them from their note.",
            HygieneRules.FilesWarning(hygiene.FilesChecked, hygiene.MissingFilesCount, hygiene.FilesCount),
            [("File", 40), ("Note", 60)],
            hygiene.MissingFiles.Select(f => new[] { ReportHtml.Encode(f.Name), Note(f.Note, noteUrl, details: true) }));

        var report = new ReportDocument
        {
            Title = Title,
            Heading = repository ?? "",
            GeneratedAt = generatedAt,
            FileNameBase = string.IsNullOrWhiteSpace(repository) ? Title : $"{Title} - {repository}",
            BodyHtml = body.ToString()
        };
        report.Meta.Add(new ReportMetaItem("Generated", generatedAt.ToString("g")));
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
            body.AppendLine("<p class=\"knt-empty\">Nothing found.</p>");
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

    private static string Note(HygieneNoteDto note, Func<int, string> noteUrl, bool details = false)
    {
        if (note == null)
            return "";
        var html = $"<a href=\"{ReportHtml.Encode(noteUrl(note.NoteNumber))}\">#{note.NoteNumber}</a> {ReportHtml.Encode(note.Topic)}";
        return details ? $"{html}<br><span class=\"knt-muted\">{ReportHtml.Encode(note.FolderPath)} · {note.ModificationDateTime:d}</span>" : html;
    }
}
