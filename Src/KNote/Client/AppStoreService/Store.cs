using KNote.Client.AppStoreService.ClientDataServices;
using KNote.Client.Helpers;
using KNote.Model.Dto;
using Microsoft.AspNetCore.Components;

namespace KNote.Client.AppStoreService;

public class Store : IStore, IDisposable
{
    #region Private members

    private readonly HttpClient _httpClient;
    private readonly NavigationManager _navigationManager;
    private AppState _appState;

    #endregion

    #region Constructor

    public Store(HttpClient httpClient, NavigationManager navigationManager)
    {
        _httpClient = httpClient;
        _navigationManager = navigationManager;
        
        _appState = new AppState();

        ChatRoom = new ChatRoomHub(_appState, httpClient, navigationManager.ToAbsoluteUri(ChatRoomHubContract.Path.TrimStart('/')));
        JobsHub = new JobsHubClient(httpClient, Jobs, navigationManager.ToAbsoluteUri(KNote.Model.Jobs.JobsHubContract.Path.TrimStart('/')));
    }

    #endregion 

    #region IStore members

    public AppState AppState 
    { 
        get { return _appState; } 
    }

    public void NavigateTo(string uri)
    {
        _navigationManager.NavigateTo(uri);
    }

    public string GetUri()
    {
        return _navigationManager.Uri;        
    }

    public Dictionary<string, string>? GetQueryStrings(string url)
    {                
        return  _navigationManager.GetQueryStrings(url);
    }

    private IUserWebApiService? _users;
    public IUserWebApiService Users
    {
        get
        {
            if (_users == null)
                _users = new UserWebApiService(AppState, _httpClient);
            return _users;
        }
    }

    private INoteTypeWebApiService? _noteTypes;
    public INoteTypeWebApiService NoteTypes
    {
        get
        {
            if (_noteTypes == null)
                _noteTypes = new NoteTypeWebApiService(AppState, _httpClient);
            return _noteTypes;
        }
    }

    private IHistoryWebApiService? _history;
    public IHistoryWebApiService History
    {
        get
        {
            if (_history == null)
                _history = new HistoryWebApiService(AppState, _httpClient);
            return _history;
        }
    }

    private ITraceNoteTypeWebApiService? _traceNoteTypes;
    public ITraceNoteTypeWebApiService TraceNoteTypes
    {
        get
        {
            if (_traceNoteTypes == null)
                _traceNoteTypes = new TraceNoteTypeWebApiService(AppState, _httpClient);
            return _traceNoteTypes;
        }
    }

    private IKAttributeWebApiService? _kAttributes;
    public IKAttributeWebApiService KAttributes
    {
        get
        {
            if (_kAttributes == null)
                _kAttributes = new KAttributeWebApiService(AppState, _httpClient);
            return _kAttributes;
        }
    }

    private IFolderWebApiService? _folders;
    public IFolderWebApiService Folders
    {
        get
        {
            if (_folders == null)
                _folders = new FolderWebApiService(AppState, _httpClient);
            return _folders;
        }
    }

    private INoteWebApiService? _notes;
    public INoteWebApiService Notes
    {
        get
        {
            if (_notes == null)
                _notes = new NoteWebApiService(AppState, _httpClient);
            return _notes;
        }
    }

    private ISummaryWebApiService? _summaries;
    public ISummaryWebApiService Summaries => _summaries ??= new SummaryWebApiService(AppState, _httpClient);

    private IKnowledgeWebApiService? _knowledge;
    public IKnowledgeWebApiService Knowledge => _knowledge ??= new KnowledgeWebApiService(AppState, _httpClient);

    private ISavedFilterWebApiService? _savedFilters;
    public ISavedFilterWebApiService SavedFilters => _savedFilters ??= new SavedFilterWebApiService(AppState, _httpClient);

    private IAiAssistantWebApiService? _aiAssistant;
    public IAiAssistantWebApiService AiAssistant
    {
        get
        {
            if (_aiAssistant == null)
                _aiAssistant = new AiAssistantWebApiService(AppState, _httpClient);
            return _aiAssistant;
        }
    }

    private ISystemValueWebApiService? _systemValues;
    public ISystemValueWebApiService SystemValues
    {
        get
        {
            if (_systemValues == null)
                _systemValues = new SystemValueWebApiService(AppState, _httpClient);
            return _systemValues;
        }
    }

    private IReportWebApiService? _reports;
    public IReportWebApiService Reports
    {
        get
        {
            if (_reports == null)
                _reports = new ReportWebApiService(AppState, _httpClient);
            return _reports;
        }
    }

    private IAlarmWebApiService? _alarms;
    public IAlarmWebApiService Alarms
    {
        get
        {
            if (_alarms == null)
                _alarms = new AlarmWebApiService(AppState, _httpClient);
            return _alarms;
        }
    }

    private IServerWebApiService? _server;
    public IServerWebApiService Server
    {
        get
        {
            if (_server == null)
                _server = new ServerWebApiService(AppState, _httpClient);
            return _server;
        }
    }

    private ILocalWebApiService? _local;
    public ILocalWebApiService Local
    {
        get
        {
            if (_local == null)
                _local = new LocalWebApiService(AppState, _httpClient);
            return _local;
        }
    }

    private ISemanticSearchWebApiService? _semanticSearch;
    public ISemanticSearchWebApiService SemanticSearch
    {
        get
        {
            if (_semanticSearch == null)
                _semanticSearch = new SemanticSearchWebApiService(AppState, _httpClient);
            return _semanticSearch;
        }
    }

    private IRelationsWebApiService? _relations;
    public IRelationsWebApiService Relations
    {
        get
        {
            if (_relations == null)
                _relations = new RelationsWebApiService(AppState, _httpClient);
            return _relations;
        }
    }

    private IAtlasWebApiService? _atlas;
    public IAtlasWebApiService Atlas
    {
        get
        {
            if (_atlas == null)
                _atlas = new AtlasWebApiService(AppState, _httpClient);
            return _atlas;
        }
    }

    private IJobWebApiService? _jobs;
    public IJobWebApiService Jobs => _jobs ??= new JobWebApiService(AppState, _httpClient);

    public ChatRoomHub ChatRoom { get; }

    public JobsHubClient JobsHub { get; }

    #endregion

    #region IDisposable

    public void Dispose()
    {
        _ = ChatRoom.DisposeAsync();
        _ = JobsHub.DisposeAsync();
    }

    #endregion
}

