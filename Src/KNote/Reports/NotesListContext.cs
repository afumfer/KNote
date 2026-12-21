using KNote.Model.Dto;
using KNote.Reports.Resources;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;

namespace KNote.Reports;

public enum NotesListSource
{
    Folder,
    Search,
    Filter
}

// Where the notes of the management window's list come from (a folder, a quick search or a structured
// filter), with every name already resolved (folder path, note type...). Built by KNoteManagementCtrl;
// turned here into the texts that identify the list in a printed report and in the exported file name.
public class NotesListContext
{
    public NotesListSource Source { get; set; }

    public string RepositoryName { get; set; }

    public string RepositoryProvider { get; set; }

    // Folder mode.
    public string FolderPath { get; set; }

    public int? FolderNumber { get; set; }

    // Search mode.
    public string SearchText { get; set; }

    public bool SearchInDescription { get; set; }

    public bool SearchInNoteTasks { get; set; }

    // KNote Atlas, stage 4 (D18).
    public bool SearchInResources { get; set; }

    // Search by meaning (KNote Atlas): the most similar notes, not the ones with the words.
    public bool SearchByMeaning { get; set; }

    // Filter mode: the criteria actually set, as label/value (e.g. "Note type" / "Meeting").
    public List<ReportMetaItem> FilterCriteria { get; set; } = new();

    // In-memory text filter applied over the list (see NotesListSnapshot.TextFilter).
    public string TextFilter { get; set; }

    public string Repository
        => string.IsNullOrEmpty(RepositoryProvider) ? RepositoryName ?? "" : $"{RepositoryName} ({RepositoryProvider})";

    public string Heading => Source switch
    {
        NotesListSource.Folder => string.IsNullOrWhiteSpace(FolderPath) ? ReportTexts.List_NoFolderSelected : FolderPath,
        NotesListSource.Search => string.Format(ReportTexts.List_SearchHeading, SearchText),
        _ => string.Format(ReportTexts.List_FilterHeading, FilterCriteriaText(" · "))
    };

    public string Subheading
    {
        get
        {
            var parts = new List<string>();

            if (Source == NotesListSource.Folder && FolderNumber != null)
                parts.Add(string.Format(ReportTexts.List_FolderNumber, FolderNumber));
            else if (Source == NotesListSource.Search)
                parts.Add(SearchByMeaning ? ReportTexts.List_SearchedByMeaning : string.Format(ReportTexts.List_SearchedIn, SearchScope));

            if (!string.IsNullOrWhiteSpace(TextFilter))
                parts.Add(string.Format(ReportTexts.Report_ListTextFilter, TextFilter.Trim()));

            return parts.Count > 0 ? string.Join(" · ", parts) : null;
        }
    }

    // Base of the proposed file name (without extension, not yet sanitized - see ReportFileName).
    public string FileNameBase(DateTime date, string prefix = null)
    {
        prefix ??= ReportTexts.List_FileNamePrefix;
        var what = Source switch
        {
            NotesListSource.Folder => FolderPath,
            NotesListSource.Search => string.Format(ReportTexts.List_FileSearch, SearchText),
            _ => string.Format(ReportTexts.List_FileFilter, FilterCriteriaText(" "))
        };

        if (!string.IsNullOrWhiteSpace(TextFilter))
            what += $" ({TextFilter.Trim()})";

        return $"{prefix} - {what} - {date:yyyy-MM-dd}";
    }

    // The criteria actually set in a structured filter, with names instead of ids (note type, folder path).
    // A name that can't be resolved (e.g. deleted meanwhile) shows as "?" rather than failing the caller.
    public static async Task<List<ReportMetaItem>> DescribeFilterCriteriaAsync(IKntService service, NotesFilterDto notesFilter, ILogger logger = null)
    {
        var criteria = new List<ReportMetaItem>();

        if (!string.IsNullOrWhiteSpace(notesFilter.Topic))
            criteria.Add(new ReportMetaItem(ReportTexts.Field_Topic, notesFilter.Topic.Trim()));
        if (!string.IsNullOrWhiteSpace(notesFilter.Description))
        {
            // 4.6a: where else it was looked for.
            var description = notesFilter.Description.Trim();
            criteria.Add(new ReportMetaItem(ReportTexts.Field_Description, (notesFilter.SearchInNoteTasks, notesFilter.SearchInResources) switch
            {
                (true, true) => string.Format(ReportTexts.List_DescriptionAlsoBoth, description),
                (true, false) => string.Format(ReportTexts.List_DescriptionAlsoTasks, description),
                (false, true) => string.Format(ReportTexts.List_DescriptionAlsoResources, description),
                _ => description
            }));
        }
        if (!string.IsNullOrWhiteSpace(notesFilter.Tags))
            criteria.Add(new ReportMetaItem(ReportTexts.Field_Tags, notesFilter.Tags.Trim()));

        if (notesFilter.NoteTypeId != null)
        {
            string noteType = null;
            try
            {
                noteType = service == null ? null : (await service.NoteTypes.GetAsync(notesFilter.NoteTypeId.Value)).Entity?.Name;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "DescribeFilterCriteriaAsync, note type: {message}", ex.Message);
            }
            criteria.Add(new ReportMetaItem(ReportTexts.Field_NoteType, noteType ?? "?"));
        }

        if (notesFilter.FolderId != null)
        {
            var folderPath = service == null ? "" : await NoteDetailReportData.GetFolderPathAsync(service, notesFilter.FolderId.Value, logger);
            if (string.IsNullOrEmpty(folderPath))
                folderPath = "?";
            criteria.Add(new ReportMetaItem(ReportTexts.Field_Folder, notesFilter.IncludeChildFolders ? string.Format(ReportTexts.List_FolderAndSubfolders, folderPath) : folderPath));
        }

        foreach (var atr in notesFilter.AttributesFilter ?? new List<AtrFilterDto>())
            criteria.Add(new ReportMetaItem(string.IsNullOrWhiteSpace(atr.AtrName) ? ReportTexts.Field_Attribute : atr.AtrName, atr.Value ?? ""));

        if (notesFilter.HasMeaningText)
            criteria.Add(new ReportMetaItem(ReportTexts.List_TalksAbout, notesFilter.MeaningText.Trim()));

        return criteria;
    }

    private string SearchScope
    {
        get
        {
            var scope = new List<string> { ReportTexts.List_ScopeTopic };
            if (SearchInDescription)
                scope.Add(ReportTexts.List_ScopeDescription);
            if (SearchInNoteTasks)
                scope.Add(ReportTexts.List_ScopeTasks);
            if (SearchInResources)
                scope.Add(ReportTexts.List_ScopeResources);
            return string.Join(", ", scope);
        }
    }

    private string FilterCriteriaText(string separator)
        => FilterCriteria.Count == 0
            ? ReportTexts.List_NoCriteria
            : string.Join(separator, FilterCriteria.Select(c => $"{c.Label} = {c.Value}"));
}
