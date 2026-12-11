using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace KNote.Model;

// Root of KNoteState.config: what the application remembers by itself between sessions (last active
// repository, window positions, list layout, alarm rows...). It holds no secrets and is rewritten often;
// what the user configures lives in AppUserSettings / KNoteData.config.
[Serializable]
public class AppUserState
{
    public const int CurrentSchemaVersion = 2;

    [XmlAttribute("schemaVersion")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public SessionState Session { get; set; } = new();

    public ManagementWindowState ManagementWindow { get; set; } = new();

    public AppInfoAlarmsWindowState AppInfoAlarmsWindow { get; set; } = new();

    public AiAssistantWindowState AiAssistantWindow { get; set; } = new();

    public ChatRoomWindowState ChatRoomWindow { get; set; } = new();

    // KNote Atlas, stage 4 (D14): the gallery of the photos found by meaning (ResourceGalleryForm).
    public ResourceGalleryWindowState ResourceGalleryWindow { get; set; } = new();

    public ReportsState Reports { get; set; } = new();
}

[Serializable]
public class SessionState
{
    public DateTime LastDateTimeStart { get; set; }

    public int RunCounter { get; set; }

    // User name entered the last time the user signed in with a KNote user and password (see
    // SecurityConfig.AuthenticationMode), proposed again in the sign-in dialog. Never the password.
    public string LastUserName { get; set; }

    // Folder the user had active when the application was last closed, so KNoteManagementCtrl can
    // reactivate it on the next startup instead of showing no selection. Its id is enough to find it: two
    // linked repositories can't be copies of each other (see RepositoryEditorCtrl), so folder ids don't repeat.
    public Guid? LastActiveFolderId { get; set; }

    // Alias of the AI provider/model the user picked last (shared by KNoteAIAssistantCtrl and
    // KntServerCOMCtrl). When empty, or no longer among the configured providers, the first one is used.
    public string LastAiProviderAlias { get; set; }

    // RepositoryId of the repository the user chose last in the AI assistant (where its sessions are, and the notes
    // its tools work with). When empty, or no longer linked, the active folder's repository is used.
    public Guid? LastAiRepositoryId { get; set; }

    // The AI assistant shows the conversation as its Markdown source instead of as a chat (the default).
    public bool AiAssistantMarkdownView { get; set; }

    // The AI assistant shows the usage of each answer (tokens, time) below it.
    public bool AiAssistantShowModelInfo { get; set; } = true;

    // KNote Atlas, stage 3b (B10): the group «Suggested by KNote» of the Trace notes tab of the note editor was left folded.
    public bool SuggestedRelationsCollapsed { get; set; }

    // The language of the last summary of each repository (KNote Atlas, stage 2, D14), by its RepositoryId: the one proposed
    // the next time. Empty: the language of the document.
    public List<RepositoryLanguageState> SummaryLanguages { get; set; } = new();

    // The language of the last translation of each repository (2.1b2): the one proposed the next time.
    public List<RepositoryLanguageState> TranslationLanguages { get; set; } = new();

    // The language of the last period summary of each repository (2.5b, D14). Only read, while a repository has no PeriodSummaries yet.
    public List<RepositoryLanguageState> PeriodSummaryLanguages { get; set; } = new();

    // The fields of «Period summary» of each repository and user, as they were left (RepositoryPeriodSummaryCtrl).
    public List<RepositoryPeriodSummaryState> PeriodSummaries { get; set; } = new();

    // The fields of «Extract knowledge» of each repository and user, as they were left (RepositoryExtractionCtrl, stage 5).
    public List<RepositoryExtractionState> Extractions { get; set; } = new();

    // Set automatically when a connection attempt to the chat hub fails, so the app stops retrying (and
    // freezing) on every startup until the user fixes the chat room settings or signs in again from Options.
    public bool ChatHubAutoConnectDisabled { get; set; }
}

[Serializable]
public class WindowBoundsState
{
    // 0 means "never moved/resized by the user yet", so the window centers itself instead.
    public int X { get; set; }

    public int Y { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }
}

[Serializable]
public class ManagementWindowState
{
    public WindowBoundsState Bounds { get; set; } = new();

    public NotesListState NotesList { get; set; } = new();

    public PanelsState Panels { get; set; } = new();
}

[Serializable]
public class NotesListState
{
    public int SortColumn { get; set; }

    public bool SortAscending { get; set; }

    public bool CompactView { get; set; }

    // Column widths the user gave to the notes list, as "ColumnName=width;ColumnName=width" (keyed by
    // name, not position, so entries of currently hidden columns survive). XmlSerializer can't handle a
    // Dictionary, hence a plain string.
    public string ColumnWidths { get; set; }

    public bool ShowFilter { get; set; }
}

// Management window's View menu toggles, so panel visibility survives a restart exactly as the user left
// it. Shown by default: a config without these values must not hide a panel after an upgrade.
[Serializable]
public class PanelsState
{
    public bool FoldersExplorer { get; set; } = true;

    public bool Header { get; set; } = true;

    public bool Toolbar { get; set; } = true;

    public bool MainMenu { get; set; } = true;

    public bool VerticalNotesPanel { get; set; }
}

[Serializable]
public class AppInfoAlarmsWindowState
{
    public WindowBoundsState Bounds { get; set; } = new();

    // Rows shown in the "Application info" alarms panel; they stay until the user explicitly removes them.
    public List<AppInfoAlarmRow> Rows { get; set; } = new();
}

// The AI assistant opened from the menu (the one with the sessions panel). Panel sizes in pixels, like
// Bounds; 0 means "never saved yet" (the Designer's layout is kept).
[Serializable]
public class AiAssistantWindowState
{
    public WindowBoundsState Bounds { get; set; } = new();

    public int SessionsPanelWidth { get; set; }

    public int PromptPanelHeight { get; set; }
}

// The chat room window (KntChatForm): its bounds, the width of its threads panel and the height of the message box.
// 0: never changed by the user (the window lays them out by itself).
[Serializable]
public class ChatRoomWindowState
{
    public WindowBoundsState Bounds { get; set; } = new();

    public int ThreadsPanelWidth { get; set; }

    public int MessagePanelHeight { get; set; }
}

// The gallery of the photos found by meaning (ClientWin, ResourceGalleryForm): its bounds (0: never changed by the user).
[Serializable]
public class ResourceGalleryWindowState
{
    public WindowBoundsState Bounds { get; set; } = new();
}

[Serializable]
public class ReportsState
{
    // Folder the user last saved a report to (PDF from the report preview, CSV export of the notes list),
    // proposed again by the next save dialog. Empty means "never saved yet" (the Documents folder is used).
    public string LastExportFolder { get; set; }
}

[Serializable]
public class RepositoryLanguageState
{
    public Guid RepositoryId { get; set; }

    public string Language { get; set; }
}

[Serializable]
public class RepositoryPeriodSummaryState
{
    public Guid RepositoryId { get; set; }

    // The user of the session (Store.AppUserName): the same Windows profile can sign in as other users.
    public string UserName { get; set; }

    public KNote.Model.Dto.PeriodSummaryParametersDto Parameters { get; set; } = new();
}

[Serializable]
public class RepositoryExtractionState
{
    public Guid RepositoryId { get; set; }

    // The user of the session (Store.AppUserName): the same Windows profile can sign in as other users.
    public string UserName { get; set; }

    public KNote.Model.Dto.ExtractionParametersDto Parameters { get; set; } = new();
}
