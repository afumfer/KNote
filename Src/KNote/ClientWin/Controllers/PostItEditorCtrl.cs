using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;
//using Microsoft.Identity.Client;

namespace KNote.ClientWin.Controllers;

[KntAuthorize(EnumRoles.Staff)]
public class PostItEditorCtrl : CtrlNoteEditorBase<IViewPostItEditor<NoteDto>, NoteDto>
{
    #region Private fields

    private Guid _userId = Guid.Empty;

    // NoteDto (this controller's Model type) has no Resources collection, unlike NoteExtendedDto
    // - so, unlike NoteEditorCtrl, resources dropped onto the PostIt can't be staged on the DTO
    // itself. They're staged here instead and flushed (with NoteId resolved, since a brand new
    // PostIt's Model.NoteId is still Guid.Empty at drop time) from SaveModel(), mirroring what
    // KntNotesSaveExtendedAsyncCommand does for a note's own Resources list.
    private readonly List<ResourceDto> _pendingResources = new List<ResourceDto>();

    #endregion

    #region Public properties

    public WindowDto WindowPostIt { get; set; }

    public FolderWithServiceRef FolderWithServiceRef { get; set; }

    public bool ForceAlwaysTop { get; set; }

    #endregion 

    #region Constructor, Dispose, ...

    public PostItEditorCtrl(Store store): base(store)
    {
        ControllerName = WinTexts.PostItEditor_PostItEditor;
        Store.Events.Subscribe<EntityDeleted<NoteExtendedDto>>(OnNoteDeletedElsewhere);
        Store.Events.Subscribe<EntitySaved<FolderDto>>(OnFolderSavedElsewhere);
        Store.Events.Subscribe<EntitySaved<RepositoryRef>>(OnRepositorySavedElsewhere);
    }

    // Same as NoteEditorCtrl.OnFinalized: closing a PostIt goes through Finalize() only.
    protected override Result<EControllerResult> OnFinalized()
    {
        Store.Events.Unsubscribe<EntityDeleted<NoteExtendedDto>>(OnNoteDeletedElsewhere);
        Store.Events.Unsubscribe<EntitySaved<FolderDto>>(OnFolderSavedElsewhere);
        Store.Events.Unsubscribe<EntitySaved<RepositoryRef>>(OnRepositorySavedElsewhere);
        return base.OnFinalized();
    }

    #endregion

    #region Store events

    private void OnNoteDeletedElsewhere(EntityDeleted<NoteExtendedDto> e)
    {
        if (e.Entity.NoteId == this.Model.NoteId)
            this.Finalize();
    }

    // The renamed folder may be an ancestor of this post-it's own folder (the displayed path
    // includes every ancestor's name), so there's no cheap way to tell in advance whether it's
    // actually relevant - always recomputing the path is simple and cheap enough (one interactive
    // rename at a time, never a hot path).
    private async void OnFolderSavedElsewhere(EntitySaved<FolderDto> e)
    {
        if (Service == null)
            return;
        await View.RefreshFolderAndRepositoryDisplayAsync();
    }

    private async void OnRepositorySavedElsewhere(EntitySaved<RepositoryRef> e)
    {
        if (Service == null)
            return;
        await View.RefreshFolderAndRepositoryDisplayAsync();
    }

    #endregion

    #region Controller specific events

    public event EventHandler<ControllerEventArgs<ServiceWithNoteId>> ExtendedEdit;
    protected virtual void OnExtendedEdit()
    {
        var target = new ServiceWithNoteId { Service = Service, NoteId = Model.NoteId };
        ExtendedEdit?.Invoke(this, new ControllerEventArgs<ServiceWithNoteId>(target));
        Store.Events.Publish(new ExtendedEditRequested(target));
    }

    #endregion

    #region IEditorView implementation

