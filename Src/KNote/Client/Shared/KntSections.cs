using KNote.Client.Resources;
namespace KNote.Client.Shared;

/// <summary>A section of the app: menu or tab text, route (relative to the base) and Material Symbols icon.</summary>
public record KntSection(string Text, string Path, string Icon);

/// <summary>
/// The app sections, shared by the side menu (MainLayoutNavMenu), the admin panel tabs and the header of each
/// section page (KntIndexHeader), so a section shows the same icon everywhere.
/// </summary>
public static class KntSections
{
    public static readonly KntSection Home = new(WebTexts.Sections_Home, "index", "home");
    public static readonly KntSection QuickSearch = new(WebTexts.Sections_QuickSearch, "notes/search", "search");
    public static readonly KntSection TreePanel = new(WebTexts.Sections_TreePanel, "notes/tree", "topic");
    public static readonly KntSection NotesFilter = new(WebTexts.Sections_NotesFilter, "notes/filter", "filter_alt");
    public static readonly KntSection TasksPanel = new(WebTexts.Sections_TasksPanel, "notes/taskspanel", "view_kanban");
    public static readonly KntSection Alarms = new(WebTexts.Sections_AlarmsCalendar, "notes/alarmscalendar", "alarm");
    public static readonly KntSection ChatRoom = new(WebTexts.ChatRoomHub_ChatRoom, "chat", "chat_bubble");
    public static readonly KntSection AiAssistant = new(WebTexts.Windows_AIAssistant, "aiassistant", "smart_toy");
    // KNote Atlas: everything of the AI of the repository, in one page with a tab for each part (each one for its role).
    public static readonly KntSection Atlas = new("KNote Atlas", "atlas", "travel_explore");
    public static readonly KntSection Admin = new(WebTexts.Sections_AdminPanel, "admin", "admin_panel_settings");

    // Admin panel tabs
    public static readonly KntSection Users = new(WebTexts.Sections_UsersManagement, "users", "person");
    public static readonly KntSection Folders = new(WebTexts.Sections_FoldersManagement, "folders", "folder");
    public static readonly KntSection NoteTypes = new(WebTexts.Sections_NotesTypes, "types", "edit_attributes");
    // Also the icon of the note editor's "Trace notes" tab.
    public static readonly KntSection TraceNoteTypes = new(WebTexts.Sections_TraceNoteTypes, "tracenotetypes", "conversion_path");
    public static readonly KntSection Attributes = new(WebTexts.Sections_AttributesManagement, "attributes", "format_list_bulleted");

    // KNote Atlas tabs (Path: the page with the tab chosen).
    public static readonly KntSection AtlasModels = new(WebTexts.Sections_RepositoryModels, "atlas?tab=models", "hub");
    public static readonly KntSection AtlasPersonalization = new(WebTexts.Sections_AIPersonalization, "atlas?tab=personalization", "tune");
    public static readonly KntSection AtlasSemanticIndex = new(WebTexts.SemanticSearchWebApi_SemanticIndex, "atlas?tab=index", "manage_search");
    public static readonly KntSection AtlasResources = new(WebTexts.NoteWebApi_ProcessPendingResources, "atlas?tab=resources", "photo_library");
    public static readonly KntSection AtlasNoisePolicy = new(WebTexts.SummaryWebApi_NoisePolicy, "atlas?tab=noise", "filter_alt_off");
    public static readonly KntSection AtlasPeriodSummary = new(WebTexts.Sections_PeriodSummary, "atlas?tab=summary", "date_range");
    public static readonly KntSection AtlasScheduledSummaries = new(WebTexts.SummaryWebApi_ScheduledSummaries, "atlas?tab=scheduled", "event_repeat");
    public static readonly KntSection AtlasExtraction = new(WebTexts.Sections_ExtractKnowledge, "atlas?tab=extraction", "auto_stories");
    public static readonly KntSection AtlasKnowledge = new(WebTexts.Sections_KnowledgeBase, "atlas?tab=knowledge", "local_library");
    // The laboratory of the search by meaning (ProjectManager), only in the Web.
    public static readonly KntSection SearchEvaluation = new(WebTexts.SemanticSearchWebApi_SearchEvaluation, "atlas?tab=evaluation", "query_stats");
    // The retention of the history of the notes (H25), a tab of the admin panel.
    public static readonly KntSection HistoryRetention = new(WebTexts.Note_History, "admin", "history");
    // The mark of the note citations of the repository (NOTE_CITATION_MARK), a tab of the admin panel.
    public static readonly KntSection CitationMark = new(WebTexts.Sections_Citations, "admin", "tag");
    // Only in KNote Local (the server's capabilities).
    public static readonly KntSection ThisComputer = new(WebTexts.Sections_ThisComputer, "local", "computer");
}
