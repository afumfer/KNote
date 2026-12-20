using System;
using System.Threading.Tasks;
using KNote.MessageBroker;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Repository;
using KNote.Service.Interfaces;
using Microsoft.Extensions.Logging;

namespace KNote.Service.Core;

public interface IKntService : IDisposable
{
    ILogger Logger { get; set; }
    Guid IdServiceRef { get; }
    RepositoryRef RepositoryRef { get; }
    Task<bool> TestDbConnection();
    Task<bool> CreateDataBase();
    string UserIdentityName { get; set; }

    /// <summary>
    /// Where the changes made with this service come from, for the history of the notes (H11): the host sets its own
    /// (ServiceRef: Desktop; the Server: Web; its background work: KNote, the default). A KntHistoryOrigin scope changes it for
    /// what runs inside it (the assistant, a script, the message broker).
    /// </summary>
    EnumHistoryOrigin HistoryOrigin { get; set; }

    /// <summary>
    /// When true, every command checks the role of UserIdentityName in this repository against the
    /// role its class declares with [KntAuthorize] (see KntCommandServiceBase.ValidateAuthorizationAsync).
    /// Off by default: ServiceRef (ClientWin) turns it on. Server leaves it off and keeps relying on its
    /// controllers' [Authorize], as do tests that exercise the service without a user.
    /// </summary>
    bool EnforceAuthorization { get; set; }

    /// <summary>
    /// UserIdentityName's row in this repository's Users table (disabled or not), or null when that user
    /// isn't registered there. Read once and cached; ResetCurrentUser forgets it. Reads the repository
    /// directly, so it works before the user is registered or authorized for anything.
    /// </summary>
    Task<UserDto> GetCurrentUserAsync();

    /// <summary>
    /// The highest role of UserIdentityName in this repository, or null when that user isn't registered
    /// there or is disabled (see GetCurrentUserAsync).
    /// </summary>
    Task<EnumRoles?> GetCurrentUserRoleAsync();

    /// <summary>
    /// Forgets the cached current user, so the next GetCurrentUserAsync/GetCurrentUserRoleAsync reads it
    /// again. Called by the commands that change users (their roles or whether they are disabled).
    /// </summary>
    void ResetCurrentUser();

    IKntRepository Repository { get; }

    /// <summary>
    /// The embedding models of this installation (KNote Atlas), given by the host from its AI providers: ClientWin in
    /// Store.AddServiceRef, Server in KntAddServices. Null: this installation has no embedding models.
    /// </summary>
    IKntEmbeddingGenerators EmbeddingGenerators { get; set; }

    /// <summary>
    /// The reader of the documents of this installation (KNote Atlas, stage 4, D7), given by the host as EmbeddingGenerators.
    /// Null: the documents are not read here.
    /// </summary>
    IKntDocumentReader DocumentReader { get; set; }

    /// <summary>
    /// Who brings the semantic index up to date in the background (KNote's background jobs, J6, T14), given by the host as
    /// EmbeddingGenerators (ClientWin in Store.AddServiceRef, the Server in KntAddServices). The search, the similar notes and «Talks
    /// about…» ask it for the update of the pending notes instead of doing it inside the request. Null: nobody (they only say which).
    /// </summary>
    IKntIndexRefresher IndexRefresher { get; set; }

    /// <summary>
    /// The installation this service runs in (its jobs host: its id, its computer and whether it is a Server or a desktop app), given by
    /// the host as EmbeddingGenerators. The rows of the history that are not of a job of the engine say where they were made with it: the
    /// Application info notices a user receives (T51). Null: they are not noted.
    /// </summary>
    KNote.Service.Jobs.IKntJobHost JobHost { get; set; }

    IKntUserService Users { get; }
    IKntKAttributeService KAttributes { get; }
    IKntSystemValuesService SystemValues { get; }
    IKntFolderService Folders { get; }
    IKntNoteService Notes { get; }
    IKntNoteTypeService NoteTypes { get; }
    IKntTraceNoteTypeService TraceNoteTypes { get; }
    IKntAiSessionService AiSessions { get; }
    IKntChatRoomService ChatRooms { get; }
    IKntSavedFilterService SavedFilters { get; }
    IKntSemanticSearchService SemanticSearch { get; }
    IKntAtlasContextService AtlasContext { get; }
    IKntResourceContentService ResourceContent { get; }
    IKntSummaryService Summaries { get; }
    // KNote Atlas, stage 5: the knowledge base.
    IKntKnowledgeService Knowledge { get; }
    IKntHistoryService History { get; }
    IKntJobsService Jobs { get; }
    // KNote Atlas, stage 3b: the relations KNote suggests.
    IKntRelationsService Relations { get; }
    IKntMessageBroker MessageBroker { get; }

    string GetSystemVariable(string scope, string variable);
    void SaveSystemVariable(string scope, string key, string value);
    void PublishNoteInMessageBroker(NoteExtendedDto noteInfo);
    string ReplaceSpecialCharacters(string text);

    /// <summary>
    /// Raised by KntServiceBase.ExecuteCommand around every command run through this IKntService
    /// (~80 concrete commands across Users/KAttributes/SystemValues/Folders/Notes/NoteTypes/
    /// TraceNoteTypes) - CommandExecuting fires once before, CommandExecuted exactly once after
    /// (success, validation failure, authorization failure, or exception), correlated by
    /// CommandEventArgsBase.ExecutionId. A subscriber's exception here is caught and logged by the
    /// implementation - it can never abort the command itself.
    /// </summary>
    event EventHandler<CommandExecutingEventArgs> CommandExecuting;
    event EventHandler<CommandExecutedEventArgs> CommandExecuted;

    /// <summary>
    /// Raises CommandExecuting/CommandExecuted. Called by KntServiceBase.ExecuteCommand - not meant to
    /// be called from anywhere else.
    /// </summary>
    void NotifyCommandExecuting(CommandExecutingEventArgs e);
    void NotifyCommandExecuted(CommandExecutedEventArgs e);
}
