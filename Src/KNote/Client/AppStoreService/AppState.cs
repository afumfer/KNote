using KNote.Model.Dto;

namespace KNote.Client.AppStoreService;

public class AppState
{
    #region Generic readonly configuration properties

    public readonly Version? AppVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName()?.Version;

    #endregion

    #region AppSatate properties

    private string? _tag;
    public string? Tag
    {
        get { return _tag; }
        set { _tag = value; NotifyStateChanged(); }
    }

    private string? _userName;
    public string? UserName
    {
        get { return _userName; }
        set { _userName = value; NotifyStateChanged(); }
    }

    // The repository's name (DB_REPOSITORYNAME): of the session's repository or, without one, of the server's default
    // repository. Read by MainLayout when it starts and when the session changes: null until then, empty if it could
    // not be read. Home shows it as its title, and the header of the other pages after the application's name.
    private string? _repositoryName;
    public string? RepositoryName
    {
        get { return _repositoryName; }
        set { _repositoryName = value; NotifyStateChanged(); }
    }

    // The folder whose notes Home shows (null: Home's own), kept while the app is open. No changes to notify:
    // only Home reads it, when it is shown again.
    public Guid? HomeFolderId { get; set; }

    private bool _defaultContentResourcesInDB = false;
    public bool DefaultContentResourcesInDB
    {
        get { return _defaultContentResourcesInDB; }
        set { _defaultContentResourcesInDB = value; NotifyStateChanged(); }
    }

    private FolderDto? _selectedFolder;
    public FolderDto? SelectedFolder
    {
        get
        {
            if (_selectedFolder == null)
                _selectedFolder = new FolderDto();
            return _selectedFolder;
        }
        set
        {
            _selectedFolder = value;
            NotifyStateChanged();
        }
    }

    public bool IsSelectedFolder()
    {
        if (_selectedFolder == null)
            return false;
        else if (SelectedFolder?.FolderId == Guid.Empty)
            return false;
        else if (string.IsNullOrEmpty(SelectedFolder?.Name))
            return false;
        else
            return true;
    }

    private List<FolderDto>? _foldersTree;
    public List<FolderDto>? FoldersTree
    {
        get
        {
            return _foldersTree;
        }
        set
        {
            _foldersTree = value;
            if (_foldersIndex != null)
                _foldersIndex = null;
            NotifyStateChanged();
        }
    }

    private Dictionary<Guid, FolderDto>? _foldersIndex;
    public Dictionary<Guid, FolderDto> FoldersIndex
    {
        get
        {
            if (_foldersIndex == null)
                _foldersIndex = new Dictionary<Guid, FolderDto>();
            return _foldersIndex;
        }
    }

    // Not changes to notify: only read by the notes pages when they are shown again (tree panel; notes filter,
    // with the filter applied and the name of its folder; search, with the text searched as the ListKey).
    public NotesListPosition? NotesTreePosition { get; set; }
    public NotesFilterDto? NotesFilter { get; set; }
    public string? NotesFilterFolderName { get; set; }
    // The saved filter chosen in the panel (IKntSavedFilterService).
    public Guid? NotesSavedFilterId { get; set; }
    public NotesListPosition? NotesFilterPosition { get; set; }
    public NotesListPosition? NotesSearchPosition { get; set; }
    // Compact or extended view of the notes lists (NotesListViewToggle); null until read from the browser.
    public bool? NotesListCompact { get; set; }
    // Preview of the selected note beside the notes lists (NotesPreviewToggle); null until read from the browser.
    public bool? NotesPreviewVisible { get; set; }

    /// <summary>
    /// Forgets what was read with the session that ends or moves to another repository (the folders tree, the folder
    /// selected, Home's folder, the notes filter and where the lists were), so the next session reads it again with its
    /// own repository and permissions. The view preferences stay; the repository's name is read again (MainLayout).
    /// </summary>
    public void ClearUserData()
    {
        _foldersTree = null;
        _foldersIndex = null;
        _selectedFolder = null;
        HomeFolderId = null;
        NotesTreePosition = null;
        NotesFilter = null;
        NotesFilterFolderName = null;
        NotesSavedFilterId = null;
        NotesFilterPosition = null;
        NotesSearchPosition = null;
        NotifyStateChanged();
    }

    #endregion 

    #region App event

    public event Action? OnChange;
    private void NotifyStateChanged() => OnChange?.Invoke();

    public event Action<string, string>? OnNotifyError;
    public void NotifyError(string summary, string details) 
    {
        OnNotifyError?.Invoke(summary, details); 
    }

    public event Action<string, string>? OnNotifySuccess;
    public void NotifySuccess(string summary, string details)
    {
        OnNotifySuccess?.Invoke(summary, details);
    }

    // The server refused the session of the signed in user (BaseService): the layout signs them out.
    public event Action? OnSessionEnded;
    public void NotifySessionEnded()
    {
        OnSessionEnded?.Invoke();
    }

    #endregion
}

