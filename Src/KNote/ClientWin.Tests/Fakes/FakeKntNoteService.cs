using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Interfaces;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>
/// Minimal IKntNoteService test double: only the members exercised by the tests have a working
/// implementation (via settable delegates); everything else throws, so an unexpectedly-touched
/// member fails loudly instead of silently returning a default value.
/// </summary>
internal class FakeKntNoteService : IKntNoteService
{
    public Func<NoteExtendedDto, Task<Result<NoteExtendedDto>>>? SaveExtendedAsyncImpl { get; set; }
    public Func<Guid, Task<Result<NoteExtendedDto>>>? DeleteExtendedAsyncImpl { get; set; }
    public Func<Guid, Task<Result<NoteExtendedDto>>>? GetExtendedAsyncImpl { get; set; }
    public Func<int, Task<Result<NoteMinimalDto>>>? GetCitedNoteAsyncImpl { get; set; }
    public Func<NoteTaskDto, bool, Task<Result<NoteTaskDto>>>? SaveNoteTaskAsyncImpl { get; set; }
    public Func<NotesSearchDto, Task<Result<List<NoteMinimalDto>>>>? GetSearchMinimalAsyncImpl { get; set; }
    public Func<NotesFilterDto, Task<Result<List<NoteMinimalDto>>>>? GetFilterMinimalAsyncImpl { get; set; }
    public Func<Task<Result<List<NoteMinimalDto>>>>? GetAllMinimalAsyncImpl { get; set; }
    public Func<int, Task<Result<HygieneReportDto>>>? GetHygieneReportAsyncImpl { get; set; }
    public Func<string, string>? UtilMarkdownToHtmlImpl { get; set; }
    public Func<string, string>? UtilSanitizeHtmlImpl { get; set; }
    public Func<ResourceDto, string>? UtilGetResourceFilePathImpl { get; set; }
    public Func<Guid, Task<Result<NoteDto>>>? GetByIdAsyncImpl { get; set; }
    public Func<NoteDto, Task<Result<NoteDto>>>? SaveAsyncImpl { get; set; }
    public Func<Guid, Guid, Task<Result<WindowDto>>>? GetWindowAsyncImpl { get; set; }
    public Func<WindowDto, Task<Result<WindowDto>>>? SaveWindowAsyncImpl { get; set; }
    public Func<int, Task<Result<NoteDto>>>? GetByNumberAsyncImpl { get; set; }
    public Func<string, EnumNotificationType?, Task<Result<List<Guid>>>>? GetAlarmNotesIdAsyncImpl { get; set; }
    public Func<EnumNotificationType, Task<Result<List<KMessageDto>>>>? ConsumeDueAlarmsAsyncImpl { get; set; }
    public Func<NoteInfoDto, Task<Result<NoteExtendedDto>>>? NewExtendedAsyncImpl { get; set; }
    public Func<NotesFilterDto, Task<Result<List<NoteInfoDto>>>>? GetFilterAsyncImpl { get; set; }
    public Func<Guid, Task<Result<List<NoteMinimalDto>>>>? GetByFolderMinimalAsyncImpl { get; set; }
    public Func<Guid, Task<Result<List<TraceNoteDto>>>>? GetTraceNotesFromAsyncImpl { get; set; }
    public Func<Guid, Task<Result<List<TraceNoteDto>>>>? GetTraceNotesToAsyncImpl { get; set; }
    public Func<TraceNoteDto, bool, Task<Result<TraceNoteDto>>>? SaveTraceNoteAsyncImpl { get; set; }
    public Func<Guid, Task<Result<KMessageDto>>>? GetMessageAsyncImpl { get; set; }

