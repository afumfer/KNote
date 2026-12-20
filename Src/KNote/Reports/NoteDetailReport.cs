using System.Globalization;
using System.Text;
using KNote.Model.Dto;
using KNote.Reports.Resources;

namespace KNote.Reports;

// Printable report with everything about one note (NoteDetailReportData): properties, description,
// extended attributes, resources (with image thumbnails), tasks and trace notes. Portrait. Never shows
// the note's script, its attributes' scripts or its alarms.
public static class NoteDetailReport
{
    public static string Title => ReportTexts.Detail_Title;

    private const string None = "—";

    public static ReportDocument Build(NoteDetailReportData data, DateTime generatedAt)
    {
        ArgumentNullException.ThrowIfNull(data);
        var note = data.Note;
        var isNew = note.NoteId == Guid.Empty;

        var report = new ReportDocument
        {
            Title = Title,
            Heading = string.IsNullOrWhiteSpace(note.Topic) ? ReportTexts.Report_NoTopic : note.Topic,
            Subheading = string.IsNullOrWhiteSpace(data.FolderPath) ? null : data.FolderPath,
            Orientation = ReportOrientation.Portrait,
            GeneratedAt = generatedAt,
            FileNameBase = isNew ? string.Format(ReportTexts.Detail_FileNameNew, note.Topic) : string.Format(ReportTexts.Detail_FileName, note.NoteNumber, note.Topic)
        };

        report.Meta.Add(new ReportMetaItem(ReportTexts.Detail_NoteNumber, isNew ? ReportTexts.Detail_New : $"#{note.NoteNumber}"));
        report.Meta.Add(new ReportMetaItem(ReportTexts.Detail_FolderNumber, note.FolderDto != null ? $"#{note.FolderDto.FolderNumber}" : None));
        if (!string.IsNullOrWhiteSpace(data.Repository))
            report.Meta.Add(new ReportMetaItem(ReportTexts.Field_Repository, data.Repository));
        report.Meta.Add(new ReportMetaItem(ReportTexts.Field_Generated, generatedAt.ToString("g")));

        var body = new StringBuilder();

        if (isNew)
            body.AppendLine($"<p class=\"knt-notice\"><span class=\"knt-badge knt-warning\">{ReportHtml.Encode(ReportTexts.Detail_NewNote)}</span> {ReportHtml.Encode(ReportTexts.Detail_NewNoteNotice)}</p>");
        else if (data.UnsavedChanges)
            body.AppendLine($"<p class=\"knt-notice\"><span class=\"knt-badge knt-warning\">{ReportHtml.Encode(ReportTexts.Detail_UnsavedChanges)}</span> {ReportHtml.Encode(ReportTexts.Detail_UnsavedChangesNotice)}</p>");

        AppendProperties(body, data);
        AppendDescription(body, data);
        AppendAttributes(body, note);
        AppendResources(body, data.Resources);
        AppendTasks(body, data.Tasks);
        AppendTraceNotes(body, data);

        report.BodyHtml = body.ToString();
        return report;
    }

    private static void AppendProperties(StringBuilder body, NoteDetailReportData data)
    {
        var note = data.Note;
        var isNew = note.NoteId == Guid.Empty;

        body.AppendLine($"<section class=\"knt-section\"><h2>{ReportHtml.Encode(ReportTexts.Detail_Properties)}</h2><dl class=\"knt-fields\">");
        // Two label/value pairs per line (see .knt-fields): kept in related pairs.
        Field(body, ReportTexts.Field_Folder, string.IsNullOrWhiteSpace(data.FolderPath) ? None : data.FolderPath);
        // Without a type, NoteTypeDto is the DTO's own placeholder ("(Enter new type note name)").
        Field(body, ReportTexts.Field_NoteType, note.NoteTypeId == null ? null : note.NoteTypeDto?.Name);
        Field(body, ReportTexts.Field_Tags, note.Tags);
        Field(body, ReportTexts.Field_Status, note.InternalTags);
        Field(body, ReportTexts.Field_Created, isNew ? None : note.CreationDateTime.ToString("g"));
        Field(body, ReportTexts.Field_Modified, isNew ? None : note.ModificationDateTime.ToString("g"));
        Field(body, ReportTexts.Field_Priority, note.Priority.ToString());
        body.AppendLine("</dl></section>");
    }

    private static void AppendDescription(StringBuilder body, NoteDetailReportData data)
    {
        body.AppendLine($"<section class=\"knt-section\"><h2>{ReportHtml.Encode(ReportTexts.Field_Description)}</h2>");
        if (!string.IsNullOrEmpty(data.DescriptionUrl))
            body.AppendLine($"<p>{ReportHtml.WebPage(data.DescriptionUrl)}</p>");
        else if (!string.IsNullOrWhiteSpace(data.DescriptionHtml))
            body.AppendLine($"<div class=\"knt-content\">{data.DescriptionHtml}</div>");
        else
            Empty(body, ReportTexts.Detail_NoDescription);
        body.AppendLine("</section>");
    }

