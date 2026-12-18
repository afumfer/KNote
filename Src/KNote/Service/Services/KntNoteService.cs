using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Data;
using System.IO;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Interfaces;
using KNote.Service.Core;
using KNote.Service.ServicesCommands;
using Markdig;
using Microsoft.Extensions.Logging;

namespace KNote.Service.Services;

public class KntNoteService : KntServiceBase, IKntNoteService
{
    #region Constructor

    public KntNoteService(IKntService service) : base(service)
    {

    }

    #endregion

    #region IKntNoteService

    public async Task<Result<List<NoteInfoDto>>> GetAllAsync()
    {
        var command = new KntNotesGetAllAsyncCommand(Service);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<NoteMinimalDto>>> GetAllMinimalAsync()
    {
        var command = new KntNotesGetMinimalAllAsyncCommand(Service);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<NoteInfoDto>>> HomeNotesAsync()
    {     
        var command = new KntNotesHomeAllAsyncCommand(Service);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<NoteInfoDto>>> HomeNotesAsync(Guid folderId)
    {
        var command = new KntNotesHomeFolderAsyncCommand(Service, folderId);
        return await ExecuteCommand(command);
    }

    public async Task <Result<NoteDto>> GetAsync(Guid noteId)
    {        
        var command = new KntNotesGetAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteMinimalDto>> GetCitedNoteAsync(int noteNumber)
    {
        var command = new KntNotesGetCitedNoteAsyncCommand(Service, noteNumber);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteDto>> GetAsync(int noteNumber)
    {        
        var command = new KntNotesGetByNumberAsyncCommand(Service, noteNumber);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteExtendedDto>> GetExtendedAsync(Guid noteId)
    {
        var command = new KntNotesGetExtendedAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<NoteInfoDto>>> GetByFolderAsync(Guid folderId)
    {
        var command = new KntNotesGetByFolderAsyncCommand(Service, folderId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<NoteMinimalDto>>> GetByFolderMinimalAsync(Guid folderId)
    {
        var command = new KntNotesGetMinimalByFolderAsyncCommand(Service, folderId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<NoteInfoDto>>> GetFilterAsync(NotesFilterDto notesFilter)
    {     
        var command = new KntNotesGetFilterAsyncCommand(Service, notesFilter);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<NoteMinimalDto>>> GetFilterMinimalAsync(NotesFilterDto notesFilter)
    {
        var command = new KntNotesGetMinimalFilterAsyncCommand(Service, notesFilter);
        return await ExecuteCommand(command);

    }

    public async Task<Result<List<NoteInfoDto>>> GetSearchAsync(NotesSearchDto notesSearch)
    {        
        var command = new KntNotesGetSearchAsyncCommand(Service, notesSearch);
        return await ExecuteCommand(command);
    }

    public async Task<Result<HygieneReportDto>> GetHygieneReportAsync(int maxItems = HygieneRules.MaxItems) =>
        await ExecuteCommand(new KntNotesGetHygieneReportAsyncCommand(Service, maxItems));

    public async Task<Result<List<NoteMinimalDto>>> GetSearchMinimalAsync(NotesSearchDto notesSearch)
    {
        var command = new KntNotesGetMinimalSearchAsyncCommand(Service, notesSearch);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteDto>> NewAsync(NoteInfoDto entityInfo = null)
    {
        var command = new KntNotesNewAsyncCommand(Service, entityInfo);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteExtendedDto>> NewExtendedAsync(NoteInfoDto entityInfo = null)
    {
        var command = new KntNotesNewExtendedAsyncCommand(Service, entityInfo);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteDto>> SaveAsync(NoteDto entity, bool updateStatus = true)
    {
        var command = new KntNotesSaveAsyncCommand(Service, entity, updateStatus);
        return await ExecuteCommand(command);
    }
    
    public async Task<Result<NoteExtendedDto>> SaveExtendedAsync(NoteExtendedDto entity)
    {
        var command = new KntNotesSaveExtendedAsyncCommand(Service, entity);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteDto>> DeleteAsync(Guid id)
    {
        var command = new KntNotesDeleteAsyncCommand(Service, id);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteExtendedDto>> DeleteExtendedAsync(Guid id)
    {
        var command = new KntNotesDeleteExtendedAsyncCommand(Service, id);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<ResourceDto>>> GetResourcesAsync(Guid noteId)
    {
        var command = new KntNotesGetResourcesAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<ResourceInfoDto>>> GetResourcesInfoAsync(Guid noteId)
    {
        var command = new KntNotesGetResourcesInfoAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<ResourceDto>> GetResourceAsync(Guid resourceId)
    {
        var command = new KntNotesGetResourceAsyncCommand(Service, resourceId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<ResourceDto>> SaveResourceAsync(ResourceDto resource, bool forceNew = false)
    {
        var command = new KntNotesSaveResourceAsyncCommand(Service, resource, forceNew);
        return await ExecuteCommand(command);
    }

    public async Task<Result<ResourceInfoDto>> SaveResourceAsync(ResourceInfoDto resourceInfo, bool forceNew = false)
    {
        var command = new KntNotesSaveResourceInfoAsyncCommand(Service, resourceInfo, forceNew);
        return await ExecuteCommand(command);
    }

    public async Task<Result<ResourceInfoDto>> UploadResourceAsync(ResourceDto resource, Stream content, long length)
    {
        var command = new KntNotesUploadResourceAsyncCommand(Service, new KntResourceUploadParam(resource, content, length));
        return await ExecuteCommand(command);
    }

    public async Task<Result<ResourceDto>> DeleteResourceAsync(Guid id)
    {
        var command = new KntNotesDeleteResourceAsyncCommand(Service, id);
        return await ExecuteCommand(command);
    }

    public async Task<Result<ResourceInfoDto>> DeleteResourceInfoAsync(Guid id)
    {
        var command = new KntNotesDeleteResourceInfoAsyncCommand(Service, id);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<NoteTaskDto>>> GetNoteTasksAsync(Guid idNote)
    {
        var command = new KntNotesGetNoteTasksAsyncCommand(Service, idNote);
        return await ExecuteCommand(command);
    }

    public async Task<Result<TasksPanelDto>> GetTasksPanelAsync(TasksPanelFilterDto filter)
    {
        var command = new KntNotesGetTasksPanelAsyncCommand(Service, filter);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteTaskDto>> GetNoteTaskAsync(Guid noteTaskId)
    {
        var command = new KntNotesGetNoteTaskAsyncCommand(Service, noteTaskId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteTaskDto>> SaveNoteTaskAsync(NoteTaskDto entity, bool forceNew = false)
    {
        var command = new KntNotesSaveNoteTaskAsyncCommand(Service, entity, forceNew);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteTaskDto>> DeleteNoteTaskAsync(Guid id)
    {
        var command = new KntNotesDeleteNoteTaskAsyncCommand(Service, id);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<KMessageDto>>> GetMessagesAsync(Guid noteId)
    {
        var command = new KntNotesGetMessagesAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<KMessageDto>> GetMessageAsync(Guid messageId)
    {        
        var command = new KntNotesGetMessageAsyncCommand(Service, messageId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<KMessageDto>> NewMessageAsync(Guid noteId)
    {
        var command = new KntNotesNewMessageAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<KMessageDto>> SaveMessageAsync(KMessageDto entity, bool forceNew = false)
    {
        var command = new KntNotesSaveMessageAsyncCommand(Service, entity, forceNew);
        return await ExecuteCommand(command);
    }

    public async Task<Result<KMessageDto>> DeleteMessageAsync(Guid messageId)
    {
        var command = new KntNotesDeleteMessageAsyncCommand(Service, messageId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<TraceNoteDto>>> GetTraceNotesFromAsync(Guid noteId)
    {
        var command = new KntNotesGetTraceNotesFromAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<TraceNoteDto>>> GetTraceNotesToAsync(Guid noteId)
    {
        var command = new KntNotesGetTraceNotesToAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<TraceNoteDto>> SaveTraceNoteAsync(TraceNoteDto entity, bool forceNew = false)
    {
        var command = new KntNotesSaveTraceNoteAsyncCommand(Service, entity, forceNew);
        return await ExecuteCommand(command);
    }

    public async Task<Result<TraceNoteDto>> DeleteTraceNoteAsync(Guid traceNoteId)
    {
        var command = new KntNotesDeleteTraceNoteAsyncCommand(Service, traceNoteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<WindowDto>> GetWindowAsync(Guid noteId, Guid userId)
    {     
        var command = new KntNotesGetWindowAsyncCommand(Service, noteId, userId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<WindowDto>> SaveWindowAsync(WindowDto entity, bool forceNew = false)
    {
        var command = new KntNotesSaveWindowAsyncCommand(Service, entity, forceNew);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<Guid>>> GetVisibleNotesIdAsync(string userName)
    {
        var command = new KntNotesGetVisibleNotesIdAsyncCommand(Service, userName);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<KMessageDto>>> ConsumeDueAlarmsAsync(EnumNotificationType notificationType)
    {
        var command = new KntNotesConsumeDueAlarmsAsyncCommand(Service, notificationType);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<KMessageDto>>> ConsumeAllUsersDueAlarmsAsync(EnumNotificationType notificationType)
    {
        var command = new KntNotesConsumeAllUsersDueAlarmsAsyncCommand(Service, notificationType);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<AlarmNoticeDto>>> GetAlarmNoticesAsync(List<Guid> messageIds)
    {
        var command = new KntNotesGetAlarmNoticesAsyncCommand(Service, messageIds);
        return await ExecuteCommand(command);
    }

    public async Task<Result<AlarmsCalendarDto>> GetAlarmsCalendarAsync(AlarmsCalendarFilterDto filter)
    {
        var command = new KntNotesGetAlarmsCalendarAsyncCommand(Service, filter);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<Guid>>> GetAlarmNotesIdAsync(string userName, EnumNotificationType? notificationType = null)
    {
        var command = new KntNotesGetAlarmNotesIdAsyncCommand(Service, userName, notificationType);
        return await ExecuteCommand(command);
    }

    #endregion

    #region Utils

    public async Task<Result<bool>> UtilPatchFolderAsync(Guid noteId, Guid folderId)
    {
        var command = new KntNotesPatchFolderAsyncCommand(Service, noteId, folderId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<bool>> UtilPatchChangeTagsAsync(Guid noteId, string oldTag, string newTag)
    {        
        var command = new KntNotesPatchChangeTagsAsyncCommand(Service, noteId, oldTag, newTag);
        return await ExecuteCommand(command);
    }

    public string UtilGetNoteStatus(List<NoteTaskDto> tasks, List<KMessageDto> messages)
    {
        string status = "";

        var tasksValid = tasks.Where(t => t.IsDeleted() == false).Select(t => t).ToList();
        var messagesValid = messages.Where(m => m.IsDeleted() == false).Select(m => m).ToList();

        bool allTaskResolved = true;
        if (tasksValid?.Count > 0)
        {
            foreach (var item in tasksValid)
            {
                if (item.Resolved == false)
                {
                    allTaskResolved = false;
                    break;
                }
            }
        }
        else
        {
            allTaskResolved = false;
        }

        bool alarmsPending = false;
        foreach (var item in messagesValid)
        {
            if (item.AlarmActivated == true)
            {
                alarmsPending = true;
                break;
            }

        }

        if (allTaskResolved == true)
            status = KntConst.Status[EnumStatus.Resolved];

        if (alarmsPending == true)
        {
            if (!string.IsNullOrEmpty(status))
                status += "; ";
            status += KntConst.Status[EnumStatus.AlarmsPending];
        }

        return status;
    }

    public async Task<List<NoteKAttributeDto>> UtilCompleteNoteAttributesAsync(List<NoteKAttributeDto> attributesNotes, Guid noteId, Guid? noteTypeId = null)
    {
        return await Repository.Notes.CompleteNoteAttributesAsync(attributesNotes, noteId, noteTypeId);
    }

    public bool UtilManageResourceContent(ResourceDto resource, bool forceUpdateDto = true, bool readContent = true)
    {        
        if (resource == null)
            return false;

        string rootCacheResource = Repository.RepositoryRef.ResourcesContainerRootPath;
        if (string.IsNullOrEmpty(resource.Container))
        {
            if (forceUpdateDto)
            {
                resource.Container = UtilGetDefaultNewResourceContainer();
                resource.ContentInDB = Repository.RepositoryRef.ResourceContentInDB;
            }
        }
        
        // The URLs don't depend on the file: the web server may serve it even if this process can't read it.
        if (forceUpdateDto)
            (resource.RelativeUrl, resource.FullUrl) = UtilGetResourceUrls(resource);

        var file = UtilGetResourceFilePath(resource);
        if (string.IsNullOrEmpty(file))
        {
            Service.Logger?.LogError("Resource {name}: no file path (ResourcesContainerRootPath and Container must be set).", resource.Name);
            return false;
        }

        try
        {
            if (resource.ContentArrayBytes != null)
            {
                var dirPath = Path.GetDirectoryName(file);
                if (!Directory.Exists(dirPath))
                    Directory.CreateDirectory(dirPath);
                if (!File.Exists(file))
                    File.WriteAllBytes(file, resource.ContentArrayBytes);
            }

            if (forceUpdateDto && readContent && !resource.ContentInDB)
                resource.ContentArrayBytes = File.ReadAllBytes(file);
        }
        catch (Exception ex)
        {
            // E.g. the account of the process (an IIS application pool) without permissions on the folder.
            Service.Logger?.LogError(ex, "Resource {name}: the file {file} couldn't be written or read.", resource.Name, file);
            return false;
        }

        return true;
    }

    public (string, string) UtilGetResourceUrls(ResourceDto resource)
    {
        string rootUrl = Repository.RepositoryRef.ResourcesContainerRootUrl;
        string relativeUrl;
        string fullUrl;

        if (string.IsNullOrEmpty(resource.Container))
        {
            resource.Container = UtilGetDefaultNewResourceContainer();
            resource.ContentInDB = Repository.RepositoryRef.ResourceContentInDB;
        }

        if (string.IsNullOrEmpty(rootUrl) || string.IsNullOrEmpty(resource.Container) || string.IsNullOrEmpty(resource.Name))
            return (null, null);

        relativeUrl = (Path.Combine(resource.Container, resource.Name)).Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        fullUrl = (Path.Combine(rootUrl, relativeUrl)).Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return (relativeUrl, fullUrl);
    }

    public string UtilGetResourceDirPath(ResourceDto resource)
    {
        string rootPath = Repository.RepositoryRef.ResourcesContainerRootPath;        

        if (string.IsNullOrEmpty(rootPath) || string.IsNullOrEmpty(resource.Container))
            return "";

        return Path.Combine(rootPath, ToFileSystemSeparators(resource.Container));
    }

    public string UtilGetResourceFilePath(ResourceDto resource)
    {        
        var dirPath = UtilGetResourceDirPath(resource);

        if (string.IsNullOrEmpty(dirPath) || string.IsNullOrEmpty(resource.Name))
            return "";

        return Path.Combine(dirPath, ToFileSystemSeparators(resource.Name));
    }

    public string UtilGetResourceFileUrl(string container, string fileName)
    {
        var replaceString = GetReplaceResourceString(true);

        var fileUrl = Path.Combine(container, fileName);

        if (replaceString == null)
            return fileUrl;
        return fileUrl?
            .Replace(Repository.RepositoryRef.ResourcesContainer, replaceString).Replace(@"\", @"/");
    }

    public string UtilGetDefaultNewResourceContainer()
    {
        return Repository.RepositoryRef.ResourcesContainer + @"/" + DateTime.Now.Year.ToString();
    }

    public string UtilUpdateResourceInDescriptionForRead(string description, bool considerRootPath = false)
    {
        var replaceString = GetReplaceResourceString(considerRootPath);

        if (replaceString == null)
            return description;
        return description?
            .Replace(Repository.RepositoryRef.ResourcesContainer, replaceString);
    }

    public string UtilUpdateResourceInDescriptionForWrite(string description, bool considerRootPath = false)
    {
        var replaceString = GetReplaceResourceString(considerRootPath);

        if (replaceString == null)
            return description;
        else
            return description?
                .Replace(replaceString, Repository.RepositoryRef.ResourcesContainer);
    }

    public string UtilHtmlToMarkdown(string html)
    {
        var config = new ReverseMarkdown.Config
        {
            UnknownTags = ReverseMarkdown.Config.UnknownTagsOption.PassThrough, // Include the unknown tag completely in the result (default as well)
            GithubFlavored = true, // generate GitHub flavoured markdown, supported for BR, PRE and table tags
            RemoveComments = false, // will ignore all comments
            SmartHrefHandling = true // remove markdown output for links where appropriate
        };
        var converter = new ReverseMarkdown.Converter(config);
        // Colors and fonts given with a style (span, p, div...) would be dropped: they go in a <font>, kept as is.
        string result = converter.Convert(KntHtmlStylesForMarkdown.Prepare(html));
        return result;
    }

    public string UtilMarkdownToHtml(string markdown)
    {        
        var pipeline = new Markdig.MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
        var htmlContent = Markdig.Markdown.ToHtml(markdown ?? "", pipeline);

        // Markdown keeps the HTML written in it, and writes links too (javascript:...): safe to show.
        return KntHtmlSanitizer.Sanitize(htmlContent);
    }

    public string UtilSanitizeHtml(string html) => KntHtmlSanitizer.Sanitize(html);

    #endregion

    #region Private methods

    // Containers and names are kept with '/' (and '\' in data created in Windows): this system's separator.
    private static string ToFileSystemSeparators(string path) =>
        path.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);

    private string GetReplaceResourceString(bool considerRootPath = false)
    {
        if (Repository.RepositoryRef == null || string.IsNullOrEmpty(Repository.RepositoryRef?.ResourcesContainer))
            return null;

        string replaceString = null;

        if (!string.IsNullOrEmpty(Repository.RepositoryRef?.ResourcesContainerRootUrl))
        {
            replaceString = Path.Combine(Repository.RepositoryRef?.ResourcesContainerRootUrl, Repository.RepositoryRef?.ResourcesContainer);
            replaceString = replaceString.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        else
        {
            if (considerRootPath)
            {
                if (!string.IsNullOrEmpty(Repository.RepositoryRef?.ResourcesContainerRootPath))
                    replaceString = Path.Combine(Repository.RepositoryRef?.ResourcesContainerRootPath, Repository.RepositoryRef?.ResourcesContainer);
            }
        }

        return replaceString;
    }

    #endregion
}
