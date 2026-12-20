using KNote.Client.AppStoreService.ClientDataServices;

namespace KNote.Client.AppStoreService;

public interface IStore
{
    AppState AppState { get; }    
    void NavigateTo(string uri);
    string GetUri();
    Dictionary<string, string>? GetQueryStrings(string url);

    IUserWebApiService Users { get; }
    INoteTypeWebApiService NoteTypes { get; }
    ITraceNoteTypeWebApiService TraceNoteTypes { get; }
    IHistoryWebApiService History { get; }
    IKAttributeWebApiService KAttributes { get; }
    IFolderWebApiService Folders { get; }
    INoteWebApiService Notes { get; }
    IAiAssistantWebApiService AiAssistant { get; }
    ISystemValueWebApiService SystemValues { get; }
    IReportWebApiService Reports { get; }
    IAlarmWebApiService Alarms { get; }
    IServerWebApiService Server { get; }
    ILocalWebApiService Local { get; }
    ISemanticSearchWebApiService SemanticSearch { get; }
    IRelationsWebApiService Relations { get; }
    IAtlasWebApiService Atlas { get; }
    ISummaryWebApiService Summaries { get; }
    IJobWebApiService Jobs { get; }
    IKnowledgeWebApiService Knowledge { get; }
    ISavedFilterWebApiService SavedFilters { get; }

    ChatRoomHub ChatRoom { get; }

    // KNote's background jobs of the session's repository (the hub, the indicator and the panel, T.2b).
    JobsHubClient JobsHub { get; }
}