    private static void AppendAttributes(StringBuilder body, NoteDto note)
    {
        var attributes = note.KAttributesDto?.OrderBy(a => a.Order).ToList() ?? new List<NoteKAttributeDto>();

        SectionStart(body, ReportTexts.Detail_Attributes, attributes.Count);
        if (attributes.Count == 0)
        {
            Empty(body, ReportTexts.Detail_NoAttributes, closeSection: true);
            return;
        }

        body.AppendLine("<table class=\"knt-grid\"><colgroup><col style=\"width:35%\"><col style=\"width:65%\"></colgroup>");
        body.AppendLine($"<thead><tr>{Th(ReportTexts.Field_Attribute)}{Th(ReportTexts.Detail_Value)}</tr></thead><tbody>");
        foreach (var attribute in attributes)
            body.AppendLine($"<tr><td class=\"knt-topic\">{ReportHtml.Encode(attribute.Name)}</td><td>{TextOrNone(attribute.Value)}</td></tr>");
        body.AppendLine("</tbody></table></section>");
    }

    private static void AppendResources(StringBuilder body, List<NoteDetailResource> resources)
    {
        SectionStart(body, ReportTexts.Detail_Resources, resources.Count);
        if (resources.Count == 0)
        {
            Empty(body, ReportTexts.Detail_NoResources, closeSection: true);
            return;
        }

        body.AppendLine("<div class=\"knt-cards\">");
        foreach (var resource in resources)
        {
            body.AppendLine("<div class=\"knt-card\">");
            if (!string.IsNullOrEmpty(resource.ThumbnailSrc))
                body.AppendLine($"<div class=\"knt-thumb\"><img src=\"{ReportHtml.Encode(resource.ThumbnailSrc)}\" alt=\"{ReportHtml.Encode(resource.Name)}\"></div>");
            else
                body.AppendLine($"<div class=\"knt-thumb knt-file\"><span>{ReportHtml.Encode(FileKind(resource))}</span></div>");
            body.AppendLine($"<div class=\"knt-card-title\">{ReportHtml.Encode(resource.Name)}</div>");
            body.AppendLine($"<div class=\"knt-card-meta\">{ReportHtml.Encode(resource.FileType)}</div>");
            if (!string.IsNullOrWhiteSpace(resource.Description))
                body.AppendLine($"<div class=\"knt-card-text\">{ReportHtml.Encode(resource.Description)}</div>");
            body.AppendLine("</div>");
        }
        body.AppendLine("</div></section>");
    }

    private static void AppendTasks(StringBuilder body, List<NoteDetailTask> tasks)
    {
        SectionStart(body, ReportTexts.Detail_Tasks, tasks.Count);
        if (tasks.Count == 0)
        {
            Empty(body, ReportTexts.Detail_NoTasks, closeSection: true);
            return;
        }

        body.AppendLine("<table class=\"knt-grid\"><colgroup><col style=\"width:44%\"><col style=\"width:15%\"><col style=\"width:23%\"><col style=\"width:18%\"></colgroup>");
        body.AppendLine($"<thead><tr>{Th(ReportTexts.Detail_Task)}{Th(ReportTexts.Detail_Responsible)}{Th(ReportTexts.Detail_Dates)}{Th(ReportTexts.Detail_Effort)}</tr></thead><tbody>");
        foreach (var item in tasks)
        {
            var task = item.Task;
            var status = task.Resolved
                ? $"<span class=\"knt-badge knt-success\">{ReportHtml.Encode(ReportTexts.Detail_Resolved)}</span>"
                : $"<span class=\"knt-badge\">{ReportHtml.Encode(ReportTexts.Detail_Pending)}</span>";

            body.Append("<tr><td>");
            body.Append($"<div class=\"knt-task-head\">{status} <span class=\"knt-muted\">{ReportHtml.Encode(string.Format(ReportTexts.Detail_PriorityN, task.Priority))}</span></div>");
            if (!string.IsNullOrWhiteSpace(task.Tags))
                body.Append($"<div class=\"knt-topic\">{ReportHtml.Encode(task.Tags)}</div>");
            if (!string.IsNullOrWhiteSpace(item.DescriptionHtml))
                body.Append($"<div class=\"knt-content knt-small\">{item.DescriptionHtml}</div>");
            body.Append($"</td><td>{TextOrNone(task.UserFullName)}</td><td class=\"knt-small\">");
            body.Append(DateLine(ReportTexts.Detail_Start, task.StartDate) + DateLine(ReportTexts.Detail_End, task.EndDate)
                + DateLine(ReportTexts.Detail_ExpectedStart, task.ExpectedStartDate) + DateLine(ReportTexts.Detail_ExpectedEnd, task.ExpectedEndDate));
            body.Append("</td><td class=\"knt-small\">");
            body.Append(NumberLine(ReportTexts.Detail_Estimated, task.EstimatedTime) + NumberLine(ReportTexts.Detail_Spent, task.SpentTime)
                + NumberLine(ReportTexts.Detail_Difficulty, task.DifficultyLevel));
            body.AppendLine("</td></tr>");
        }
        body.AppendLine("</tbody></table></section>");
    }

