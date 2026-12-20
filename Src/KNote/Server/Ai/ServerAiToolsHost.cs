using System.Collections.Concurrent;
using System.Security.Claims;
using System.Threading.Tasks;
using KNote.Ai;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Server.Helpers;
using KNote.Service.Core;
using Microsoft.Extensions.AI;
using KNote.Server.Resources;

namespace KNote.Server.Ai;

// Server's side of KNoteAiTools.create_task: the note goes to the repository's home folder, and the notes created
// are queued for AiAssistantController, which tells the Web client about them (AiChatStreamEventTypes.NoteCreated)
// in the answer's stream. One per chat request. With the jobs (KNote Atlas 2.1b2b, 6.2), process_document and extract_knowledge
// queue their run in KntAtlasJobs, for the user of the request, as «Extended summary» and «Extract knowledge» of the Web.
public class ServerAiToolsHost : IKNoteAiToolsHost
{
    private readonly IKntService _service;
    private readonly KntAtlasJobs _jobs;
    private readonly AiProvidersCatalog _providers;
    private readonly KntRepositories _repositories;
    private readonly ClaimsPrincipal _user;
    private readonly IAiChatClientProvider _chatClients;

    public ServerAiToolsHost(IKntService service, KntAtlasJobs jobs = null, AiProvidersCatalog providers = null,
        KntRepositories repositories = null, ClaimsPrincipal user = null, IAiChatClientProvider chatClients = null)
    {
        _service = service;
        _jobs = jobs;
        _providers = providers;
        _repositories = repositories;
        _user = user;
        _chatClients = chatClients;
    }

    public ConcurrentQueue<NoteExtendedDto> CreatedNotes { get; } = new();

    // The notes the user asked to see in their edit form: only the Web client can open them.
    public ConcurrentQueue<NoteMinimalDto> NotesToOpen { get; } = new();

    public async Task<AiNoteDestination> GetNewNoteDestinationAsync()
    {
        var home = await _service.Folders.GetHomeAsync();
        if (!home.IsValid || home.Entity == null)
            return null;

        return new AiNoteDestination(_service, home.Entity);
    }

    public void OnNoteCreated(IKntService service, NoteExtendedDto note, bool openEditor = true) => CreatedNotes.Enqueue(note);

    public void OpenNoteEditor(IKntService service, NoteMinimalDto note) => NotesToOpen.Enqueue(note);

    public bool CanProcessDocuments => _jobs != null && _providers != null && _repositories != null && _user?.Identity?.Name != null;

    // As SummaryController without an alias: the repository's recommended LLM if this Server has it, else the default one.
    public async Task<AiProviderRef> GetDocumentModelAsync(IKntService service)
    {
        if (_providers == null)
            return null;
        var models = await service.SystemValues.GetRepositoryAiModelsAsync();
        return AiProviderSelection.ForRepository(_providers.ChatProviders, models.Entity?.LlmModel, _providers.Default);
    }

    // The client of the concepts of an extraction (extract_knowledge, 6.2): as the ones of the requests.
    public IChatClient CreateChatClient(AiProviderRef provider) => _chatClients?.Create(provider, []) ?? AiChatClientFactory.Create(provider);

    public int AiJobsAhead() => _jobs?.AiJobsAhead() ?? 0;

    // In the queue of the Server, as «Generate» of the windows (T.3a, T24): queued behind other jobs, or refused with too many of the user.
    public Task<Result<DocumentProcessProgressDto>> StartDocumentProcessAsync(IKntService service, AiProviderRef provider, DocumentProcessRequestDto request)
    {
        if (!CanProcessDocuments)
        {
            var refused = new Result<DocumentProcessProgressDto>();
            refused.AddErrorMessage(ServerTexts.ServerAiToolsHost_ThisServerCanTRunThis);
            return Task.FromResult(refused);
        }

        var repository = _repositories.ForUser(_user);
        return Task.FromResult(_jobs.EnqueueDocument(repository.RepositoryId, repository.RepositoryRef.Name, _user.Identity.Name, provider, request));
    }
}