    public Task<Result<NoteExtendedDto>> SaveExtendedAsync(NoteExtendedDto entity) =>
        (SaveExtendedAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveExtendedAsync)} not configured for this test"))(entity);

    public Task<Result<NoteExtendedDto>> DeleteExtendedAsync(Guid noteId) =>
        (DeleteExtendedAsyncImpl ?? throw new NotSupportedException($"{nameof(DeleteExtendedAsync)} not configured for this test"))(noteId);

    public Task<Result<NoteTaskDto>> SaveNoteTaskAsync(NoteTaskDto entityInfo, bool forceNew = false) =>
        (SaveNoteTaskAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveNoteTaskAsync)} not configured for this test"))(entityInfo, forceNew);

    public Task<Result<List<NoteInfoDto>>> GetAllAsync() => throw new NotSupportedException();
    public Task<Result<List<NoteMinimalDto>>> GetAllMinimalAsync() =>
        (GetAllMinimalAsyncImpl ?? throw new NotSupportedException($"{nameof(GetAllMinimalAsync)} not configured for this test"))();
    public Task<Result<List<NoteInfoDto>>> HomeNotesAsync() => throw new NotSupportedException();
    public Task<Result<List<NoteInfoDto>>> HomeNotesAsync(Guid folderId) => throw new NotSupportedException();
    public Task<Result<NoteDto>> GetAsync(Guid noteId) =>
        (GetByIdAsyncImpl ?? throw new NotSupportedException($"{nameof(GetAsync)}(Guid) not configured for this test"))(noteId);
    public Task<Result<NoteMinimalDto>> GetCitedNoteAsync(int noteNumber) =>
        (GetCitedNoteAsyncImpl ?? throw new NotSupportedException($"{nameof(GetCitedNoteAsync)} not configured for this test"))(noteNumber);

    public Task<Result<NoteDto>> GetAsync(int noteNumber) =>
        (GetByNumberAsyncImpl ?? throw new NotSupportedException($"{nameof(GetAsync)}(int) not configured for this test"))(noteNumber);
    public Task<Result<NoteExtendedDto>> GetExtendedAsync(Guid noteId) =>
        (GetExtendedAsyncImpl ?? throw new NotSupportedException($"{nameof(GetExtendedAsync)} not configured for this test"))(noteId);
    public Task<Result<List<NoteInfoDto>>> GetByFolderAsync(Guid folderId) => throw new NotSupportedException();
    public Task<Result<List<NoteMinimalDto>>> GetByFolderMinimalAsync(Guid folderId) =>
        (GetByFolderMinimalAsyncImpl ?? throw new NotSupportedException($"{nameof(GetByFolderMinimalAsync)} not configured for this test"))(folderId);
    public Task<Result<List<NoteInfoDto>>> GetFilterAsync(NotesFilterDto notesFilter) =>
        (GetFilterAsyncImpl ?? throw new NotSupportedException($"{nameof(GetFilterAsync)} not configured for this test"))(notesFilter);
    public Task<Result<List<NoteMinimalDto>>> GetFilterMinimalAsync(NotesFilterDto notesFilter) =>
        (GetFilterMinimalAsyncImpl ?? throw new NotSupportedException($"{nameof(GetFilterMinimalAsync)} not configured for this test"))(notesFilter);
    public Task<Result<List<NoteInfoDto>>> GetSearchAsync(NotesSearchDto notesSearch) => throw new NotSupportedException();
    public Task<Result<HygieneReportDto>> GetHygieneReportAsync(int maxItems = KNote.Model.Core.HygieneRules.MaxItems) =>
        (GetHygieneReportAsyncImpl ?? throw new NotSupportedException($"{nameof(GetHygieneReportAsync)} not configured for this test"))(maxItems);
    public Task<Result<List<NoteMinimalDto>>> GetSearchMinimalAsync(NotesSearchDto notesSearch) =>
        (GetSearchMinimalAsyncImpl ?? throw new NotSupportedException($"{nameof(GetSearchMinimalAsync)} not configured for this test"))(notesSearch);
    public Task<Result<NoteDto>> NewAsync(NoteInfoDto entity = null) => throw new NotSupportedException();
    public Task<Result<NoteExtendedDto>> NewExtendedAsync(NoteInfoDto entity = null) =>
        (NewExtendedAsyncImpl ?? throw new NotSupportedException($"{nameof(NewExtendedAsync)} not configured for this test"))(entity);
    public Task<Result<NoteDto>> SaveAsync(NoteDto entity, bool updateStatus = true) =>
        (SaveAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveAsync)} not configured for this test"))(entity);
    public Task<Result<NoteDto>> DeleteAsync(Guid noteId) => throw new NotSupportedException();
    public Task<Result<List<ResourceDto>>> GetResourcesAsync(Guid noteId) => throw new NotSupportedException();
    public Task<Result<List<ResourceInfoDto>>> GetResourcesInfoAsync(Guid noteId) => throw new NotSupportedException();
    public Task<Result<ResourceDto>> GetResourceAsync(Guid resourceId) => throw new NotSupportedException();
    public Task<Result<ResourceDto>> SaveResourceAsync(ResourceDto entity, bool forceNew = false) => throw new NotSupportedException();
    public Task<Result<ResourceInfoDto>> SaveResourceAsync(ResourceInfoDto resourceInfo, bool forceNew = false) => throw new NotSupportedException();
    public Task<Result<ResourceInfoDto>> UploadResourceAsync(ResourceDto resource, System.IO.Stream content, long length) => throw new NotSupportedException();
    public Task<Result<ResourceDto>> DeleteResourceAsync(Guid resourceId) => throw new NotSupportedException();
    public Task<Result<ResourceInfoDto>> DeleteResourceInfoAsync(Guid id) => throw new NotSupportedException();
    public Task<Result<List<NoteTaskDto>>> GetNoteTasksAsync(Guid noteId) => throw new NotSupportedException();
    public Task<Result<TasksPanelDto>> GetTasksPanelAsync(TasksPanelFilterDto filter) => throw new NotSupportedException();
    public Task<Result<NoteTaskDto>> GetNoteTaskAsync(Guid noteTaskId) => throw new NotSupportedException();
    public Task<Result<NoteTaskDto>> DeleteNoteTaskAsync(Guid noteTaskId) => throw new NotSupportedException();
    public Task<Result<List<KMessageDto>>> GetMessagesAsync(Guid noteId) => throw new NotSupportedException();
    public Task<Result<KMessageDto>> GetMessageAsync(Guid messageId) =>
        (GetMessageAsyncImpl ?? throw new NotSupportedException($"{nameof(GetMessageAsync)} not configured for this test"))(messageId);
    public Task<Result<KMessageDto>> NewMessageAsync(Guid noteId) => throw new NotSupportedException();
    public Task<Result<KMessageDto>> SaveMessageAsync(KMessageDto entity, bool forceNew = false) => throw new NotSupportedException();
    public Task<Result<KMessageDto>> DeleteMessageAsync(Guid messageId) => throw new NotSupportedException();
    public Task<Result<List<TraceNoteDto>>> GetTraceNotesFromAsync(Guid noteId) =>
        (GetTraceNotesFromAsyncImpl ?? throw new NotSupportedException($"{nameof(GetTraceNotesFromAsync)} not configured for this test"))(noteId);
    public Task<Result<List<TraceNoteDto>>> GetTraceNotesToAsync(Guid noteId) =>
        (GetTraceNotesToAsyncImpl ?? throw new NotSupportedException($"{nameof(GetTraceNotesToAsync)} not configured for this test"))(noteId);
    public Task<Result<TraceNoteDto>> SaveTraceNoteAsync(TraceNoteDto entity, bool forceNew = false) =>
        (SaveTraceNoteAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveTraceNoteAsync)} not configured for this test"))(entity, forceNew);
    public Task<Result<TraceNoteDto>> DeleteTraceNoteAsync(Guid traceNoteId) => throw new NotSupportedException();
    public Task<Result<WindowDto>> GetWindowAsync(Guid noteId, Guid userId) =>
        (GetWindowAsyncImpl ?? throw new NotSupportedException($"{nameof(GetWindowAsync)} not configured for this test"))(noteId, userId);
    public Task<Result<WindowDto>> SaveWindowAsync(WindowDto entity, bool forceNew = false) =>
        (SaveWindowAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveWindowAsync)} not configured for this test"))(entity);
    public Task<Result<List<Guid>>> GetVisibleNotesIdAsync(string userName) => throw new NotSupportedException();
    public Task<Result<List<Guid>>> GetAlarmNotesIdAsync(string userName, EnumNotificationType? notificationType = null) =>
        GetAlarmNotesIdAsyncImpl?.Invoke(userName, notificationType) ?? throw new NotSupportedException();
    public Task<Result<List<KMessageDto>>> ConsumeDueAlarmsAsync(EnumNotificationType notificationType) =>
        ConsumeDueAlarmsAsyncImpl?.Invoke(notificationType) ?? throw new NotSupportedException();
    public Task<Result<List<KMessageDto>>> ConsumeAllUsersDueAlarmsAsync(EnumNotificationType notificationType) => throw new NotSupportedException();
    public Task<Result<List<AlarmNoticeDto>>> GetAlarmNoticesAsync(List<Guid> messageIds) => throw new NotSupportedException();
    public Task<Result<AlarmsCalendarDto>> GetAlarmsCalendarAsync(AlarmsCalendarFilterDto filter) => throw new NotSupportedException();
    public Task<Result<bool>> UtilPatchFolderAsync(Guid noteId, Guid folderId) => throw new NotSupportedException();
    public Task<Result<bool>> UtilPatchChangeTagsAsync(Guid noteId, string oldTag, string newTag) => throw new NotSupportedException();
    public Task<List<NoteKAttributeDto>> UtilCompleteNoteAttributesAsync(List<NoteKAttributeDto> attributesNotes, Guid noteId, Guid? noteTypeId = null) => throw new NotSupportedException();
    public string UtilGetNoteStatus(List<NoteTaskDto> tasks, List<KMessageDto> messages) => throw new NotSupportedException();
    public (string, string) UtilGetResourceUrls(ResourceDto resource) => throw new NotSupportedException();
    public bool UtilManageResourceContent(ResourceDto resource, bool forceUpdateDto = true, bool readContent = true) => throw new NotSupportedException();
    public string UtilGetResourceFilePath(ResourceDto resource) =>
        (UtilGetResourceFilePathImpl ?? throw new NotSupportedException($"{nameof(UtilGetResourceFilePath)} not configured for this test"))(resource);
    public string UtilGetResourceFileUrl(string container, string fileName) => throw new NotSupportedException();
    public string UtilGetDefaultNewResourceContainer() => throw new NotSupportedException();
    public string UtilUpdateResourceInDescriptionForRead(string description, bool considerRootPath = false) => throw new NotSupportedException();
    public string UtilUpdateResourceInDescriptionForWrite(string description, bool considerRootPath = false) => throw new NotSupportedException();
    public string UtilHtmlToMarkdown(string html) => throw new NotSupportedException();
    public string UtilMarkdownToHtml(string markdown) =>
        (UtilMarkdownToHtmlImpl ?? throw new NotSupportedException($"{nameof(UtilMarkdownToHtml)} not configured for this test"))(markdown);
    public string UtilSanitizeHtml(string html) =>
        (UtilSanitizeHtmlImpl ?? throw new NotSupportedException($"{nameof(UtilSanitizeHtml)} not configured for this test"))(html);
}
