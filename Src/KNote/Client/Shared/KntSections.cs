namespace KNote.Client.Shared;

/// <summary>A section of the app: menu or tab text, route (relative to the base) and Material Symbols icon.</summary>
public record KntSection(string Text, string Path, string Icon);

/// <summary>
/// The app sections, shared by the side menu (MainLayoutNavMenu), the admin panel tabs and the header of each
/// section page (KntIndexHeader), so a section shows the same icon everywhere.
/// </summary>
public static class KntSections
{
    public static readonly KntSection Home = new("Home", "index", "home");
    public static readonly KntSection QuickSearch = new("Quick search", "notes/search", "search");
    public static readonly KntSection TreePanel = new("Tree panel", "notes/tree", "topic");
    public static readonly KntSection NotesFilter = new("Notes filter", "notes/filter", "filter_alt");
    public static readonly KntSection TasksPanel = new("Tasks panel", "notes/taskspanel", "view_kanban");
    public static readonly KntSection Alarms = new("Alarms calendar", "notes/alarmscalendar", "alarm");
    public static readonly KntSection ChatRoom = new("Chat room", "chat", "chat_bubble");
    public static readonly KntSection AiAssistant = new("AI Assistant", "aiassistant", "smart_toy");
    // KNote Atlas: everything of the AI of the repository, in one page with a tab for each part (each one for its role).
    public static readonly KntSection Atlas = new("KNote Atlas", "atlas", "travel_explore");
    public static readonly KntSection Admin = new("Admin panel", "admin", "admin_panel_settings");

    // Admin panel tabs
    public static readonly KntSection Users = new("Users management", "users", "person");
    public static readonly KntSection Folders = new("Folders management", "folders", "folder");
    public static readonly KntSection NoteTypes = new("Notes types", "types", "edit_attributes");
    // Also the icon of the note editor's "Trace notes" tab.
    public static readonly KntSection TraceNoteTypes = new("Trace note types", "tracenotetypes", "conversion_path");
    public static readonly KntSection Attributes = new("Attributes management", "attributes", "format_list_bulleted");

    // KNote Atlas tabs (Path: the page with the tab chosen).
    public static readonly KntSection AtlasModels = new("Repository models", "atlas?tab=models", "hub");
    public static readonly KntSection AtlasPersonalization = new("AI personalization", "atlas?tab=personalization", "tune");
    public static readonly KntSection AtlasSemanticIndex = new("Semantic index", "atlas?tab=index", "manage_search");
    public static readonly KntSection AtlasResources = new("Process pending resources", "atlas?tab=resources", "photo_library");
    public static readonly KntSection AtlasNoisePolicy = new("Noise policy", "atlas?tab=noise", "filter_alt_off");
    public static readonly KntSection AtlasPeriodSummary = new("Period summary", "atlas?tab=summary", "date_range");
    public static readonly KntSection AtlasScheduledSummaries = new("Scheduled summaries", "atlas?tab=scheduled", "event_repeat");
    public static readonly KntSection AtlasExtraction = new("Extract knowledge", "atlas?tab=extraction", "auto_stories");
    public static readonly KntSection AtlasKnowledge = new("Knowledge base", "atlas?tab=knowledge", "local_library");
    // The laboratory of the search by meaning (ProjectManager), only in the Web.
    public static readonly KntSection SearchEvaluation = new("Search evaluation", "atlas?tab=evaluation", "query_stats");
    // The retention of the history of the notes (H25), a tab of the admin panel.
    public static readonly KntSection HistoryRetention = new("History", "admin", "history");
    // The mark of the note citations of the repository (NOTE_CITATION_MARK), a tab of the admin panel.
    public static readonly KntSection CitationMark = new("Citations", "admin", "tag");
    // Only in KNote Local (the server's capabilities).
    public static readonly KntSection ThisComputer = new("This computer", "local", "computer");
}
