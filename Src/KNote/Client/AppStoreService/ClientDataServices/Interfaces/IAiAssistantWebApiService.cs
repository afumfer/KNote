using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

// cancellationToken (all of them): the caller no longer wants the answer; see BaseService.SendAsync.
public interface IAiAssistantWebApiService
{
    Task<Result<List<AiProviderInfoDto>>> GetProvidersAsync(CancellationToken cancellationToken = default);

    // The answer as it is written (see AiChatStreamEventTypes). A failure, before or during the answer, ends the
    // stream with an Error event, already notified to the user.
    IAsyncEnumerable<AiChatStreamEventDto> ChatAsync(AiChatRequestDto request, CancellationToken cancellationToken = default);

    // Runs what the user accepted in the card: each action comes back saying what happened.
    Task<Result<List<AiActionDto>>> RunActionsAsync(List<AiActionDto> actions, CancellationToken cancellationToken = default);

    Task<Result<List<AiChatSessionInfoDto>>> GetSessionsAsync(CancellationToken cancellationToken = default);

    // The sessions with all the words of text in their messages, for the filter of their list (without notifying the errors).
    Task<Result<List<Guid>>> FindSessionsAsync(string text, CancellationToken cancellationToken = default);

    Task<Result<AiChatSessionDto>> GetSessionAsync(Guid noteId, CancellationToken cancellationToken = default);

    Task<Result<AiChatSessionDto>> SaveSessionAsync(AiChatSessionDto session, CancellationToken cancellationToken = default);

    Task<Result<AiModelCapabilitiesDto>> GetCapabilitiesAsync(string providerAlias, CancellationToken cancellationToken = default);

    // What the assistant can do now for a conversation with that provider (null: the default one), in the user's language.
    Task<Result<AiAssistantGuideDto>> GetGuideAsync(string? providerAlias, bool notifyErrors, CancellationToken cancellationToken = default);

    Task<Result<AiChatAttachmentDto>> AddAttachmentAsync(AiChatAttachmentUploadDto attachment, CancellationToken cancellationToken = default);

    Task<Result<AiChatAttachmentContentDto>> GetAttachmentPreviewAsync(Guid sessionNoteId, Guid resourceId, CancellationToken cancellationToken = default);
}
