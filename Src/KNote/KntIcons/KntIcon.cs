namespace KntIcons;

/// <summary>
/// The icons available to the KNote UI, named by what they mean in the app (not by their glyph), so a view
/// asks for <see cref="Repository"/> and the catalog decides how a repository looks.
/// </summary>
public enum KntIcon
{
    // General
    NewNote,
    Edit,
    Delete,
    Save,
    Undo,
    Redo,
    /// <summary>The history of a note (its changes and versions).</summary>
    History,
    Print,
    Settings,
    Search,
    FilterClear,
    Check,
    Tools,
    Add,
    Remove,
    More,
    Menu,

    // Folders and repositories
    Folder,
    FolderOpen,
    /// <summary>The selected folder of a folder tree: the open folder, filled, so it stands out from the rest.</summary>
    FolderSelected,
    Repository,

    // Users and security
    User,
    SignIn,

    // Note editor
    PostIt,
    ResizeGrip,
    Navigate,
    BasicData,
    Attributes,
    Resources,
    Activities,
    Alarm,
    Script,
    TraceNotes,
    Html,
    Markdown,
    UploadResource,
    PasteFromClipboard,

    // Scripts and devices
    NewDocument,
    Run,
    Stop,

    // AI assistant and KNote Atlas
    AiAssistant,
    Atlas,
    Send,
    Restart,

    // Report preview
    SavePdf,
    ZoomIn,
    ZoomOut,
    ZoomFit,
    Close,

    // Web view
    Back,
    Forward,
    Refresh,

    // Graph of a note
    Suggested,

    // Rich text editor
    Cut,
    Copy,
    Bold,
    Italic,
    Underline,
    Font,
    ClearFormatting,
    FontColor,
    FontIncrease,
    FontDecrease,
    AlignLeft,
    AlignCenter,
    AlignRight,
    IndentIncrease,
    IndentDecrease,
    NumberedList,
    BulletedList,
    HorizontalLine,
    Table,
    Image,
    Link,
    Attach,
    WebSearch
}