    protected override IViewPostItEditor<NoteDto> CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<PostItEditorCtrl, IViewPostItEditor<NoteDto>>(this);
    }

    #endregion 

    #region Controller editor override methods

    public async override Task<bool> LoadModelById(IKntService service, Guid noteId, bool refreshView = true)
    {
        try
        {
            Service = service;

            Model = (await Service.Notes.GetAsync(noteId)).Entity;
            Model.SetEmptyTextsForEditing();
            Model.SetIsDirty(false);

            FolderWithServiceRef = new FolderWithServiceRef { ServiceRef = Store.GetServiceRef(service.IdServiceRef), FolderInfo = Model?.FolderDto };

            var resGetWindow = await Service.Notes.GetWindowAsync(Model.NoteId, await PostItGetUserId());
            if (resGetWindow.IsValid)
                WindowPostIt = resGetWindow.Entity;
            else
                WindowPostIt = await GetNewWindowPostIt();

            WindowPostIt.Visible = true;
            await Service.Notes.SaveWindowAsync(WindowPostIt);                
            WindowPostIt.SetIsDirty(false);

            if (refreshView)
                View.RefreshView();
            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }
    }

    public async override Task<bool> NewModel(IKntService service)
    {
        try
        {
            Service = service;

            // Refused for a user who can't create notes in this repository (a Guest): said before any PostIt opens.
            var response = await Service.Notes.NewAsync();
            if (!response.IsValid)
            {
                ShowResultError(response);
                return false;
            }
            Model = response.Entity;

            // Evaluate whether to put the following default values in the service layer 
            // (null values are by default, we need empty strings so that the IsDirty is 
            //  not altered after leaving the view when there are no modifications).
            Model.Topic = DateTime.Now.ToString();
            Model.Tags = "";
            Model.Description = "";            

            // Context default values
            if (FolderWithServiceRef == null)
                FolderWithServiceRef = Store.ActiveFolderWithServiceRef;
            Model.FolderId = FolderWithServiceRef.FolderInfo.FolderId;
            Model.FolderDto = FolderWithServiceRef.FolderInfo.GetSimpleDto<FolderDto>();

            WindowPostIt = await GetNewWindowPostIt();

            Model.SetIsDirty(true);
            WindowPostIt.SetIsDirty(true);

            View.RefreshView();

            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
        }

        return false;
    }

    public ResourceDto NewResourceFromFile(string filePath, bool contentInDB = false)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                View.ShowInfo(string.Format(WinTexts.NoteEditor_TheFileDoesNotExist, filePath), KntConst.AppName);
                return null;
            }

            var fileName = Service.ReplaceSpecialCharacters(Path.GetFileName(filePath));

            // KNote Atlas, stage 4 (D6): the same limit as the Web.
            if (ResourceFileRules.SizeError(Path.GetFileName(filePath), new FileInfo(filePath).Length) is string sizeError)
            {
                View.ShowInfo(sizeError, KntConst.AppName);
                return null;
            }

            var newResource = new ResourceDto();
            newResource.SetIsNew(true);
            newResource.ResourceId = Guid.NewGuid();
            newResource.NoteId = Model.NoteId;
            newResource.ContentInDB = contentInDB;
            newResource.Description = fileName;
            newResource.Order = 0;
            newResource.Name = newResource.ResourceId.ToString() + "_" + fileName;
            newResource.FileType = Store.KntTextUtils.ExtensionFileToFileType(Path.GetExtension(filePath));
            newResource.Container = Service.Notes.UtilGetDefaultNewResourceContainer();
            newResource.ContentArrayBytes = File.ReadAllBytes(filePath);

            Service.Notes.UtilManageResourceContent(newResource);

            _pendingResources.Add(newResource);
            // Model.Resources (NoteExtendedDto) would make this happen automatically via
            // IsDirty()'s child-check (SmartModelDtoBase.GetChilds); NoteDto has no such
            // collection to pick this new resource up, so it's forced explicitly here to make
            // sure SaveModel()'s early "nothing changed" return doesn't skip flushing it.
            Model.SetIsDirty(true);

            return newResource;
        }
        catch (Exception ex)
        {
            View.ShowInfo(string.Format(WinTexts.NoteEditor_Error, ex.Message));
            return null;
        }
    }

    private async Task FlushPendingResources()
    {
        if (_pendingResources.Count == 0)
            return;

        foreach (var resource in _pendingResources)
        {
            if (resource.NoteId == Guid.Empty)
                resource.NoteId = Model.NoteId;

            var res = await Service.Notes.SaveResourceAsync(resource, true);
            if (!res.IsValid)
                View.ShowInfo(res.ErrorMessage);
        }
        _pendingResources.Clear();
    }

    protected async override Task<bool> SaveModelCore()
    {
        View.RefreshModel();

        if (!Model.IsDirty() && WindowPostIt?.IsDirty() != true)
            return true;

        var success = true;

        try
        {
            var isNew = (Model.NoteId == Guid.Empty);

            var msgVal = Model.GetErrorMessage();
            if (!string.IsNullOrEmpty(msgVal))
            {
                View.ShowInfo(msgVal);
                return false;
            }

            // Only its window changed (moved, resized, its colors): the note isn't saved, so it isn't «modified» (KNote Atlas,
            // stage 2, D6 and D8).
            if (Model.IsDirty() || isNew)
            {
                var response = await Service.Notes.SaveAsync(Model);

                if (response.IsValid)
                {
                    Model = response.Entity;

                    Model.SetIsDirty(false);
                    Model.SetIsNew(false);

                    if (!isNew)
                        OnSavedEntity(response.Entity);
                    else
                        OnAddedEntity(response.Entity);

                    await FlushPendingResources();
                }
                else
                {
                    View.ShowInfo(response.ErrorMessage);
                    success = false;
                }
            }

            if (WindowPostIt != null)
            {
                if (WindowPostIt.NoteId == Guid.Empty)
                    WindowPostIt.NoteId = Model.NoteId;
                var responseWinPostIt = await Service.Notes.SaveWindowAsync(WindowPostIt);
                WindowPostIt.SetIsDirty(false);
            }
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }

        return success;
    }

    public async override Task<bool> DeleteModel(IKntService service, Guid noteId)
    {
        var result = View.ShowInfo(WinTexts.NoteEditor_AreYouSureYouWantTo, WinTexts.KNoteManagementForm_ToolDeleteNote_ToolTipText, MessageBoxButtons.YesNo);
        if (result == DialogResult.Yes || result == DialogResult.Yes)
        {
            try
            {
                if (noteId == Guid.Empty)
                    return true;

                var response = await service.Notes.DeleteExtendedAsync(noteId);                    

                if (response.IsValid)
                {
                    OnDeletedEntity(response.Entity);
                    return true;
                }
                else
                    View.ShowInfo(response.ErrorMessage);
            }
            catch (Exception ex)
            {
                View.ShowInfo(ex.Message);
            }
        }
        return false;
    }

    public async override Task<bool> DeleteModel()
    {
        return await DeleteModel(Service, Model.NoteId);
    }

    #endregion

    #region Controller specific methods

    public async Task<bool> SaveAndHideAndFinalize()
    {
        WindowPostIt.Visible = false;
        return await SaveAndFinalize();
    }

    public async Task<bool> SaveAndFinalize()
    {        
        var res = await SaveModel();
        Finalize();
        return res;
    }

    public async Task<bool> DeleteAndFinalize()
    {
        var res = await DeleteModel();
        if (res)
            Finalize();
        return res;
    }

    public async Task<bool> ExtendedNoteEdit()
    {
        WindowPostIt.Visible = false;
        var res = await SaveModel();
        FinalizeAndExtendEdit();
        return res;
    }

    public async Task<bool> FastAlarmAndHide(string unitTime, int value)
    {            
        WindowPostIt.Visible = false;

        bool resSave = true;

        if (Model.IsNew())
            resSave = await SaveModel();

        if (resSave)
        {
            var resAlarm = await SaveFastModelAlarm(unitTime, value);

            Model.InternalTags = "(need to be updated)";
            var resSaveStatus = await SaveModel();

            if (resAlarm && resSaveStatus)
                Finalize();
            else                    
                View.ShowInfo(WinTexts.PostItEditor_TheAlarmCouldNotBeSaved);

            return resAlarm;
        }
        else
        {                
            View.ShowInfo(WinTexts.PostItEditor_ThisNoteCouldNotBeSaved);
            return false;
        }
    }

    private async Task<bool> SaveFastModelAlarm(string unitTime, int value)
    {
        DateTime? alarmDateTime = null;

        switch (unitTime)
        {
            case "m":
                alarmDateTime = DateTime.Now.AddMinutes(value);
                break;
            case "h":
                alarmDateTime = DateTime.Now.AddMinutes(value * 60);
                break;
            case "week":
                alarmDateTime = DateTime.Now.AddDays(7);
                break;
            case "month":
                alarmDateTime = DateTime.Now.AddMonths(1);
                break;
            case "year":
                alarmDateTime = DateTime.Now.AddYears(1);
                break;
            default:
                break;
        }

        var alarm = new KMessageDto
        {
            NoteId = Model.NoteId,
            UserId = await PostItGetUserId(),
            ActionType = EnumActionType.UserAlarm,
            NotificationType = EnumNotificationType.PostIt,
            AlarmType = EnumAlarmType.Standard,
            AlarmDateTime = alarmDateTime,
            AlarmMinutes = 0,
            Comment = WinTexts.PostItEditor_FastAlarm,
            AlarmActivated = true

        };
            
        var resSaveMsg = await Service.Notes.SaveMessageAsync(alarm, true);
            
        return resSaveMsg.IsValid;
    }

    public async Task<bool> FastTaskAndHide()
    {
        WindowPostIt.Visible = false;

        bool resSave = true;

        if (Model.IsNew())
            resSave = await SaveModel();

        if (resSave)
        {
            var resAlarm = await SaveFastModelTask();

            Model.InternalTags = "(need to be updated)";
            var resSaveStatus = await SaveModel();

            if (resAlarm && resSaveStatus)
                Finalize();
            else
                View.ShowInfo(WinTexts.PostItEditor_TaskCouldNotBeSaved);

            return resAlarm;
        }
        else
        {
            View.ShowInfo(WinTexts.PostItEditor_ThisNoteCouldNotBeSaved);
            return false;
        }
    }

    private async Task<bool> SaveFastModelTask()
    {
        var task = QuickResolvedTask.Create(Model.NoteId, await PostItGetUserId(), Model.Topic, Model.CreationDateTime, DateTime.Now);

        var resSaveTask = await Service.Notes.SaveNoteTaskAsync(task, true);

        return resSaveTask.IsValid;
    }

    public void FinalizeAndExtendEdit()
    {            
        OnExtendedEdit();
        Finalize();            
    }

    public virtual WindowDto GetWindow()
    {
        var window = new PostItPropertiesCtrl(Store);
        window.LoadModel(Service, WindowPostIt, false);

        var res = window.RunModal();
        if (res.Entity == EControllerResult.Executed)
            return window.Model;

        return null;
    }

    public void HidePostIt() 
    {
        View.HideView();
    }

    public void ActivatePostIt()
    {
        View.ActivateView();
    }

    #endregion

    #region Private methods

    private async Task<WindowDto> GetNewWindowPostIt()
    {            
        if (Model == null)
            return null;

        var random = new Random();

        // TODO: get default values from Store.Settings ...
        return new WindowDto {
            NoteId = Model.NoteId,
            UserId = await PostItGetUserId(),
            PosX = random.Next(50, 150),
            PosY = random.Next(50, 150),
            Visible = true,                
            AlwaysOnTop = true,
            Width = 400,
            Height = 300,
            FontName = "Segoe UI",
            FontSize = 10,
            FontBold = false,
            FontItalic = false,
            FontStrikethru = false,
            FontUnderline = false,
            ForeColor = "Black",
            NoteColor = "#FFFFC0",
            TitleColor = "#FFFF80",
            TextNoteColor = "Black",
            TextTitleColor = "Black"
        };
    }

    private async Task<Guid> PostItGetUserId()
    {
        if (_userId != Guid.Empty)
            return _userId;

        var userId = await Store.GetUserId(Service);
        if (userId == null)
            throw new InvalidOperationException($"The current user '{Store.AppUserName}' is not registered in the selected repository, so a PostIt window cannot be created for this note.");

        return (Guid)userId;
    }

    #endregion 
}