    private static void AppendTraceNotes(StringBuilder body, NoteDetailReportData data)
    {
        SectionStart(body, ReportTexts.Detail_TraceNotes, data.TraceNotesFrom.Count + data.TraceNotesTo.Count);
        AppendTraceTable(body, ReportTexts.Detail_TraceNotesFrom, data.TraceNotesFrom);
        AppendTraceTable(body, ReportTexts.Detail_TraceNotesTo, data.TraceNotesTo);
        body.AppendLine("</section>");
    }

    private static void AppendTraceTable(StringBuilder body, string title, List<TraceNoteRow> rows)
    {
        body.AppendLine($"<h3>{ReportHtml.Encode(title)}</h3>");
        if (rows.Count == 0)
        {
            Empty(body, ReportTexts.Detail_None);
            return;
        }

        body.AppendLine("<table class=\"knt-grid\"><colgroup><col style=\"width:10%\"><col style=\"width:42%\"><col style=\"width:18%\"><col style=\"width:14%\"><col style=\"width:8%\"><col style=\"width:8%\"></colgroup>");
        body.AppendLine($"<thead><tr>{Th(ReportTexts.Detail_Number, right: true)}{Th(ReportTexts.Field_Topic)}{Th(ReportTexts.Field_Tags)}{Th(ReportTexts.Detail_Type)}" +
            $"{Th(ReportTexts.Detail_Order, right: true)}{Th(ReportTexts.Detail_Weight, right: true)}</tr></thead><tbody>");
        foreach (var row in rows)
            body.AppendLine($"<tr><td class=\"knt-right knt-nowrap\">{ReportHtml.Encode(row.Number)}</td><td class=\"knt-topic\">{ReportHtml.Encode(row.Topic)}</td>" +
                $"<td class=\"knt-muted\">{ReportHtml.Encode(row.Tags)}</td><td>{ReportHtml.Encode(row.Type)}</td>" +
                $"<td class=\"knt-right\">{row.Order}</td><td class=\"knt-right\">{row.Weight.ToString(CultureInfo.CurrentCulture)}</td></tr>");
        body.AppendLine("</tbody></table>");
    }

    private static void SectionStart(StringBuilder body, string title, int count)
        => body.AppendLine($"<section class=\"knt-section\"><h2>{ReportHtml.Encode(title)}<span class=\"knt-count\">{count}</span></h2>");

    private static void Empty(StringBuilder body, string text, bool closeSection = false)
        => body.AppendLine($"<p class=\"knt-empty\">{ReportHtml.Encode(text)}</p>{(closeSection ? "</section>" : "")}");

    private static string Th(string text, bool right = false) => $"<th{(right ? " class=\"knt-right\"" : "")}>{ReportHtml.Encode(text)}</th>";

    private static void Field(StringBuilder body, string label, string value)
        => body.AppendLine($"<dt>{ReportHtml.Encode(label)}</dt><dd>{TextOrNone(value)}</dd>");

    private static string TextOrNone(string value)
        => string.IsNullOrWhiteSpace(value) ? $"<span class=\"knt-empty\">{None}</span>" : ReportHtml.Encode(value);

    private static string DateLine(string label, DateTime? date)
        => date == null ? "" : $"<div><span class=\"knt-muted\">{ReportHtml.Encode(label)}:</span> {date.Value.ToString("g")}</div>";

    private static string NumberLine(string label, double? value)
        => value == null ? "" : $"<div><span class=\"knt-muted\">{ReportHtml.Encode(label)}:</span> {value.Value.ToString("0.##", CultureInfo.CurrentCulture)}</div>";

    // Shown instead of a thumbnail for non-image resources: the extension or the file type's subtype.
    private static string FileKind(NoteDetailResource resource)
    {
        var extension = Path.GetExtension(resource.Name ?? "").TrimStart('.');
        if (!string.IsNullOrEmpty(extension))
            return extension.ToUpperInvariant();

        var slash = resource.FileType?.IndexOf('/') ?? -1;
        return slash >= 0 ? resource.FileType[(slash + 1)..].ToUpperInvariant() : ReportTexts.Detail_FileKind;
    }
}
