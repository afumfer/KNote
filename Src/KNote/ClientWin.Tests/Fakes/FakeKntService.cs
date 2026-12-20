using KNote.MessageBroker;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Repository;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using Microsoft.Extensions.Logging;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>
/// Minimal IKntService test double exposing only a FakeKntNoteService via Notes; every other
/// member throws NotSupportedException, so a test that unexpectedly reaches one fails loudly.
/// </summary>
internal class FakeKntService : IKntService
{
    public FakeKntNoteService NotesFake { get; } = new();
    public FakeKntUserService UsersFake { get; } = new();
    public FakeKntNoteTypeService NoteTypesFake { get; } = new();
    public FakeKntTraceNoteTypeService TraceNoteTypesFake { get; } = new();
    public FakeKntKAttributeService KAttributesFake { get; } = new();
    public FakeKntFolderService FoldersFake { get; } = new();
    public FakeKntAiSessionService AiSessionsFake { get; } = new();
    public FakeKntSavedFilterService SavedFiltersFake { get; } = new();
    public FakeKntSemanticSearchService SemanticSearchFake { get; } = new();
    public FakeKntResourceContentService ResourceContentFake { get; } = new();
    public FakeKntSummaryService SummariesFake { get; } = new();
    public FakeKntKnowledgeService KnowledgeFake { get; } = new();
    public FakeKntAtlasContextService AtlasContextFake { get; } = new();
    public FakeKntSystemValuesService SystemValuesFake { get; } = new();
    public FakeKntHistoryService HistoryFake { get; } = new();
    public FakeKntJobsService JobsFake { get; } = new();
    public FakeKntRelationsService RelationsFake { get; } = new();

    public ILogger Logger { get; set; }
    public Guid IdServiceRef { get; } = Guid.NewGuid();
    public RepositoryRef RepositoryRef { get; set; } = new RepositoryRef { Name = "Fake repository" };
    public string UserIdentityName { get; set; }
    public EnumHistoryOrigin HistoryOrigin { get; set; }
    public bool EnforceAuthorization { get; set; }

    // What GetCurrentUserAsync returns (null: the user isn't registered in this repository); the role
    // comes from it, as in KntService. An Admin by default, so tests unrelated to authorization run as before.
    public UserDto CurrentUser { get; set; } = new UserDto { UserId = Guid.NewGuid(), UserName = "admin", RoleDefinition = "Admin" };
    public Task<UserDto> GetCurrentUserAsync() => Task.FromResult(CurrentUser);
    public Task<EnumRoles?> GetCurrentUserRoleAsync() =>
        Task.FromResult(CurrentUser == null || CurrentUser.Disabled ? null : KntRoles.Highest(CurrentUser.RoleDefinition));
    public void ResetCurrentUser() { }

    public IKntRepository Repository => throw new NotSupportedException();
    public IKntEmbeddingGenerators? EmbeddingGenerators { get; set; }

    public IKntDocumentReader? DocumentReader { get; set; }

    public IKntIndexRefresher? IndexRefresher { get; set; }

    public KNote.Service.Jobs.IKntJobHost? JobHost { get; set; }
    public IKntUserService Users => UsersFake;
    public IKntKAttributeService KAttributes => KAttributesFake;
    public IKntSystemValuesService SystemValues => SystemValuesFake;
    public IKntFolderService Folders => FoldersFake;
    public IKntNoteService Notes => NotesFake;
    public IKntNoteTypeService NoteTypes => NoteTypesFake;
    public IKntTraceNoteTypeService TraceNoteTypes => TraceNoteTypesFake;
    public IKntAiSessionService AiSessions => AiSessionsFake;
    public IKntChatRoomService ChatRooms => throw new NotSupportedException();
    public IKntSavedFilterService SavedFilters => SavedFiltersFake;
    public IKntSemanticSearchService SemanticSearch => SemanticSearchFake;
    public IKntAtlasContextService AtlasContext => AtlasContextFake;
    public IKntResourceContentService ResourceContent => ResourceContentFake;
    public IKntSummaryService Summaries => SummariesFake;
    public IKntKnowledgeService Knowledge => KnowledgeFake;
    public IKntHistoryService History => HistoryFake;
    public IKntJobsService Jobs => JobsFake;
    public IKntRelationsService Relations => RelationsFake;
    public IKntMessageBroker MessageBroker => throw new NotSupportedException();

    public Task<bool> TestDbConnection() => throw new NotSupportedException();
    public Task<bool> CreateDataBase() => throw new NotSupportedException();
    public string GetSystemVariable(string scope, string variable) => throw new NotSupportedException();
    public void SaveSystemVariable(string scope, string key, string value) => throw new NotSupportedException();
    public void PublishNoteInMessageBroker(NoteExtendedDto noteInfo) => throw new NotSupportedException();
    public string ReplaceSpecialCharacters(string text) => throw new NotSupportedException();

    // No test exercises these today - trivial no-op implementations rather than throw, so nothing
    // that merely constructs/disposes a FakeKntService starts failing.
    public event EventHandler<CommandExecutingEventArgs> CommandExecuting;
    public event EventHandler<CommandExecutedEventArgs> CommandExecuted;
    public void NotifyCommandExecuting(CommandExecutingEventArgs e) => CommandExecuting?.Invoke(this, e);
    public void NotifyCommandExecuted(CommandExecutedEventArgs e) => CommandExecuted?.Invoke(this, e);

    public void Dispose() { }
}
