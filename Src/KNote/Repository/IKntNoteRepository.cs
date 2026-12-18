using KNote.Model.Dto;
using KNote.Model;

namespace KNote.Repository;

public interface IKntNoteRepository : IDisposable
{
    Task<Result<List<NoteInfoDto>>> GetAllAsync();
    Task<Result<List<NoteMinimalDto>>> GetAllMinimalAsync();
    // The notes Home shows (by priority and topic, 25 at most): those of the Home folder, or of folderId.
    Task<Result<List<NoteInfoDto>>> HomeNotesAsync(Guid? folderId = null);
    Task<Result<NoteDto>> GetAsync(Guid noteId);
    Task<Result<NoteDto>> GetAsync(int noteNumber);
    Task<Result<List<NoteInfoDto>>> GetByFolderAsync(Guid folderId);
    Task<Result<List<NoteMinimalDto>>> GetByFolderMinimalAsync(Guid folderId);
    Task<Result<List<NoteInfoDto>>> GetFilterAsync(NotesFilterDto notesFilter);
    Task<Result<List<NoteMinimalDto>>> GetFilterMinimalAsync(NotesFilterDto notesFilter);
    Task<Result<List<NoteInfoDto>>> GetSearchAsync(NotesSearchDto notesSearch);
    Task<Result<List<NoteMinimalDto>>> GetSearchMinimalAsync(NotesSearchDto notesSearch);
    Task<Result<NoteDto>> NewAsync(NoteInfoDto entity = null);        
    // history: the row of the history of the change (KLogWriteDto), written in the same transaction as the note and its
    // attributes: if it can't be written, nothing is (H10). Null: nothing is noted. The same in the Patch methods below.
    Task<Result<NoteDto>> AddAsync(NoteDto entity, KLogWriteDto history = null);
    // keepModificationDate: only what belongs to the note but isn't its own data changed (its status, from its tasks and alarms):
    // it isn't «modified» (KNote Atlas, stage 2, D6).
    Task<Result<NoteDto>> UpdateAsync(NoteDto entity, bool keepModificationDate = false, KLogWriteDto history = null);
    // alsoTraceNoteTypeIds: the relations of the note (both ways) of these types, deleted in the same transaction (KNote Atlas, stage 3b:
    // the relations of KNote, which the readings of always do not give, B2; and no suggestion is left pointing to a deleted note).
    Task<Result> DeleteAsync(Guid id, KLogWriteDto history = null, IReadOnlyCollection<Guid> alsoTraceNoteTypeIds = null);
    Task<List<NoteKAttributeDto>> CompleteNoteAttributesAsync(List<NoteKAttributeDto> attributesNotes, Guid noteId, Guid? noteTypeId = null);
    Task<Result<List<ResourceDto>>> GetResourcesAsync(Guid noteId);
    // KNote Atlas, stage 4 (D14): these resources without their file (ContentArrayBytes null), for the lists of the search.
    Task<Result<List<ResourceDto>>> GetResourcesWithoutContentAsync(List<Guid> resourceIds);
    Task<Result<ResourceDto>> GetResourceAsync(Guid noteResourceId);
    // The resource of the note with this name, if there is one: the unique index of NoteId + Name, checked by the Service before
    // saving a resource, so that the user gets a message of the Service instead of the database's error.
    Task<Result<Guid?>> GetResourceIdByNameAsync(Guid noteId, string name);
    // The parts of a note (resources, tasks, alarms) with the row of the history of their note (history: KntHistory), in the
    // same transaction (H10): if it can't be noted, the part doesn't change. Without it, as always.
    Task<Result<ResourceDto>> AddResourceAsync(ResourceDto entity, KLogWriteDto history = null);
    Task<Result<ResourceDto>> UpdateResourceAsync(ResourceDto entity, KLogWriteDto history = null);
    // KNote Atlas, stage 4 (D12): writes the description of the AI and its model only if the resource is not locked and still
    // has the description and the file it was read with. Entity: whether it was written. The note is not touched.
    Task<Result<bool>> SaveResourceAiDescriptionAsync(Guid resourceId, string description, string model, string expectedDescription, string expectedName);
    // KNote Atlas, stage 4 (D10): locks the description of a resource as it is, only if it is still not locked, not the AI's
    // and the same text. Entity: whether it was locked. The note is not touched.
    Task<Result<bool>> LockResourceDescriptionAsync(Guid resourceId, string expectedDescription);
    // KNote Atlas, stage 4 (D10): the resources the AI could describe, without their content: not locked, not described by
    // the AI, of notes whose type is not one of these (KNote's own notes). Ordered by note and resource.
    Task<Result<List<ResourceInfoDto>>> GetResourcesToDescribeAsync(List<Guid> excludedNoteTypeIds = null);
    // KNote Atlas, stage 4 (D2): the text read of the documents (Resources.ExtractedText and ExtractedState), which no other
    // query of the resources reads. Of one resource (null: it doesn't exist), and of the resources of a note.
    Task<Result<ResourceTextDto>> GetResourceTextAsync(Guid resourceId);
    Task<Result<List<ResourceTextDto>>> GetResourceTextsAsync(Guid noteId);
    // KNote Atlas, stage 4 (4.4c): what was read of each resource of the notes whose type is not one of these (KNote's own),
    // without its text: for «Process pending resources», which reads the documents not read yet.
    Task<Result<List<ResourceTextDto>>> GetResourceTextStatesAsync(List<Guid> excludedNoteTypeIds = null);
    // Writes it only if the resource still has that file (expectedName). Entity: whether it was written. The note is not touched.
    Task<Result<bool>> SaveResourceTextAsync(Guid resourceId, string text, EnumExtractedState state, string expectedName);
    // Its file was replaced: what was read of it is forgotten.
    Task<Result> ClearResourceTextAsync(Guid resourceId);
    Task<Result> DeleteResourceAsync(Guid resourceId, KLogWriteDto history = null);
    Task<Result<List<NoteTaskDto>>> GetNoteTasksAsync(Guid noteId);
    // The tasks panel (TaskPanelRules in SQL; never the tasks of the query's ExcludeNoteTypeIds): how many tasks each
    // column has in the window (and how many the filters have without it), a page of a column in its order (Pending and
    // In progress by start, Resolved by end, the latest first), and, for a window without tasks, where the nearest are.
    Task<Result<TasksPanelCountsDto>> GetTasksPanelCountsAsync(TasksPanelQueryDto query);
    Task<Result<List<TaskPanelItemDto>>> GetTasksPanelPageAsync(TasksPanelQueryDto query, EnumTaskPanelColumn column, int skip, int take);
    Task<Result<TasksPanelNearestDto>> GetTasksPanelNearestAsync(TasksPanelQueryDto query);
    Task<Result<NoteTaskDto>> GetNoteTaskAsync(Guid noteTaskId);
    Task<Result<NoteTaskDto>> AddNoteTaskAsync(NoteTaskDto entity, KLogWriteDto history = null);
    Task<Result<NoteTaskDto>> UpdateNoteTaskAsync(NoteTaskDto entity, KLogWriteDto history = null);
    Task<Result> DeleteNoteTaskAsync(Guid noteTaskId, KLogWriteDto history = null);
    Task<Result<List<KMessageDto>>> GetMessagesAsync(Guid noteId);
    Task<Result<KMessageDto>> GetMessageAsync(Guid messageId);
    Task<Result<KMessageDto>> AddMessageAsync(KMessageDto entity, KLogWriteDto history = null);
    Task<Result<KMessageDto>> UpdateMessageAsync(KMessageDto entity, KLogWriteDto history = null);
    Task<Result> DeleteMessageAsync(Guid messageId, KLogWriteDto history = null);
    Task<Result<int>> CountNotesInFolderAsync(Guid folderId);
    // KNote Atlas 2.2: every note with what the noise policy needs (its folder, its type and its tags), without its texts.
    Task<Result<List<NoteClassificationDto>>> GetClassificationsAsync();
    // KNote Atlas, stage 5 (K11): the topic and the text of these notes (the ones that exist), and nothing else. The caller reads them by pages.
    Task<Result<List<NoteTextDto>>> GetNoteTextsAsync(IReadOnlyCollection<Guid> noteIds);
    // KNote Atlas, stage 6 (L11): the notes not modified since then whose stored text is shorter than this, without resources, tasks or
    // alarms that are on.
    Task<Result<List<Guid>>> GetForgottenNoteIdsAsync(DateTime before, int maxStoredCharacters);
    // KNote Atlas 2.3 (D6): the notes modified in [from, to) or with a task that started (StartDate or, without it, its creation) or
    // ended (EndDate) in it, with their texts and how many tasks (and with activity in it), resources and relations (both ways).
    // KNote Atlas 3a.3 (A10): also these notes (the ones the history says were changed in the period), with the same counts.
    Task<Result<List<NoteSelectionSourceDto>>> GetSelectionSourcesAsync(DateTime from, DateTime to, IReadOnlyCollection<Guid> alsoNoteIds = null);
    // The index «By concept» of a period summary: the values (not empty) of these attributes in every note.
    Task<Result<List<NoteAttributeValueDto>>> GetAttributeValuesAsync(IReadOnlyCollection<Guid> kattributeIds);
    Task<Result<int>> CountMessagesByUserAsync(Guid userId);
    Task<Result<int>> CountWindowsByUserAsync(Guid userId);
    Task<Result<int>> CountTasksByUserAsync(Guid userId);
    Task<Result<WindowDto>> GetWindowAsync(Guid noteId, Guid userId);
    Task<Result<WindowDto>> AddWindowAsync(WindowDto entity);
    Task<Result<WindowDto>> UpdateWindowAsync(WindowDto entity);
    Task<Result<List<Guid>>> GetVisibleNotesIdAsync(Guid userId);
    /// <summary>Which of these notes exist (the history: «Repository changes», H28).</summary>
    Task<Result<List<Guid>>> GetExistingNoteIdsAsync(IReadOnlyCollection<Guid> noteIds);
    /// <summary>The number, topic and type of these notes, those that exist (the notes a background job touched, T45).</summary>
    Task<Result<List<NoteTitleDto>>> GetNoteTitlesAsync(IReadOnlyCollection<Guid> noteIds);
    Task<Result<List<Guid>>> GetAlarmNotesIdAsync(Guid userId, EnumNotificationType? notificationType = null);
    // The due alarms of a type (activated, AlarmDateTime <= now, of a note) of a user or, with userId null, of every
    // user, consumed: each one rescheduled or deactivated (ApplyAlarmControl) with a conditional update (still activated
    // and due), so an alarm is returned once even if several consumers check at the same time (ClientWin, the Server,
    // two tabs). They are returned as they were when due (with UserFullName), so a caller can put one back as it was
    // (UpdateMessageAsync), e.g. when its email couldn't be sent.
    Task<Result<List<KMessageDto>>> ConsumeDueMessagesAsync(Guid? userId, EnumNotificationType notificationType);
    // The alarms the alarms calendar may show in the filter's range (of a note, with a date, of the filter's user and
    // types; deactivated ones only if it asks for them): those whose AlarmDateTime is in the range and every activated
    // periodic one, with their note's number, topic and creation date. The Service expands their occurrences.
    Task<Result<List<AlarmCalendarItemDto>>> GetCalendarAlarmsAsync(AlarmsCalendarFilterDto filter);
    Task<Result<bool>> PatchFolderAsync(Guid noteId, Guid folderId, KLogWriteDto history = null);
    // The tags change as NoteChangeRules.ChangeTag says.
    Task<Result<bool>> PatchChangeTagsAsync(Guid noteId, string oldTag, string newTag, KLogWriteDto history = null);
}
