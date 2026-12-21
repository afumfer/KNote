using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.AI;
using KNote.Ai.Resources;

namespace KNote.Ai;

// What KNoteAiTools needs from the application it runs in: the parts of create_task that differ between
// ClientWin (default folder from its Store, the note is opened in the note editor) and Server (the
// repository's home folder, the Web client is told about the new note).
public interface IKNoteAiToolsHost
{
    // Where create_task saves the new note, or null when there is no such place configured.
    Task<AiNoteDestination> GetNewNoteDestinationAsync();

    // Called once the new note is saved, to show it to the user. Must not wait for the user: the tool
    // call returns right after it. openEditor: create_task opens it; create_note does not, because a note open in an
    // editor cannot be changed and the model may go on completing it (open_note_editor does it when asked).
    void OnNoteCreated(IKntService service, NoteExtendedDto note, bool openEditor = true);

    // The user asked to see a note in its edit form. Must not wait for the user, like OnNoteCreated.
    void OpenNoteEditor(IKntService service, NoteMinimalDto note) { }

    // False if changing the note now would be lost: saving an editor open with it would overwrite the change.
    bool CanChangeNote(Guid noteId) => true;

    // An action of the assistant changed the note, to show it changed where it is seen.
    void OnNoteChanged(IKntService service, Guid noteId) { }

    // KNote Atlas 2.1b2b (process_document, D22) and 6.2 (extract_knowledge, L6): whether this application runs the extended summaries, the
    // translations of the documents and the extractions in the background. Without it those tools are not offered.
    bool CanProcessDocuments => false;

    // The model of the repository for them (its recommended LLM, as the window «Extended summary»), or null if there is none.
    Task<AiProviderRef> GetDocumentModelAsync(IKntService service) => Task.FromResult<AiProviderRef>(null);

    // Its client, for the call that splits the request of an extraction in concepts (its card says them): a test gives another one.
    IChatClient CreateChatClient(AiProviderRef provider) => AiChatClientFactory.Create(provider);

    // The jobs of the AI lane of this application running or queued now (T.3a, T24): what a new one would wait for (the estimate).
    int AiJobsAhead() => 0;

    // Starts one in the background, with that model, or queues it behind other jobs (T.3a, T24): its run (QueuePosition, if it waits), or
    // why not (the user has too many queued...). Must not wait for it.
    Task<Result<DocumentProcessProgressDto>> StartDocumentProcessAsync(IKntService service, AiProviderRef provider, DocumentProcessRequestDto request)
    {
        var result = new Result<DocumentProcessProgressDto>();
        result.AddErrorMessage(AiTexts.IKNoteAiToolsHost_ThisApplicationCanTRunThis);
        return Task.FromResult(result);
    }
}

public sealed record AiNoteDestination(IKntService Service, FolderInfoDto Folder);
