using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model;
using KNote.Service.Core;

namespace KNote.Service.Interfaces;

public interface IKntNoteService
{
    Task<Result<List<NoteInfoDto>>> GetAllAsync();
    Task<Result<List<NoteMinimalDto>>> GetAllMinimalAsync();
    Task<Result<List<NoteInfoDto>>> HomeNotesAsync();
    // The same for one of the folders inside Home (only its direct children: the Web shows them without
    // signing in, so no other folder can be read this way).
    Task<Result<List<NoteInfoDto>>> HomeNotesAsync(Guid folderId);
    Task<Result<NoteDto>> GetAsync(Guid noteId);
    Task<Result<NoteDto>> GetAsync(int noteNumber);
    // The note a citation (#123) opens: none if it does not exist or is a system note (KntConst.IsSystemNoteType).
    Task<Result<NoteMinimalDto>> GetCitedNoteAsync(int noteNumber);
    Task<Result<NoteExtendedDto>> GetExtendedAsync(Guid noteId);
    Task<Result<List<NoteInfoDto>>> GetByFolderAsync(Guid folderId);
    Task<Result<List<NoteMinimalDto>>> GetByFolderMinimalAsync(Guid folderId);
    Task<Result<List<NoteInfoDto>>> GetFilterAsync(NotesFilterDto notesFilter);
    Task<Result<List<NoteMinimalDto>>> GetFilterMinimalAsync(NotesFilterDto notesFilter);
    Task<Result<List<NoteInfoDto>>> GetSearchAsync(NotesSearchDto notesSearch);
    Task<Result<List<NoteMinimalDto>>> GetSearchMinimalAsync(NotesSearchDto notesSearch);
    Task<Result<NoteDto>> NewAsync(NoteInfoDto entity = null);
    Task<Result<NoteExtendedDto>> NewExtendedAsync(NoteInfoDto entity = null);
    // An existing note keeps its modification date unless its own data changed (NoteChangeRules, KNote Atlas, stage 2, D6).
    Task<Result<NoteDto>> SaveAsync(NoteDto entity, bool updateStatus = true);
    Task<Result<NoteExtendedDto>> SaveExtendedAsync(NoteExtendedDto entity);       
    Task<Result<NoteDto>> DeleteAsync(Guid noteId);
    Task<Result<NoteExtendedDto>> DeleteExtendedAsync(Guid noteId);
    Task<Result<List<ResourceDto>>> GetResourcesAsync(Guid noteId);
    Task<Result<List<ResourceInfoDto>>> GetResourcesInfoAsync(Guid noteId);
    Task<Result<ResourceDto>> GetResourceAsync(Guid resourceId);
    Task<Result<ResourceDto>> SaveResourceAsync(ResourceDto entity, bool forceNew = false);
    Task<Result<ResourceInfoDto>> SaveResourceAsync(ResourceInfoDto resourceInfo, bool forceNew = false);
    /// <summary>
    /// A new resource of a note with its file read as it comes (KNote Atlas, stage 4, D6: up to KntConst.MaxLenNoteResourceFile),
    /// written to the folder of the resources without loading it whole or, kept in the database, read in memory. Its name
    /// (the file's) gets a prefix of its own. Staff.
    /// </summary>
    Task<Result<ResourceInfoDto>> UploadResourceAsync(ResourceDto resource, Stream content, long length);
    Task<Result<ResourceDto>> DeleteResourceAsync(Guid resourceId);
    Task<Result<ResourceInfoDto>> DeleteResourceInfoAsync(Guid id);
    Task<Result<List<NoteTaskDto>>> GetNoteTasksAsync(Guid noteId);
    // The tasks panel of the web: the tasks of a time window by column (TasksWindow, TaskPanelRules), or a page of one.
    Task<Result<TasksPanelDto>> GetTasksPanelAsync(TasksPanelFilterDto filter);
    Task<Result<NoteTaskDto>> GetNoteTaskAsync(Guid noteTaskId);
    Task<Result<NoteTaskDto>> SaveNoteTaskAsync(NoteTaskDto entityInfo, bool forceNew = false);
    Task<Result<NoteTaskDto>> DeleteNoteTaskAsync(Guid noteTaskId);
    Task<Result<List<KMessageDto>>> GetMessagesAsync(Guid noteId);
    Task<Result<KMessageDto>> GetMessageAsync(Guid messageId);
    // A new alarm of the note with its default values (not saved).
    Task<Result<KMessageDto>> NewMessageAsync(Guid noteId);
    Task<Result<KMessageDto>> SaveMessageAsync(KMessageDto entity, bool forceNew = false);
    Task<Result<KMessageDto>> DeleteMessageAsync(Guid messageId);
    Task<Result<List<TraceNoteDto>>> GetTraceNotesFromAsync(Guid noteId);
    Task<Result<List<TraceNoteDto>>> GetTraceNotesToAsync(Guid noteId);
    Task<Result<TraceNoteDto>> SaveTraceNoteAsync(TraceNoteDto entity, bool forceNew = false);
    Task<Result<TraceNoteDto>> DeleteTraceNoteAsync(Guid traceNoteId);
    Task<Result<WindowDto>> GetWindowAsync(Guid noteId, Guid userId);
    Task<Result<WindowDto>> SaveWindowAsync(WindowDto entity, bool forceNew = false);
    Task<Result<List<Guid>>> GetVisibleNotesIdAsync(string userName);
    Task<Result<List<Guid>>> GetAlarmNotesIdAsync(string userName, EnumNotificationType? notificationType = null);
    // The due alarms of a type, consumed (each one returned once): of the user running the service, or of every user.
    Task<Result<List<KMessageDto>>> ConsumeDueAlarmsAsync(EnumNotificationType notificationType);
    Task<Result<List<KMessageDto>>> ConsumeAllUsersDueAlarmsAsync(EnumNotificationType notificationType);
    // The Application info notices of the user running the service for those alarms (the ones still valid).
    Task<Result<List<AlarmNoticeDto>>> GetAlarmNoticesAsync(List<Guid> messageIds);
    // The alarms calendar of the web: the alarms that fire in the filter's range and their occurrences (AlarmOccurrences).
    Task<Result<AlarmsCalendarDto>> GetAlarmsCalendarAsync(AlarmsCalendarFilterDto filter);

    // KNote Atlas, stage 6 (L10-L12): what could be tidied up, calculated each time without the AI: possible duplicates, short forgotten
    // notes, folders with nothing or one note and lost files; of each, maxItems at most. Staff.
    Task<Result<HygieneReportDto>> GetHygieneReportAsync(int maxItems = HygieneRules.MaxItems);

    #region Utils 
    Task<Result<bool>> UtilPatchFolderAsync(Guid noteId, Guid folderId);
    Task<Result<bool>> UtilPatchChangeTagsAsync(Guid noteId, string oldTag, string newTag);        
    Task<List<NoteKAttributeDto>> UtilCompleteNoteAttributesAsync(List<NoteKAttributeDto> attributesNotes, Guid noteId, Guid? noteTypeId = null);
    string UtilGetNoteStatus(List<NoteTaskDto> tasks, List<KMessageDto> messages);
    (string, string) UtilGetResourceUrls(ResourceDto resource);
    bool UtilManageResourceContent(ResourceDto resource, bool forceUpdateDto = true, bool readContent = true);
    string UtilGetResourceFilePath(ResourceDto resource);
    string UtilGetResourceFileUrl(string container, string fileName);
    string UtilGetDefaultNewResourceContainer();
    string UtilUpdateResourceInDescriptionForRead(string description, bool considerRootPath = false);
    string UtilUpdateResourceInDescriptionForWrite(string description, bool considerRootPath = false);
    string UtilHtmlToMarkdown(string html);
    // The HTML of a note's description (Markdown, with HTML of its own), made safe to show (KntHtmlSanitizer).
    string UtilMarkdownToHtml(string markdown);
    // The HTML of a note (e.g. a description written in ClientWin's HTML editor), made safe to show.
    string UtilSanitizeHtml(string html);
    #endregion
}
