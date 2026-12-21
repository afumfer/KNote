using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using KNote.ClientWin.Core;
using KNote.ClientWin.Core.Reports;
using KNote.ClientWin.Utils;
using KNote.ClientWin.Views;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Reports;
using KNote.Service.Core;
using KntScript;
using Microsoft.Extensions.Logging;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

public class KNoteManagementCtrl : CtrlViewBase<IViewKNoteManagement>
{
    #region Private fields

    private static readonly object lockObject = new object();
    private static bool loadingNote = false;

    #endregion 

    #region Properties

    public FolderWithServiceRef SelectedFolderWithServiceRef 
    {
        get { return Store.ActiveFolderWithServiceRef; }
        set 
        {                
            Store.ChangeActiveFolderWithServiceRef(value);
        } 
    }

    public SelectedNotesInServiceRef SelectedNotesInServiceRef
    {
        get { return Store.ActiveFilterWithServiceRef; }
        set 
        {                
            Store.ChangeSelectedNotesInServiceRef(value);
        }
    }

    public FolderInfoDto SelectedFolderInfo
    {
        get { return SelectedFolderWithServiceRef?.FolderInfo; }
    }

    public ServiceRef SelectedServiceRef
    {
        get {
            if(SelectMode == EnumSelectMode.Filters)
                return SelectedNotesInServiceRef?.ServiceRef;
            else
                return SelectedFolderWithServiceRef?.ServiceRef;
        }
    }

    // Who is using the application and with which role in the active repository: roles are per
    // repository, so this changes with the selected folder or filter. Shown in the status bar.
    // Along with the application role (the one of the options that don't belong to a repository), so both
    // security contexts the user is in are in sight.
    public string SessionUserInfo
    {
        get
        {
            var applicationRole = string.Format(WinTexts.Management_Application, Store.Security.ApplicationRoleName);
            var serviceRef = SelectedServiceRef;
            if (serviceRef == null)
                return $"{Store.AppUserName} · {applicationRole}";

            return $"{Store.AppUserName} · {serviceRef.Name}: {Store.Security.GetRepositoryRoleName(serviceRef.Service)} · {applicationRole}";
        }
    }

    // How the user signed in, its application role and its role in every linked repository (status bar tooltip).
    public string SessionUserDetail
    {
        get
        {
            var lines = new List<string>
            {
                Store.Security.AuthenticationMode == AppAuthenticationMode.Windows
                    ? string.Format(WinTexts.Management_SignedInWithTheWindowsAccount, Store.AppUserName)
                    : string.Format(WinTexts.Management_SignedInAsTheUser, KntConst.AppName, Store.AppUserName),
                string.Format(WinTexts.Management_ApplicationRoleYourHighestRoleAmong, Store.Security.ApplicationRoleName),
                WinTexts.Management_RoleInEachRepositoryForIts
            };
            foreach (var serviceRef in Store.GetAllServiceRef())
                lines.Add($"   {serviceRef.Name}: {Store.Security.GetRepositoryRoleName(serviceRef.Service)}");
            lines.Add(WinTexts.Management_DoubleClickMyProfile);

            return string.Join(Environment.NewLine, lines);
        }
    }

    public EnumSelectMode SelectMode { get; set; } = EnumSelectMode.Folders;

    public FolderWithServiceRef DefaultFolderWithServiceRef
    {
        get { return Store.DefaultFolderWithServiceRef; }
    }

    private NoteMinimalDto _selectedNoteInfo;
    public NoteMinimalDto SelectedNoteInfo
    {
        get { return _selectedNoteInfo; }
        protected set { _selectedNoteInfo = value; }
    }

    public string FolderPath { get; set; }

    public int? CountNotes { get; set; }

    #endregion 

    #region Constructor, Dispose, ...

    public KNoteManagementCtrl(Store store) : base(store)
    {
        Store.ChangedActiveFolderWithServiceRef += Store_ChangedActiveFolderWithServiceRef;
        Store.ChangedActiveFilterWithServiceRef += Store_ChangedActiveFilterWithServiceRef;

        Store.Events.Subscribe<EntityAdded<NoteDto>>(PostItEditorCtrl_AddedEntity);
        Store.Events.Subscribe<EntitySaved<NoteDto>>(PostItEditorCtrl_SavedEntity);
        Store.Events.Subscribe<EntityDeleted<NoteDto>>(PostItEditorCtrl_DeletedEntity);
        Store.Events.Subscribe<ExtendedEditRequested>(PostItEditorCtrl_ExtendedEdit);

        Store.Events.Subscribe<EntityAdded<NoteExtendedDto>>(NoteEditorCtrl_AddedEntity);
        Store.Events.Subscribe<EntitySaved<NoteExtendedDto>>(NoteEditorCtrl_SavedEntity);
        Store.Events.Subscribe<EntityDeleted<NoteExtendedDto>>(NoteEditorCtrl_DeletedEntity);
        Store.Events.Subscribe<PostItEditRequested>(NoteEditorCtrl_PostItEdit);

        Store.Events.Subscribe<EntitySaved<FolderDto>>(FolderEditorCtrl_SavedEntity);
        Store.Events.Subscribe<EntitySaved<RepositoryRef>>(RepositoryEditorCtrl_SavedEntity);
        Store.Events.Subscribe<SemanticIndexProgressChanged>(SemanticIndex_ProgressChanged);
        Store.Events.Subscribe<ResourceProcessingProgressChanged>(ResourceProcessing_ProgressChanged);
        Store.Events.Subscribe<DocumentProcessingProgressChanged>(DocumentProcessing_ProgressChanged);
        Store.Events.Subscribe<JobChanged>(Jobs_Changed);
    }

    private async void Store_ChangedActiveFolderWithServiceRef(object sender, ControllerEventArgs<FolderWithServiceRef> e)
    {            
        await RefreshActiveFolderWithServiceRef(e.Entity);            
    }

    private async void Store_ChangedActiveFilterWithServiceRef(object sender, ControllerEventArgs<SelectedNotesInServiceRef> e)
    {
        await RefreshActiveFilterWithServiceRef(e.Entity);
    }

    private async Task RefreshActiveFolderWithServiceRef(FolderWithServiceRef folderWithServideRef)
    {        
        if (folderWithServideRef == null)
            return;

        // The repository's root node lists all of its notes, which can take a long time in a large database.
        if (folderWithServideRef.FolderInfo == null && !IsShowingAllNotesOf(folderWithServideRef.ServiceRef)
            && !ConfirmLoadAllNotes(folderWithServideRef.ServiceRef))
        {
            ClearNotesList();
            return;
        }

        View.ActivateWaitState();

        SelectMode = EnumSelectMode.Folders;

        NotifyMessage(string.Format(WinTexts.Management_LoadingNotesListForFolder, FolderCaption(folderWithServideRef.FolderInfo)));

        FolderPath = FoldersSelectorCtrl.Path;

        _selectedNoteInfo = null;
        NoteEditorCtrl.CleanView();
        await NotesSelectorCtrl.LoadEntities(folderWithServideRef.ServiceRef.Service, folderWithServideRef.FolderInfo);
        CountNotes = NotesSelectorCtrl.ListEntities?.Count;

        View.ShowInfo(null);
        NotifyMessage(string.Format(WinTexts.Management_LoadedNotesListForFolder, FolderCaption(folderWithServideRef.FolderInfo)));

        View.DeactivateWaitState();
    }

    // A reload of the repository's notes already on screen (Refresh notes list, after moving notes...) was
    // already accepted: only a new load asks.
    private bool IsShowingAllNotesOf(ServiceRef serviceRef)
        => SelectMode == EnumSelectMode.Folders && NotesSelectorCtrl.Folder == null
            && NotesSelectorCtrl.Service == serviceRef?.Service && NotesSelectorCtrl.ListEntities?.Count > 0;

    private bool ConfirmLoadAllNotes(ServiceRef serviceRef)
    {
        var message = string.Format(WinTexts.Management_YouAreGoingToLoadAll, serviceRef?.Name, Environment.NewLine, Environment.NewLine);

        return View.ShowInfo(message, KntConst.AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK;
    }

    // Leaves the root node selected with an empty notes list and note viewer.
    private void ClearNotesList()
    {
        SelectMode = EnumSelectMode.Folders;
        FolderPath = FoldersSelectorCtrl.Path;
        CountNotes = 0;

        _selectedNoteInfo = null;
        NoteEditorCtrl.CleanView();
        NotesSelectorCtrl.CleanView();

        View.ShowInfo(null);
        NotifyMessage(WinTexts.Management_LoadingAllTheNotesOfThe);
    }

    // Name and number, as the status bar shows a folder or a note: "'Name' (#12)".
    private static string FolderCaption(FolderInfoDto folder) => $"'{folder?.Name}' (#{folder?.FolderNumber})";

    private static string NoteCaption(NoteMinimalDto note) => $"'{note.Topic}' (#{note.NoteNumber})";

    // KNote Atlas 4.6b: a search or a filter may take long (the repository grows, the search by meaning brings the index up to date
    // first): instead of the wait cursor, its progress in a window with «Cancel» (shown only if it lasts). Canceled, the list stays as
    // it was. The folders tree doesn't need it: its notes are found by their folder. bringIndexUpToDate false: the same search shown
    // again (back to the tab), without the update of the index that a new search does first (NotesSelectorCtrl.LoadSearchEntities).
    private async Task RefreshActiveFilterWithServiceRef(SelectedNotesInServiceRef selectedNotesInServiceRef, bool bringIndexUpToDate = true)
    {
        SelectMode = EnumSelectMode.Filters;

        var isFilter = selectedNotesInServiceRef?.NotesFilter != null;
        var search = selectedNotesInServiceRef?.NotesSearch;
        var byMeaning = isFilter ? selectedNotesInServiceRef.NotesFilter.HasMeaningText : search?.Mode == EnumNotesSearchMode.Meaning;
        var description = isFilter
            ? await BuildFilterDescription(selectedNotesInServiceRef.ServiceRef, selectedNotesInServiceRef.NotesFilter)
            : search?.Mode == EnumNotesSearchMode.Meaning
                ? string.Format(search.ResourceKind switch
                {
                    EnumResourceKind.Photos => WinTexts.Management_ByMeaningPhotos,
                    EnumResourceKind.Documents => WinTexts.Management_ByMeaningDocuments,
                    _ => WinTexts.Management_ByMeaning
                }, search.TextSearch)
                : search?.TextSearch;

        NotifyMessage(string.Format(WinTexts.Management_LoadingNotesFilter, description));

        _selectedNoteInfo = null;
        NoteEditorCtrl.View.CleanView();

        using var cancellation = new CancellationTokenSource();
        var what = isFilter ? WinTexts.Management_FilteringTheNotes : WinTexts.Management_SearchingTheNotes;
        // By meaning, the search does not bring the index up to date (J6, T.2b: a background job does it). What makes the first one slower
        // is reading the vectors of the index and, with Ollama, loading the model.
        var text = $"{what}: {description}" + (byMeaning ? Environment.NewLine + SemanticIndexTexts.FirstSearchSlower : "");
        using (KntTimings.Measure($"Notes list · {(isFilter ? "filter" : "search")}{(byMeaning ? " by meaning" : "")}{(byMeaning && !bringIndexUpToDate ? ", shown again" : "")}"))
        using (View.ShowWorkInProgress(isFilter ? WinTexts.KNoteManagementForm_ButtonFilterMode : WinTexts.Management_Searching, text, cancellation))
        {
            if (isFilter)
                await NotesSelectorCtrl.LoadFilteredEntities(selectedNotesInServiceRef.ServiceRef?.Service, selectedNotesInServiceRef.NotesFilter,
                    cancellationToken: cancellation.Token, bringIndexUpToDate: bringIndexUpToDate);
            else
                await NotesSelectorCtrl.LoadSearchEntities(selectedNotesInServiceRef?.ServiceRef?.Service, search, cancellationToken: cancellation.Token,
                    bringIndexUpToDate: bringIndexUpToDate);
        }

        if (NotesSelectorCtrl.LastLoadCanceled)
        {
            NotifyMessage(string.Format(WinTexts.Management_NotesFilterCanceled, description));
            return;
        }

        FolderPath = string.Format(WinTexts.Management_NotesFilter, description);
        CountNotes = NotesSelectorCtrl.ListEntities?.Count;

        View.ShowInfo(null);
        NotifyMessage(string.Format(WinTexts.Management_LoadedNotesFilter, description));
    }

    private async Task<string> BuildFilterDescription(ServiceRef serviceRef, NotesFilterDto notesFilter)
    {
        var criteria = await DescribeFilterCriteriaAsync(serviceRef, notesFilter);
        return criteria.Count > 0 ? string.Join(", ", criteria.Select(c => $"{c.Label}={c.Value}")) : WinTexts.Management_NoCriteria;
    }

    // The criteria actually set in a structured filter, with names instead of ids (shared with the web app).
    private Task<List<ReportMetaItem>> DescribeFilterCriteriaAsync(ServiceRef serviceRef, NotesFilterDto notesFilter)
        => NotesListContext.DescribeFilterCriteriaAsync(serviceRef?.Service, notesFilter, Store.Logger);

    // The renamed folder may be an ancestor of the active folder (the displayed path includes every
    // ancestor's name), so there's no cheap way to tell in advance whether it's actually relevant to
    // the header - always recomputing the active folder's path is simple and cheap enough (one
    // interactive rename at a time, never a hot path). Only applies in Folders mode: in Filters mode
    // FolderPath instead holds the filter description text, which a folder rename has nothing to do
    // with.
    private async void FolderEditorCtrl_SavedEntity(EntitySaved<FolderDto> e)
    {
        if (SelectMode != EnumSelectMode.Folders || SelectedFolderInfo == null)
            return;

        if (SelectedFolderInfo.FolderId == e.Entity.FolderId)
            SelectedFolderWithServiceRef.FolderInfo = e.Entity.GetSimpleDto<FolderInfoDto>();

        FolderPath = await Store.GetKNoteFolerPath(SelectedFolderWithServiceRef.ServiceRef, SelectedFolderInfo.FolderId);
        View.ShowInfo(null);
    }

    private void RepositoryEditorCtrl_SavedEntity(EntitySaved<RepositoryRef> e)
    {
        View.ShowInfo(null);
    }

    // The runs of KNote Atlas (the semantic index, the resources) go on when the repository editor is closed: the status
    // bar shows the one running.
    private void SemanticIndex_ProgressChanged(SemanticIndexProgressChanged e) => ShowAtlasJobProgress();

    private void ResourceProcessing_ProgressChanged(ResourceProcessingProgressChanged e) => ShowAtlasJobProgress();

    private void DocumentProcessing_ProgressChanged(DocumentProcessingProgressChanged e) => ShowAtlasJobProgress();

    private void ShowAtlasJobProgress() =>
        View.ShowSemanticIndexProgress(Store.SemanticIndex.StatusBarText ?? Store.ResourceProcessing.StatusBarText ?? Store.DocumentProcessing.StatusBarText);

    public override void Dispose()
    {
        Store.ChangedActiveFolderWithServiceRef -= Store_ChangedActiveFolderWithServiceRef;
        Store.ChangedActiveFilterWithServiceRef -= Store_ChangedActiveFilterWithServiceRef;

        Store.Events.Unsubscribe<EntityAdded<NoteDto>>(PostItEditorCtrl_AddedEntity);
        Store.Events.Unsubscribe<EntitySaved<NoteDto>>(PostItEditorCtrl_SavedEntity);
        Store.Events.Unsubscribe<EntityDeleted<NoteDto>>(PostItEditorCtrl_DeletedEntity);
        Store.Events.Unsubscribe<ExtendedEditRequested>(PostItEditorCtrl_ExtendedEdit);

        Store.Events.Unsubscribe<EntityAdded<NoteExtendedDto>>(NoteEditorCtrl_AddedEntity);
        Store.Events.Unsubscribe<EntitySaved<NoteExtendedDto>>(NoteEditorCtrl_SavedEntity);
        Store.Events.Unsubscribe<EntityDeleted<NoteExtendedDto>>(NoteEditorCtrl_DeletedEntity);
        Store.Events.Unsubscribe<PostItEditRequested>(NoteEditorCtrl_PostItEdit);

        Store.Events.Unsubscribe<EntitySaved<FolderDto>>(FolderEditorCtrl_SavedEntity);
        Store.Events.Unsubscribe<EntitySaved<RepositoryRef>>(RepositoryEditorCtrl_SavedEntity);
        Store.Events.Unsubscribe<SemanticIndexProgressChanged>(SemanticIndex_ProgressChanged);
        Store.Events.Unsubscribe<ResourceProcessingProgressChanged>(ResourceProcessing_ProgressChanged);
        Store.Events.Unsubscribe<DocumentProcessingProgressChanged>(DocumentProcessing_ProgressChanged);
        Store.Events.Unsubscribe<JobChanged>(Jobs_Changed);
        _jobsIndicatorTimer?.Dispose();
        _jobsIndicatorTimer = null;

        // The app closes: the runs of KNote Atlas stop (what is done is kept).
        Store.SemanticIndex.Cancel();
        Store.ResourceProcessing.Cancel();
        Store.DocumentProcessing.CancelAll();

        base.Dispose();
    }

    #endregion

    #region Views

    protected override IViewKNoteManagement CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<KNoteManagementCtrl, IViewKNoteManagement>(this);
    }

    private IViewBase _notifyView;
    public IViewBase NotifyView
    {
        get
        {
            if (_notifyView == null)
            {
                _notifyView = Store.FactoryViews.Registry.Resolve<KNoteManagementCtrl, IViewBase>(this, key: "Notify");
            }
            return _notifyView;
        }
    }

    private IViewBase _aboutView;
    public IViewBase AboutView
    {
        get
        {
            if (_aboutView == null)
            {
                _aboutView = Store.FactoryViews.Registry.Resolve<KNoteManagementCtrl, IViewBase>(this, key: "About");
            }
            return _aboutView;
        }
    }


    #endregion

    #region Controller override methods

    protected override Result<EControllerResult> OnInitialized()
    {
        ControllerName = string.Format(WinTexts.Management_Management, KntConst.AppName);

        var result = base.OnInitialized();

        // TODO: pending check result correctrly

        try
        {                
            using (new WaitCursor())
            {
                NotesSelectorCtrl.Run();
                FoldersSelectorCtrl.SelectedFolderId = Store.State.Session.LastActiveFolderId;
                FoldersSelectorCtrl.Run();
                NotesSearchParamCtrl.Run();
                NotesFilterParamCtrl.Run();
                NoteEditorCtrl.Run();
                MessagesManagementCtrl.Run();

                // Show the Application info alarms panel on startup if the user left it with
                // undismissed rows from a previous session, so they aren't left wondering where
                // their pending reminders went - same intent as PostIts reopening themselves via
                // MessagesManagementCtrl.VisibleWindows(). Fire-and-forget: deciding this needs to
                // hit the database (AppInfoAlarmRowMaintenance), and creating AppInfoAlarmsCtrl shows
                // its window immediately (see its own doc comment) - so that decision must be made
                // and the persisted rows sanitized *before* touching the property, not after.
                _ = ShowAppInfoAlarmsIfAnyPendingAsync();

                NotifyView.ShowView();

                // TODO: Experimental ---------------------------------
                // Started automatically: skipped without a word for a user who can't use the chat.
                if (!string.IsNullOrEmpty(Store.Settings.Connectivity.ChatHub.Url) && Store.Security.IsAuthorized(typeof(KntChatCtrl)))
                {
                    if (!Store.State.Session.ChatHubAutoConnectDisabled)
                    {
                        RunKntChatCtrl(false);
                    }
                    else
                    {
                        NotifyMessage(string.Format(WinTexts.Management_ChatAutoConnectIsDisabledBecause, Store.Settings.Connectivity.ChatHub.Url));
                    }
                }
                //-----------------------------------------------------
            }
        }
        catch (Exception ex)
        {
            result.AddErrorMessage(ex.Message);
        }

        var configNotices = Store.TakeConfigNotices();
        if (configNotices.Count > 0)
            View.ShowInfo(string.Join(Environment.NewLine + Environment.NewLine, configNotices));

        return result;
    }

    #endregion

    #region Controllers included

    #region FoldersSelector controller

    private FoldersSelectorCtrl _folderSelectorCtrl;
    public FoldersSelectorCtrl FoldersSelectorCtrl
    {
        get
        {
            if (_folderSelectorCtrl == null)
            {
                _folderSelectorCtrl = new FoldersSelectorCtrl(Store);
                _folderSelectorCtrl.EmbededMode = true;                    
                _folderSelectorCtrl.EntitySelection += _folderSelectorCtrl_EntitySelection;

                _folderSelectorCtrl.Extensions.Add(WinTexts.Management_NewFolder, new ExtensionsEventHandler<FolderWithServiceRef>(ExtendNewFolder));
                _folderSelectorCtrl.Extensions.Add(WinTexts.Management_EditFolder, new ExtensionsEventHandler<FolderWithServiceRef>(ExtendEditFolder));
                _folderSelectorCtrl.Extensions.Add(WinTexts.KNoteManagementForm_MenuDeleteFolder, new ExtensionsEventHandler<FolderWithServiceRef>(ExtendDeleteFolder));

            }
            return _folderSelectorCtrl;
        }
    }

    private void _folderSelectorCtrl_EntitySelection(object sender, ControllerEventArgs<FolderWithServiceRef> e)
    {
        SelectedFolderWithServiceRef = e.Entity;            
    }

    private void ExtendNewFolder(object sender, ControllerEventArgs<FolderWithServiceRef> e)
    {
        NewFolder();
    }

    private async void ExtendEditFolder(object sender, ControllerEventArgs<FolderWithServiceRef> e)
    {
        await EditFolder();
    }

    private async void ExtendDeleteFolder(object sender, ControllerEventArgs<FolderWithServiceRef> e)
    {
        await DeleteFolder();
    }

    #endregion

    #region NotesSelector controller

    private NotesSelectorCtrl _notesSelectorCtrl;
    public NotesSelectorCtrl NotesSelectorCtrl
    {
        get
        {
            if (_notesSelectorCtrl == null)
            {
                _notesSelectorCtrl = new NotesSelectorCtrl(Store);
                _notesSelectorCtrl.EmbededMode = true;                    
                _notesSelectorCtrl.EntitySelection += _notesSelectorCtrl_EntitySelection;
                _notesSelectorCtrl.EntitySelectionDoubleClick += _notesSelectorCtrl_EntitySelectionDoubleClick;

                _notesSelectorCtrl.Extensions.Add(WinTexts.Management_NewNote, new ExtensionsEventHandler<NoteMinimalDto>(ExtendAddNote));
                _notesSelectorCtrl.Extensions.Add(WinTexts.Management_NewNoteAsPostIt, new ExtensionsEventHandler<NoteMinimalDto>(ExtendAddNoteAsPostIt));
                _notesSelectorCtrl.Extensions.Add(WinTexts.Management_EditNote, new ExtensionsEventHandler<NoteMinimalDto>(ExtendEditNote));
                _notesSelectorCtrl.Extensions.Add(WinTexts.Management_EditNoteAsPostIt, new ExtensionsEventHandler<NoteMinimalDto>(ExtendEditNoteAsPostIt));
                _notesSelectorCtrl.Extensions.Add(WinTexts.Management_DeleteNote, new ExtensionsEventHandler<NoteMinimalDto>(ExtendDeleteNote));
                _notesSelectorCtrl.Extensions.Add("--0", new ExtensionsEventHandler<NoteMinimalDto>(ExtendNull));
                _notesSelectorCtrl.Extensions.Add(WinTexts.PostItEditorForm_MenuAddResolvedTask, new ExtensionsEventHandler<NoteMinimalDto>(AddFastResolvedTask));
                _notesSelectorCtrl.Extensions.Add("--1", new ExtensionsEventHandler<NoteMinimalDto>(ExtendNull));
                _notesSelectorCtrl.Extensions.Add(WinTexts.Management_MoveSelectedNotes, new ExtensionsEventHandler<NoteMinimalDto>(ExtendMoveSelectedNotes));
                _notesSelectorCtrl.Extensions.Add(WinTexts.Management_AddTagToSelectedNotes, new ExtensionsEventHandler<NoteMinimalDto>(ExtendAddTagSelectedNotes));
                _notesSelectorCtrl.Extensions.Add(WinTexts.Management_RemoveTagFromSelectedNotes, new ExtensionsEventHandler<NoteMinimalDto>(ExtendRemoveTagSelectedNotes));
                _notesSelectorCtrl.Extensions.Add(WinTexts.KNoteManagementForm_MenuTraceSelectedNotesTo, new ExtensionsEventHandler<NoteMinimalDto>(ExtendTraceSelectedNotesTo));
                _notesSelectorCtrl.Extensions.Add(WinTexts.KNoteManagementForm_MenuTraceSelectedNotesFrom, new ExtensionsEventHandler<NoteMinimalDto>(ExtendTraceSelectedNotesFrom));
                _notesSelectorCtrl.Extensions.Add("--2", new ExtensionsEventHandler<NoteMinimalDto>(ExtendNull));
                _notesSelectorCtrl.Extensions.Add(NotesSelectorForm.ToggleTextFilterMenuText, new ExtensionsEventHandler<NoteMinimalDto>(ExtendToggleTextFilter));
            }
            return _notesSelectorCtrl;
        }
    }

    private async void _notesSelectorCtrl_EntitySelectionDoubleClick(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        if (e.Entity == null)
            return;
        _selectedNoteInfo = e.Entity;
        await EditNote();
    }

    private async void _notesSelectorCtrl_EntitySelection(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        if (e.Entity == null || SelectedServiceRef == null)
            return;

        NotifyMessage(string.Format(WinTexts.Management_LoadingNoteDetailsForNote, NoteCaption(e.Entity)));

        _selectedNoteInfo = e.Entity;
        await NoteEditorCtrl.LoadModelById(SelectedServiceRef.Service, _selectedNoteInfo.NoteId);

        NotifyMessage(string.Format(WinTexts.Management_LoadedNoteDetailsForNote, NoteCaption(e.Entity)));
    }

    private async void ExtendAddNote(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await AddNote();
    }

    private async void ExtendAddNoteAsPostIt(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await AddNotePostIt();
    }

    private async void ExtendEditNote(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await EditNote();
    }

    private async void AddFastResolvedTask(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await AddFastResolvedTask();
    }
   
    private async void ExtendEditNoteAsPostIt(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await EditNotePostIt();
    }

    private async void ExtendDeleteNote(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await DeleteNote();
    }

    private async void ExtendMoveSelectedNotes(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await MoveSelectedNotes();
    }

    private void ExtendNull(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        
    }

    private async void ExtendAddTagSelectedNotes(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {            
        await ChangeTags(EnumChangeTag.Add);
    }

    private async void ExtendRemoveTagSelectedNotes(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await ChangeTags(EnumChangeTag.Remove);
    }

    private async void ExtendTraceSelectedNotesTo(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await TraceSelectedNotes(selectedAreFromSide: true);
    }

    private async void ExtendTraceSelectedNotesFrom(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        await TraceSelectedNotes(selectedAreFromSide: false);
    }

    private void ExtendToggleTextFilter(object sender, ControllerEventArgs<NoteMinimalDto> e)
    {
        ToggleNotesListFilter();
    }

    // Shared by the notes grid's context menu entry and the main menu's View > "Show list filter"
    // entry - both toggle the same underlying state, so they stay in sync with each other.
    public void ToggleNotesListFilter()
    {
        NotesSelectorCtrl.EnableTextFilter = !NotesSelectorCtrl.EnableTextFilter;
        NotesSelectorCtrl.View.RefreshView();
    }

    #endregion

    #region NoteEditor controller

    private NoteEditorCtrl _noteEditorCtrl;
    public NoteEditorCtrl NoteEditorCtrl
    {
        get
        {
            if (_noteEditorCtrl == null)
            {
                _noteEditorCtrl = new NoteEditorCtrl(Store);
                _noteEditorCtrl.EmbededMode = true;
            }
            return _noteEditorCtrl;
        }
    }

    #endregion

    #region Messages Management controller

    private MessagesManagementCtrl _messagesManagementCtrl;
    public MessagesManagementCtrl MessagesManagementCtrl
    {
        get
        {
            if(_messagesManagementCtrl == null)
            {
                _messagesManagementCtrl = new MessagesManagementCtrl(Store);
                _messagesManagementCtrl.PostItVisible += _messagesManagement_PostItVisible;                    
                _messagesManagementCtrl.PostItAlarm += _messagesManagement_PostItAlarm;
                _messagesManagementCtrl.EMailAlarm += _messagesManagement_EMailAlarm;
                _messagesManagementCtrl.AppAlarm += _messagesManagement_AppAlarm;
                _messagesManagementCtrl.ExecuteKntScript += _messagesManagementCtrl_ExecuteKntScript;
            }
            return _messagesManagementCtrl;
        }
    }

    private async void _messagesManagementCtrl_ExecuteKntScript(object sender, ControllerEventArgs<ServiceWithNoteId> e)
    {
        try
        {
            var service = e.Entity.Service;
            var note = (await (service.Notes.GetAsync(e.Entity.NoteId))).Entity;
            // The note may have been deleted since the alarm was scheduled.
            if (note == null)
                return;

            // Fired by an alarm: skipped (and logged) without a word for a user who can't run scripts.
            if (!Store.CanRunScripts)
            {
                Store.Logger?.LogInformation("Script alarm of note {noteId} skipped: the user can't run scripts.", e.Entity.NoteId);
                return;
            }

            await Store.RunCode(note, service, caller: this);
        }
        catch (Exception ex)
        {
            ReportAlarmError(ex, "script", e.Entity.NoteId);
        }
    }

    #endregion

    #region Application info alarms controller

    // Kept alive for the whole session once first needed (either the user opens it from the menu, or
    // an AppInfo alarm fires) so it keeps accumulating rows in the background - see AppInfoAlarmsCtrl.
    private AppInfoAlarmsCtrl _appInfoAlarmsCtrl;
    // Null when the user may not use it (Run() refused it, and told the user): it is tried again next time.
    public AppInfoAlarmsCtrl AppInfoAlarmsCtrl
    {
        get
        {
            if (_appInfoAlarmsCtrl == null)
            {
                var appInfoAlarmsCtrl = new AppInfoAlarmsCtrl(Store);
                appInfoAlarmsCtrl.OpenNoteRequested += _appInfoAlarmsCtrl_OpenNoteRequested;
                appInfoAlarmsCtrl.Run();
                if (appInfoAlarmsCtrl.PreconditionsMet)
                    _appInfoAlarmsCtrl = appInfoAlarmsCtrl;
            }
            return _appInfoAlarmsCtrl;
        }
    }

    public void ShowAppInfoAlarms()
    {
        AppInfoAlarmsCtrl?.Activate();
    }

    // Startup-only: see the call site in OnInitialized(). Not used by ShowAppInfoAlarms() (the menu
    // option) - opening the panel by hand always shows it, empty or not, same as before.
    private async Task ShowAppInfoAlarmsIfAnyPendingAsync()
    {
        // Started automatically: skipped without a word for a user who can't use the panel.
        if (!Store.Security.IsAuthorized(typeof(AppInfoAlarmsCtrl)))
            return;

        if (await AppInfoAlarmRowMaintenance.PruneAndHasAnyRowAsync(Store))
            AppInfoAlarmsCtrl?.Activate();
    }

    private async void _appInfoAlarmsCtrl_OpenNoteRequested(object sender, ControllerEventArgs<ServiceWithNoteId> e)
    {
        if (await Store.CheckNoteIsOpenOnDesktop(e.Entity.NoteId))
        {
            View.ShowInfo(WinTexts.Management_ThisNoteIsAlreadyActive);
            return;
        }
        await EditNote(e.Entity.Service, e.Entity.NoteId);
    }

    private async void _messagesManagement_AppAlarm(object sender, ControllerEventArgs<ServiceWithNoteId> e)
    {
        var service = e.Entity.Service;
        var noteId = e.Entity.NoteId;

        try
        {
            var note = (await service.Notes.GetAsync(noteId)).Entity;
            var messages = (await service.Notes.GetMessagesAsync(noteId)).Entity;

            var currentUser = (await service.Users.GetByUserNameAsync(Store.AppUserName)).Entity;
            var serviceRef = Store.GetServiceRef(service.IdServiceRef);

            // Deleted note, a failed query, or the current user not registered in this repository.
            if (note == null || messages == null || currentUser == null)
                return;

            // Same note-level granularity caveat as Email alarms (see _messagesManagement_EMailAlarm):
            // GetAlarmNotesIdAsync only reports the note, not which specific message fired.
            var appInfoMessages = messages.Where(m => m.NotificationType == EnumNotificationType.AppInfo && m.UserId == currentUser.UserId).ToList();
            if (appInfoMessages.Count == 0)
                return;

            foreach (var message in appInfoMessages)
            {
                AppInfoAlarmsCtrl?.AddOrUpdateRow(new AppInfoAlarmRow
                {
                    KMessageId = message.KMessageId,
                    NoteId = noteId,
                    RepositoryId = serviceRef?.RepositoryId ?? Guid.Empty,
                    RepositoryName = serviceRef?.Name,
                    NoteTopic = note.Topic,
                    Comment = message.Comment,
                    UserFullName = currentUser.FullName,
                    NotifiedAt = DateTime.Now
                });
            }

            AppInfoAlarmsCtrl?.Activate();
        }
        catch (Exception ex)
        {
            ReportAlarmError(ex, WinTexts.Management_ApplicationInfo, noteId);
        }
    }

    #endregion

    #region Messages Management alarm handlers

    private async void _messagesManagement_EMailAlarm(object sender, ControllerEventArgs<ServiceWithNoteId> e)
    {
        var service = e.Entity.Service;
        var noteId = e.Entity.NoteId;

        try
        {
            var note = (await service.Notes.GetAsync(noteId)).Entity;
            var messages = (await service.Notes.GetMessagesAsync(noteId)).Entity;

            var currentUser = (await service.Users.GetByUserNameAsync(Store.AppUserName)).Entity;

            // Deleted note, a failed query, or the current user not registered in this repository.
            if (note == null || messages == null || currentUser == null)
                return;

            // GetAlarmNotesIdAsync only reports which note had a due Email alarm, not which of its
            // messages fired (the repository already consumed/rescheduled it as a side effect of the
            // query) - so, like PostIt/ExecuteKntScript already do at note granularity, every Email
            // message on this note still assigned to the current user is (re)sent here.
            foreach (var message in messages.Where(m => m.NotificationType == EnumNotificationType.Email && m.UserId == currentUser.UserId))
                await SendEmailAlarm(service, note, message);
        }
        catch (Exception ex)
        {
            ReportAlarmError(ex, WinTexts.Management_Email, noteId);
        }
    }

    private async Task SendEmailAlarm(IKntService service, NoteDto note, KMessageDto message)
    {
        try
        {
            var recipient = (await service.Users.GetAsync(message.UserId ?? Guid.Empty)).Entity;
            if (recipient == null || string.IsNullOrEmpty(recipient.EMail))
                throw new InvalidOperationException(WinTexts.Management_TheAssignedUserHasNoValid);

            var settings = SmtpSettings.FromConfig(Store.Settings.Notifications.Email);
            // The same email the Server's alarm service sends.
            var (subject, body) = KntAlarmEmail.Compose(note, message);

            await Task.Run(() => new SmtpEmailSender().Send(settings, recipient.EMail, subject, body));
        }
        catch (Exception ex)
        {
            // Fire-and-forget by design (see plan): on failure the send is simply lost, and the
            // error is recorded in the message's own Comment so the user finds out next time they
            // open the note's alarm list - no retry.
            message.Comment = KntAlarmEmail.FailedComment(message, ex.Message);
            message.SetIsDirty(true);
            using (KNote.Service.Core.KntHistory.NotNoted()) // KNote's own upkeep, not a change of a person's (history)
                await service.Notes.SaveMessageAsync(message, false);
        }
    }

    private async void _messagesManagement_PostItAlarm(object sender, ControllerEventArgs<ServiceWithNoteId> e)
    {
        try
        {
            if (await Store.CheckNoteIsOpenOnDesktop(e.Entity.NoteId))
                return;
            await EditNotePostIt(e.Entity.Service, e.Entity.NoteId, true);
        }
        catch (Exception ex)
        {
            ReportAlarmError(ex, WinTexts.Management_PostIt, e.Entity.NoteId);
        }
    }

    private async void _messagesManagement_PostItVisible(object sender, ControllerEventArgs<ServiceWithNoteId> e)
    {
        try
        {
            if (await Store.CheckPostItIsActive(e.Entity.NoteId))
                return;
            await EditNotePostIt(e.Entity.Service, e.Entity.NoteId);
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "Reopening the PostIt of note {noteId} failed.", e.Entity.NoteId);
            NotifyMessage(string.Format(WinTexts.Management_APostItCouldNotBeReopened, ex.Message));
        }
    }

    // Alarm handlers run unattended from MessagesManagementCtrl's timer (async void): a failure
    // processing one note's alarm is logged and shown in the status bar, never allowed to escape.
    private void ReportAlarmError(Exception ex, string alarmType, Guid noteId)
    {
        Store.Logger?.LogError(ex, "{alarmType} alarm of note {noteId} failed.", alarmType, noteId);
        NotifyMessage(string.Format(WinTexts.Management_TheAlarmOfANoteCould, alarmType, ex.Message));
    }

    #endregion

    #region NotesSearchParam controller

    private NotesSearchParamCtrl _notesSearchParamCtrl;
    public NotesSearchParamCtrl NotesSearchParamCtrl
    {
        get
        {
            if (_notesSearchParamCtrl == null)
            {
                _notesSearchParamCtrl = new NotesSearchParamCtrl(Store);
                _notesSearchParamCtrl.EmbededMode = true;
                _notesSearchParamCtrl.SearchApplied += _notesSearchParamCtrl_SearchApplied;
            }
            return _notesSearchParamCtrl;
        }
    }

    private void _notesSearchParamCtrl_SearchApplied(object sender, ControllerEventArgs<SelectedNotesInServiceRef> e)
    {
        SelectedNotesInServiceRef = e.Entity;
    }

    #endregion

    #region NotesFilterParam controller

    private NotesFilterParamCtrl _notesFilterParamCtrl;
    public NotesFilterParamCtrl NotesFilterParamCtrl
    {
        get
        {
            if (_notesFilterParamCtrl == null)
            {
                _notesFilterParamCtrl = new NotesFilterParamCtrl(Store);
                _notesFilterParamCtrl.EmbededMode = true;
                _notesFilterParamCtrl.FilterApplied += _notesFilterParamCtrl_FilterApplied;
            }
            return _notesFilterParamCtrl;
        }
    }

    private void _notesFilterParamCtrl_FilterApplied(object sender, ControllerEventArgs<SelectedNotesInServiceRef> e)
    {
        SelectedNotesInServiceRef = e.Entity;
    }

    #endregion

    #region KntChat controller
    
    private KntChatCtrl _kntChatCtrl;
    public KntChatCtrl KntChatCtrl
    {
        get
        {
            if (_kntChatCtrl == null)
            {
                _kntChatCtrl = new KntChatCtrl(Store);
                _kntChatCtrl.ReceiveMessage += _kntChatCtrl_ReceiveMessage;
            }
            return _kntChatCtrl;
        }
        protected set { _kntChatCtrl = value; }
    }

    private void _kntChatCtrl_ReceiveMessage(object sender, ControllerEventArgs<string> e)
    {
        KntChatCtrl.VisibleView(true);
    }
    
    #endregion

    #region Heavy process controller

    private HeavyProcessCtrl _heavyProcessCtrl;
    public HeavyProcessCtrl HeavyProcessCtrl
    {
        get
        {
            if (_heavyProcessCtrl == null)
            {
                _heavyProcessCtrl = new HeavyProcessCtrl(Store);
                _heavyProcessCtrl.ReportProgress = new Progress<KNoteProgress>(ReportProgressChangeTags);
            }
            return _heavyProcessCtrl;
        }
    }

    private void ReportProgressChangeTags(KNoteProgress progress)
    {
        if (progress.HeavyProcessCtrl == null)
            return;
        progress.HeavyProcessCtrl.UpdateProgress(progress.Progress);
        if(progress.Info != null)
            progress.HeavyProcessCtrl.UpdateProcessInfo(progress.Info);
    }

    #endregion 

    #endregion

    #region Controller public methods

    public async Task<bool> FinalizeApp()
    {
        if (View.ShowInfo(string.Format(WinTexts.Management_AreYouSureExit, KntConst.AppName), KntConst.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            return await FinalizeAppForce();
        }                
        return false;
    }

    public async Task<bool> FinalizeAppForce()
    {
        var res = await Store.SaveActiveNotes();            
        Store.SaveConfig();                        
        Finalize();
        return res;
    }

    public void ShowKntScriptConsole()
    {
        /// TODO: !!!
        //var kntEngine = new KntSEngine(new InOutDeviceForm(), new KNoteScriptLibrary(Store));

        var kntScriptCtrl = new KntScriptConsoleCtrl(Store);
        //kntScriptCtrl.KntSEngine = kntEngine;

        kntScriptCtrl.Run();
    }

    public void ShowKntChatConsole()
    {
        // Use _kntChatCtrl field here
        if (_kntChatCtrl != null)  
            KntChatCtrl.VisibleView(true);
        else
        {
            KntChatCtrl.ShowErrorMessagesOnInitialize = true;
            RunKntChatCtrl();
        }
    }

    public void ShowKNoteAIAssistantConsole()
    {
        var kNoteAIAssistantCtrl = new KNoteAIAssistantCtrl(Store);
        kNoteAIAssistantCtrl.Run();
        kNoteAIAssistantCtrl.ShowAIAssistantView(autoCloseCtrlOnViewExit: true, persistSession: true);
    }

    // KNote's background jobs (T.2b): the panel «Background jobs», one window, shown again if it is open (Tools menu and the indicator).
    private BackgroundJobsCtrl _backgroundJobsCtrl;

    public void ShowBackgroundJobs()
    {
        if (_backgroundJobsCtrl is { IsShown: true })
        {
            _backgroundJobsCtrl.View.ActivateView();
            return;
        }
        _backgroundJobsCtrl = new BackgroundJobsCtrl(Store);
        _backgroundJobsCtrl.Run();
    }

    // The indicator of the status bar (T15): the jobs running for JobPanelRules.IndicatorDelay, looked at again at each change of a job
    // and when the first one not counted yet reaches it (the check of the alarms, of a few milliseconds, never shows).
    private System.Windows.Forms.Timer _jobsIndicatorTimer;

    private void Jobs_Changed(JobChanged message) => RefreshJobsIndicator();

    private void RefreshJobsIndicator()
    {
        var jobs = Store.Jobs.Engine.Snapshot();
        var now = DateTime.UtcNow;
        View.ShowJobsIndicator(JobTexts.Indicator(JobPanelRules.Running(jobs, now)));

        _jobsIndicatorTimer?.Stop();
        if (JobPanelRules.NextCheck(jobs, now) is not DateTime next)
            return;
        if (_jobsIndicatorTimer == null)
        {
            _jobsIndicatorTimer = new System.Windows.Forms.Timer();
            _jobsIndicatorTimer.Tick += (s, e) => { _jobsIndicatorTimer.Stop(); RefreshJobsIndicator(); };
        }
        _jobsIndicatorTimer.Interval = Math.Max(50, (int)Math.Ceiling((next - now).TotalMilliseconds));
        _jobsIndicatorTimer.Start();
    }

    // KNote Atlas: the context of the AI, starting in the active repository.
    public async Task ShowAtlasContextAsync()
    {
        var atlasCtrl = new AtlasCtrl(Store);
        if (atlasCtrl.Service == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoRepositoryToWork);
            atlasCtrl.Dispose();
            return;
        }
        using (KntTimings.Measure("KNote Atlas · window opened and read"))
        {
            atlasCtrl.Run();
            await atlasCtrl.LoadAsync();
        }
    }

    // KNoteAIAssistant plan (Phase 4): maintenance screen for the AI provider/model collection
    // consumed by KNoteAIAssistantCtrl's picker.
    public async Task ManageAiProviders()
    {
        var aiProvidersManageCtrl = new AiProvidersManageCtrl(Store);
        await aiProvidersManageCtrl.LoadEntitiesAsync(null, false);
        aiProvidersManageCtrl.RunModal();
    }

    public void ShowKntCOMPortServerConsole()
    {
        var kntServerCOMCtrl = new KntServerCOMCtrl(Store);
        kntServerCOMCtrl.Run();
        kntServerCOMCtrl.ShowServerCOMView(true);
    }


    public async Task EditNote()
    {
        if (loadingNote)
            return;

        lock (lockObject)
            loadingNote = true;

        if (SelectedNoteInfo == null)
        {
            lock (lockObject)
                loadingNote = false;
            View.ShowInfo(WinTexts.Management_ThereIsNoNoteSelectedTo);
            return;
        }            
        if (await Store.CheckNoteIsOpenOnDesktop(SelectedNoteInfo.NoteId))
        {
            lock (lockObject)
                loadingNote = false;
            View.ShowInfo(WinTexts.Management_ThisNoteIsAlreadyActive);
            return;
        }

        await EditNote(SelectedServiceRef.Service, SelectedNoteInfo.NoteId);

        lock (lockObject)
            loadingNote = false;
    }

    public async Task AddFastResolvedTask()
    {
        if (SelectedNoteInfo == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoNoteSelectedTo);
            return;
        }
        if (await Store.CheckNoteIsOpenOnDesktop(SelectedNoteInfo.NoteId))
        {
            View.ShowInfo(WinTexts.Management_ThisNoteIsAlreadyActiveAdd);
            return;
        }
        
        var userId = await Store.GetUserId(SelectedServiceRef.Service);
        if(userId == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoRecognizedUserTo);
            return;
        }

        var service = SelectedServiceRef.Service;

        var resNoteForSaveTask = await service.Notes.GetExtendedAsync(SelectedNoteInfo.NoteId);
        if (!resNoteForSaveTask.IsValid)
        {
            View.ShowInfo(resNoteForSaveTask.ErrorMessage);
            return;
        }
        var note = resNoteForSaveTask.Entity;
        var task = QuickResolvedTask.Create(note.NoteId, (Guid)userId, note.Topic, note.CreationDateTime, DateTime.Now);

        // As read, nothing of the note changed: only the task is added, so it isn't «modified» (KNote Atlas, stage 2, D6).
        note.SetIsDirty(false);
        note.Tasks.Add(task);

        // Refused (e.g. a Guest in this repository) or failed: the reason is in the result.
        var res = await service.Notes.SaveExtendedAsync(resNoteForSaveTask.Entity);
        if (!res.IsValid)
        {
            View.ShowInfo(res.ErrorMessage);
            return;
        }

        await OnNoteEditorSaved(res.Entity.GetSimpleDto<NoteMinimalDto>());
    }

    // A controller whose model could not be loaded (LoadModelById already told the user why) is
    // discarded instead of being shown half-initialized.
    public async Task<bool> EditNote(IKntService service, Guid noteId)
    {
        var noteEditorCtrl = new NoteEditorCtrl(Store);
        var res = await noteEditorCtrl.LoadModelById(service, noteId, false);
        if (!res)
        {
            noteEditorCtrl.Dispose();
            return false;
        }
        noteEditorCtrl.Run();
        return res;
    }

    public async Task EditNotePostIt()
    {
        if (SelectedNoteInfo == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoNoteSelectedTo);
            return;
        }
        if (await Store.CheckNoteIsOpenOnDesktop(SelectedNoteInfo.NoteId))
        {
            View.ShowInfo(WinTexts.Management_ThisNoteIsAlreadyActive);
            return;
        }
        await EditNotePostIt(SelectedServiceRef.Service, SelectedNoteInfo.NoteId);
    }
    
    public async Task<bool> EditNotePostIt(IKntService service, Guid noteId, bool alwaysTop = false)
    {            
        var postItEditorCtrl = new PostItEditorCtrl(Store);
        var res = await postItEditorCtrl.LoadModelById(service, noteId, false);
        // Same as EditNote: without a loaded model (and WindowPostIt) the PostIt can't be shown.
        if (!res)
        {
            postItEditorCtrl.Dispose();
            return false;
        }
        if(alwaysTop)
            postItEditorCtrl.ForceAlwaysTop = true;
        postItEditorCtrl.Run();
        return res;
    }

    public async Task AddNote()
    {
        // In the Search/Filter tab, SelectedServiceRef is the repository of the search or the filter: null until one is applied. The
        // note goes to the selected folder, so then its repository.
        var serviceRef = SelectedServiceRef ?? SelectedFolderWithServiceRef?.ServiceRef;
        if (SelectedFolderInfo == null || serviceRef == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoSelectedFolderTo);
            return;
        }
        await AddNote(serviceRef.Service);
    }

    public async Task AddNote(IKntService service)
    {
        var noteEditorCtrl = new NoteEditorCtrl(Store);
        if (await noteEditorCtrl.NewModel(service))
            noteEditorCtrl.Run();
        else
            noteEditorCtrl.Finalize();
    }

    public async Task AddNotePostIt()
    {
        if (SelectedFolderInfo == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoSelectedFolderTo);
            return;
        }

        await AddNotePostIt(SelectedFolderWithServiceRef);
    }

    public async Task AddDefaultNotePostIt()
    {
        if (Store.DefaultFolderWithServiceRef == null)
        {
            View.ShowInfo(WinTexts.Management_ADefaultFolderHasNotBeen);
            return;
        }

        await AddNotePostIt(DefaultFolderWithServiceRef);
    }
    
    public async Task DeleteNote()
    {
        if (SelectedNoteInfo == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoNoteSelectedTo2);
            return;
        }

        var noteEditorCtrl = new NoteEditorCtrl(Store);            
        await noteEditorCtrl.DeleteModel(SelectedServiceRef.Service, SelectedNoteInfo.NoteId);            
    }

    // The repository of the folder actions: the selected folder's, also in the Search/Filter tab (SelectedServiceRef is there the one of
    // the search or the filter: null until one is applied, or another repository).
    private ServiceRef SelectedFolderServiceRef => SelectedFolderWithServiceRef?.ServiceRef ?? SelectedServiceRef;

    public void NewFolder()
    {
        var serviceRef = SelectedFolderServiceRef;
        if (serviceRef == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoRepositorySelectedTo);
            return;
        }
        var folderEditorCtrl = new FolderEditorCtrl(Store);
        folderEditorCtrl.NewModel(serviceRef.Service);
        folderEditorCtrl.Model.ParentId = SelectedFolderInfo?.FolderId;
        folderEditorCtrl.Model.ParentFolderDto = SelectedFolderInfo?.GetSimpleDto<FolderDto>();
        var res = folderEditorCtrl.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            var fs = new FolderWithServiceRef { ServiceRef = serviceRef, FolderInfo = folderEditorCtrl.Model.GetSimpleDto<FolderInfoDto>() };
            FoldersSelectorCtrl.AddItem(fs);
        }            
    }

    public async Task EditFolder()
    {
        if(SelectedFolderInfo == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoFolderSelectedTo);
            return;
        }

        var folderEditorCtrl = new FolderEditorCtrl(Store);
        await folderEditorCtrl.LoadModelById(SelectedFolderServiceRef.Service, SelectedFolderInfo.FolderId, false);
        FoldersSelectorCtrl.OldParent = folderEditorCtrl.Model.ParentId;
        var res = folderEditorCtrl.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {                
            SelectedFolderWithServiceRef.FolderInfo = folderEditorCtrl.Model.GetSimpleDto<FolderInfoDto>();
            FoldersSelectorCtrl.RefreshItem(SelectedFolderWithServiceRef);
        }            
    }

    public async Task DeleteFolder()
    {
        if (SelectedFolderInfo == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoFolderSelectedTo2);
            return;
        }

        var folderEditorCtrl = new FolderEditorCtrl(Store);
        var res = await folderEditorCtrl.DeleteModel(SelectedFolderServiceRef.Service, SelectedFolderInfo.FolderId);
        if (res)
        {                
            FoldersSelectorCtrl.DeleteItem(SelectedFolderWithServiceRef);
        }            
    }

    public async Task RemoveRepositoryLink()
    {
        if (SelectedServiceRef == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoRepositorySelectedTo2);
            return;
        }            
        var repositoryEditorCtrl = new RepositoryEditorCtrl(Store);            
        var res = await repositoryEditorCtrl.DeleteModel(SelectedServiceRef.Service, SelectedServiceRef.IdServiceRef);
        if (res)
        {                
            RefreshRepositoryAndFolderTree();
        }
    }

    public async Task AddRepositoryLink()
    {
        await NewRepository(EnumRepositoryEditorMode.AddLink);
    }

    public async Task CreateRepository()
    {
        await NewRepository(EnumRepositoryEditorMode.Create);
    }

    public async Task ManagementRepository()
    {
        if (SelectedServiceRef == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoRepositorySelectedTo3);
            return;
        }
        if (_repositoryEditorOpen)
            return;

        _repositoryEditorOpen = true;
        try
        {
            var repositoryEditorCtrl = new RepositoryEditorCtrl(Store);
            repositoryEditorCtrl.EditorMode = EnumRepositoryEditorMode.Management;
            var serviceRef = SelectedServiceRef;
            // It reads its users, note types, attributes, AI models and semantic index before it is shown.
            using (new WaitCursor())
                await repositoryEditorCtrl.LoadModelById(serviceRef.Service, serviceRef.IdServiceRef, false);
            var res = repositoryEditorCtrl.RunModal();

            // The users of the repository may have been edited there, the current one included.
            await Store.RefreshRepositoryRoleAsync(serviceRef.Service);
            View.ShowInfo(null);

            if (res.Entity == EControllerResult.Executed)
                RefreshRepositoryAndFolderTree();
        }
        finally
        {
            _repositoryEditorOpen = false;
        }
    }

    public async void RefreshRepositoryAndFolderTree()
    {
        View.ActivateWaitState();
        NotifyMessage(WinTexts.Management_RefreshingTreeFolder);

        // Captured before any of the resets below can change SelectMode/SelectedFolderWithServiceRef.
        // FoldersSelectorCtrl.SelectedFolderId re-highlights this folder in the tree once it reloads
        // below, but that reselect doesn't reliably retrigger the embedded NotesSelectorCtrl's own
        // reload in turn (e.g. after editing a repository's alias, the tree correctly kept the right
        // folder highlighted but its notes list stayed stale until switching away and back) - so
        // ForceRefreshListNotes() is called explicitly further down instead of relying on that
        // indirect chain.
        var activeFolder = SelectMode == EnumSelectMode.Folders ? SelectedFolderWithServiceRef : null;

        SelectedNotesInServiceRef = null;
        SelectedNoteInfo = null;
        FoldersSelectorCtrl.SelectedFolderId = activeFolder?.FolderInfo?.FolderId;
        FoldersSelectorCtrl.ServicesRef = null;  // force get repostiroy list form store
        FoldersSelectorCtrl.Refresh();
        NoteEditorCtrl.CleanView();

        if (activeFolder != null)
        {
            SelectMode = EnumSelectMode.Folders;
            await ForceRefreshListNotes();
        }
        else
        {
            SelectedFolderWithServiceRef = null;
            FolderPath = "";
            CountNotes = 0;
            NotesSelectorCtrl.CleanView();
            View.ShowInfo(null);
        }

        NotifyMessage(WinTexts.Management_RefreshedTreeFolder);
        View.DeactivateWaitState();
    }

    public void ShowKNoteManagement() 
    {
        View.ActivateView();            
    }

    public void HideKNoteManagement()
    {                        
        View.HideView();            
    }

    public async Task GoActiveFolder()
    {        
        await RefreshActiveFolderWithServiceRef(SelectedFolderWithServiceRef);            
    }

    // Back to the Search/Filter tab: the last search or filter again, without bringing the semantic index up to date (with a slow
    // model every return waited for it); the vector of its text is the one of the first time (KntQueryVectorCache).
    public async Task GoActiveFilter()
    {            
        await RefreshActiveFilterWithServiceRef(SelectedNotesInServiceRef, bringIndexUpToDate: false);
    }

    // Reloads the current notes list (folder, search or filter) from the database, so it is sorted again
    // after editing the field it is ordered by. The selected note stays selected if it is still in the list
    // (see NotesSelectorForm.RefreshView).
    public async Task RefreshNotesList()
    {
        await ForceRefreshListNotes();
    }

    /// <summary>
    /// «Recover deleted notes» (the history, H24): the deleted notes of the repository selected in the tree, in a modal window; if
    /// some note was recovered, the notes list is read again (it may be in it).
    /// </summary>
    public async Task RecoverDeletedNotes()
    {
        var serviceRef = SelectedServiceRef ?? Store.GetActiveOrDefaultServiceRef();
        if (serviceRef == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoRepositorySelected);
            return;
        }

        // Refused (it tells why) before anything is read.
        var deletedNotesCtrl = new DeletedNotesCtrl(Store, serviceRef.Service);
        if (!deletedNotesCtrl.CheckAccess())
            return;
        if (!await deletedNotesCtrl.LoadAsync())
        {
            View.ShowInfo(deletedNotesCtrl.Error);
            deletedNotesCtrl.Finalize();
            return;
        }
        deletedNotesCtrl.RunModal();
        if (deletedNotesCtrl.AnyRecovered)
            await ForceRefreshListNotes();
    }

    /// <summary>
    /// «Repository changes» (the history, H28): the changes of the repository selected in the tree, in a modal window; if some note
    /// was recovered from it, the notes list is read again.
    /// </summary>
    public async Task RepositoryChanges()
    {
        var serviceRef = SelectedServiceRef ?? Store.GetActiveOrDefaultServiceRef();
        if (serviceRef == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoRepositorySelected);
            return;
        }

        var changesCtrl = new RepositoryChangesCtrl(Store, serviceRef.Service);
        if (!changesCtrl.CheckAccess())
            return;
        if (!await changesCtrl.LoadAsync())
        {
            View.ShowInfo(changesCtrl.Error);
            changesCtrl.Finalize();
            return;
        }
        changesCtrl.RunModal();
        if (changesCtrl.AnyRecovered)
            await ForceRefreshListNotes();
    }

    /// <summary>
    /// «Repository hygiene» (KNote Atlas, stage 6): what could be tidied up in the repository selected in the tree, in the report preview;
    /// the number of a note opens it.
    /// </summary>
    public async Task RepositoryHygiene()
    {
        var serviceRef = SelectedServiceRef ?? Store.GetActiveOrDefaultServiceRef();
        if (serviceRef == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoRepositorySelected);
            return;
        }

        try
        {
            var result = await ReportPreviewCtrl.ShowAsync(Store, serviceRef.Service, async () =>
            {
                using (new WaitCursor())
                {
                    // Off the UI thread: it goes through the whole repository.
                    var report = await Task.Run(() =>
                        HygieneReport.CreateAsync(serviceRef.Service, serviceRef.RepositoryRef?.Name, NoteCitationLinker.DesktopUrl, DateTime.Now));
                    return report.IsValid ? report.Entity : throw new InvalidOperationException(report.ErrorMessage);
                }
            });
            if (!result.IsValid)
                View.ShowInfo(string.Format(WinTexts.Management_TheRepositoryCouldNotBeChecked, result.ErrorMessage));
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "RepositoryHygiene: {message}", ex.Message);
            View.ShowInfo(string.Format(WinTexts.Management_TheRepositoryCouldNotBeChecked, ex.Message));
        }
    }

    public async Task MoveSelectedNotes()
    {                
        var selectedNotes = NotesSelectorCtrl.GetSelectedListNotesMinimal().ToList();
        if(selectedNotes == null || selectedNotes?.Count == 0)
        {                
            View.ShowInfo(WinTexts.Management_YouHaveNotSelectedNotes);
            return;
        }

        var folderSelector = new FoldersSelectorCtrl(Store);
        var services = new List<ServiceRef>();
        services.Add(SelectedServiceRef);
        folderSelector.ServicesRef = services;
        var res = folderSelector.RunModal();
        if (res.Entity != EControllerResult.Executed)
            return;

        try
        {
            var folderId = folderSelector.SelectedEntity.FolderInfo.FolderId;
            var folderName = folderSelector.SelectedEntity.FolderInfo.Name;

            // --- Heavy process singleton model
            HeavyProcessCtrl.UpdateProcessName(string.Format(WinTexts.Management_MovingNotesToFolder, folderName));
            await HeavyProcessCtrl.Exec2(MoveSelectedNotesAction, selectedNotes, folderId);            
        }
        catch (KntNotAuthorizedException ex)
        {
            View.ShowInfo(ex.Message);
        }
        catch (TaskCanceledException)
        {
            //View.ShowInfo("The operation has been canceled.");
        }
        catch (Exception)
        {
            throw;
        }
        finally
        {
            await Task.CompletedTask;
            await ForceRefreshListNotes();
        }
    }

    public async Task MoveSelectedNotesAction(List<NoteMinimalDto> selectedNotes, Guid newFolderId, CancellationTokenSource cancellationToken = null, IProgress<KNoteProgress> progress = null, HeavyProcessCtrl heavyProcessCtrl = null)
    {
        var index = 0;
        var service = new ServiceRef(SelectedServiceRef.RepositoryRef, SelectedServiceRef.UserIdentityName).Service;
        foreach (var n in selectedNotes)
        {
            KntNotAuthorizedException.ThrowIfNotAuthorized(await service.Notes.UtilPatchFolderAsync(n.NoteId, newFolderId));

            index++;
            var percentage = (double)index / selectedNotes.Count;
            percentage = percentage * 100;
            var percentageInt = (int)Math.Round(percentage, 0);

            await Task.Delay(1); // This delay is necessary
            if (progress != null)                
                progress.Report(new KNoteProgress { Progress = percentageInt, Info = string.Format(WinTexts.Management_UpdatingNote, n.NoteNumber), HeavyProcessCtrl = heavyProcessCtrl });

            if (cancellationToken != null && cancellationToken.IsCancellationRequested)
            {
                throw new TaskCanceledException();
            }
        }
    }

    public async Task ChangeTags(EnumChangeTag action)
    {
        string labelInput;        

        var selectedNotes = NotesSelectorCtrl.GetSelectedListNotesMinimal().ToList();
        if (selectedNotes == null || selectedNotes?.Count == 0)
        {
            if (action == EnumChangeTag.Add)
                View.ShowInfo(WinTexts.Management_YouHaveNotSelectedNotesFor);
            else
                View.ShowInfo(WinTexts.Management_YouHaveNotSelectedNotesFor2);
            return;
        }

        if (action == EnumChangeTag.Add)
            labelInput = WinTexts.Management_NewTag;
        else
            labelInput = WinTexts.Management_TagForRemove;

        var caption = action == EnumChangeTag.Add
            ? WinTexts.Management_NewTagsForSelectedNotes
            : WinTexts.Management_RemoveTagsInSelectedNotes;

        var tag = View.PromptForValue(labelInput, caption);

        if (tag == null)
            return;
        else
        {
            try
            {
                // --- Heavy process instance model
                using var heavyProcessCtrl = new HeavyProcessCtrl(Store);
                heavyProcessCtrl.ReportProgress = new Progress<KNoteProgress>(ReportProgressChangeTags);
                heavyProcessCtrl.UpdateProcessName(string.Format(WinTexts.Management_UpdatingTags, labelInput, tag));
                await heavyProcessCtrl.Exec3(ChangeTagsAction, action, selectedNotes, tag);
            }
            catch (KntNotAuthorizedException ex)
            {
                View.ShowInfo(ex.Message);
            }
            catch (TaskCanceledException)
            {
                //View.ShowInfo("The operation has been canceled.");
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                await Task.CompletedTask;
                await ForceRefreshListNotes();
            }
        }
    }

    public async Task ChangeTagsAction(EnumChangeTag action, List<NoteMinimalDto> selectedNotes, string tag, CancellationTokenSource cancellationToken = null, IProgress<KNoteProgress> progress = null, HeavyProcessCtrl heavyProcessCtrl = null)
    {
        var index = 0;
        var service = new ServiceRef(SelectedServiceRef.RepositoryRef, SelectedServiceRef.UserIdentityName).Service;

        foreach (var note in selectedNotes)
        {
            var res = action == EnumChangeTag.Add
                ? await service.Notes.UtilPatchChangeTagsAsync(note.NoteId, "", tag)
                : await service.Notes.UtilPatchChangeTagsAsync(note.NoteId, tag, "");
            KntNotAuthorizedException.ThrowIfNotAuthorized(res);

            index++;
            var percentage = (double)index / selectedNotes.Count;
            percentage = percentage * 100;
            var percentageInt = (int)Math.Round(percentage, 0);
            await Task.Delay(1); // This delay is necessary
            if (progress != null)
                progress.Report(new KNoteProgress { Progress = percentageInt, Info = string.Format(WinTexts.Management_UpdatingNote, note.NoteNumber), HeavyProcessCtrl = heavyProcessCtrl });

            if (cancellationToken != null && cancellationToken.IsCancellationRequested)
            {
                throw new TaskCanceledException();
            }
        }
    }

    // "Trace selected notes to/from ..." (notes grid context menu). Reuses the same TraceNoteEditorCtrl
    // dialog as the "Trace notes" tab's [+] button to pick the target note plus type/order/weight, and
    // then creates that relation for every selected note. selectedAreFromSide = true: each selected
    // note is FromId and the target note is ToId ("to"); false: the target note is FromId ("from").
    public async Task TraceSelectedNotes(bool selectedAreFromSide)
    {
        var selectedNotes = NotesSelectorCtrl.GetSelectedListNotesMinimal().ToList();
        if (selectedNotes == null || selectedNotes.Count == 0)
        {
            View.ShowInfo(WinTexts.Management_YouHaveNotSelectedNotesFor3);
            return;
        }

        var direction = selectedAreFromSide ? "to" : "from";

        var traceEditor = new TraceNoteEditorCtrl(Store);
        traceEditor.AutoDBSave = false;  // the dialog only fills in the template, saved below per note
        await traceEditor.NewModel(SelectedServiceRef.Service);
        traceEditor.OwnerIsFromSide = selectedAreFromSide;
        traceEditor.Model.SetIsNew(true);
        traceEditor.Caption = string.Format(WinTexts.Management_TraceSelectedNoteS, selectedNotes.Count, direction);
        await traceEditor.LoadTraceNoteTypeOptionsAsync();

        var res = traceEditor.RunModal();
        if (res.Entity != EControllerResult.Executed)
            return;

        var job = new TraceSelectedNotesJob(traceEditor.Model, selectedAreFromSide);
        try
        {
            // --- Heavy process instance model
            using var heavyProcessCtrl = new HeavyProcessCtrl(Store);
            heavyProcessCtrl.ReportProgress = new Progress<KNoteProgress>(ReportProgressChangeTags);
            heavyProcessCtrl.UpdateProcessName(string.Format(WinTexts.Management_TracingSelectedNotes, direction, traceEditor.RelatedNoteDisplay));
            await heavyProcessCtrl.Exec2(TraceSelectedNotesAction, job, selectedNotes);
        }
        catch (KntNotAuthorizedException ex)
        {
            View.ShowInfo(ex.Message);
            return;
        }
        catch (TaskCanceledException)
        {
            //View.ShowInfo("The operation has been canceled.");
        }

        // The notes grid doesn't show relations; open note editors (the embedded one included) of any
        // affected note pick up the new relations through this message.
        if (job.Created > 0)
            Store.Events.Publish(new TraceNotesChanged(selectedNotes.Select(n => n.NoteId).Append(job.TargetNoteId).ToList()));

        View.ShowInfo(job.Summary());
    }

    public async Task TraceSelectedNotesAction(TraceSelectedNotesJob job, List<NoteMinimalDto> selectedNotes, CancellationTokenSource cancellationToken = null, IProgress<KNoteProgress> progress = null, HeavyProcessCtrl heavyProcessCtrl = null)
    {
        var index = 0;
        var service = new ServiceRef(SelectedServiceRef.RepositoryRef, SelectedServiceRef.UserIdentityName).Service;

        foreach (var note in selectedNotes)
        {
            await job.TraceNoteAsync(service, note);

            index++;
            var percentage = (double)index / selectedNotes.Count;
            percentage = percentage * 100;
            var percentageInt = (int)Math.Round(percentage, 0);
            await Task.Delay(1); // This delay is necessary
            if (progress != null)
                progress.Report(new KNoteProgress { Progress = percentageInt, Info = string.Format(WinTexts.Management_TracingNote, note.NoteNumber), HeavyProcessCtrl = heavyProcessCtrl });

            if (cancellationToken != null && cancellationToken.IsCancellationRequested)
            {
                throw new TaskCanceledException();
            }
        }
    }

    public async Task RunCodeSelectedNotes(bool runInNewTask = true)
    {
        var selectedNotes = NotesSelectorCtrl.GetSelectedListNotesMinimal();

        if (selectedNotes == null || selectedNotes?.Count == 0)
        {
            View.ShowInfo(WinTexts.Management_YouHaveNotSelectedNotesFor4);
            return;
        }

        // "...in new task" (runInNewTask=true, Ctrl+F5) only means something distinct from the
        // plain run for "knt" - see Store.SupportsNewTaskMode. With multiple notes of mixed script
        // types selected, the unsupported ones are skipped rather than aborting the whole batch,
        // same pattern as RunCodeSelectedNotesInStdOutConsole below.
        var unsupportedNotes = new List<string>();
        foreach (var note in selectedNotes)
        {
            var noteDto = (await NotesSelectorCtrl.Service.Notes.GetAsync(note.NoteId)).Entity;

            if (runInNewTask && !Store.SupportsNewTaskMode(noteDto.GetContentTypeExt()?.ForScript))
            {
                unsupportedNotes.Add($"#{note.NoteNumber}");
                continue;
            }

            await Store.RunCode(noteDto, NotesSelectorCtrl.Service, runInNewTask, this);
        }

        if (unsupportedNotes.Count > 0)
            View.ShowInfo(string.Format(WinTexts.Management_RunInNewTaskNotSupported, string.Join(", ", unsupportedNotes)));
    }

    // "...in stdout console" (Shift+F5): unlike RunCodeSelectedNotes, this always forces the OS
    // console regardless of engine - which not every script type supports (knt, ln have no OS
    // process/console). With multiple notes of mixed script types selected, the unsupported ones
    // are skipped rather than aborting the whole batch, and reported together at the end instead
    // of one message box per note.
    public async Task RunCodeSelectedNotesInStdOutConsole()
    {
        var selectedNotes = NotesSelectorCtrl.GetSelectedListNotesMinimal();

        if (selectedNotes == null || selectedNotes?.Count == 0)
        {
            View.ShowInfo(WinTexts.Management_YouHaveNotSelectedNotesFor4);
            return;
        }

        var unsupportedNotes = new List<string>();
        foreach (var note in selectedNotes)
        {
            var noteDto = (await NotesSelectorCtrl.Service.Notes.GetAsync(note.NoteId)).Entity;
            var executed = await Store.RunCodeInStdOutConsole(noteDto, NotesSelectorCtrl.Service, this);
            if (!executed)
                unsupportedNotes.Add($"#{note.NoteNumber}");
        }

        if (unsupportedNotes.Count > 0)
            View.ShowInfo(string.Format(WinTexts.Management_StdoutConsoleNotSupported, string.Join(", ", unsupportedNotes)));
    }

    // Prints the notes list as the user is seeing it (columns, order, text filter), headed by the folder
    // path or the search/filter summary, through the report preview (print or save as PDF).
    // KNote Atlas, stage 4 (D14, decided by the owner): the reports are of notes, not of the photos or the documents found.
    private bool RefusedForResources()
    {
        if (NotesSelectorCtrl?.ByResources != true)
            return false;
        View.ShowInfo(WinTexts.Management_AListOfPhotosOrDocuments);
        return true;
    }

    public async Task PrintNotesList()
    {
        if (RefusedForResources())
            return;
        try
        {
            var snapshot = NotesSelectorCtrl.GetDisplayedNotes();
            if (snapshot.Rows.Count == 0)
            {
                View.ShowInfo(WinTexts.Management_ThereAreNoNotesInThe);
                return;
            }

            var result = await ReportPreviewCtrl.ShowAsync(Store, SelectedServiceRef?.Service, async () =>
            {
                using (new WaitCursor())
                {
                    var context = await GetNotesListContextAsync(snapshot.TextFilter);
                    return NotesListReport.Build(snapshot, context, DateTime.Now);
                }
            });
            if (!result.IsValid)
                View.ShowInfo(string.Format(WinTexts.Management_TheNotesListCouldNotBe, result.ErrorMessage));
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "PrintNotesList: {message}", ex.Message);
            View.ShowInfo(string.Format(WinTexts.Management_TheNotesListCouldNotBe, ex.Message));
        }
    }

    // Prints the listed notes as a book: one chapter per note (Topic and Description) in the order they are
    // listed, after a cover and a table of contents, through the report preview (print or save as PDF).
    public async Task PrintNotesBook()
    {
        if (RefusedForResources())
            return;
        try
        {
            var snapshot = NotesSelectorCtrl.GetDisplayedNotes();
            if (snapshot.NoteIds.Count == 0)
            {
                View.ShowInfo(WinTexts.Management_ThereAreNoNotesInThe);
                return;
            }

            if (LargeNotesBook.Is(snapshot.NoteIds.Count) &&
                View.ShowInfo(string.Format(WinTexts.Management_DoYouWantToContinue, LargeNotesBook.Warning(snapshot.NoteIds.Count)), NotesBook.Title,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            var serviceRef = SelectedServiceRef;
            var result = await ReportPreviewCtrl.ShowAsync(Store, serviceRef?.Service, async () =>
            {
                using (new WaitCursor())
                {
                    var context = await GetNotesListContextAsync(snapshot.TextFilter);
                    var chapters = await NotesBook.LoadChaptersAsync(serviceRef?.Service, new ClientWinReportResources(serviceRef), snapshot.NoteIds);
                    return NotesBook.Build(context, chapters, DateTime.Now, CultureInfo.CurrentCulture.TwoLetterISOLanguageName);
                }
            }, serviceRef?.RepositoryRef?.ResourcesContainerRootPath);
            if (!result.IsValid)
                View.ShowInfo(string.Format(WinTexts.Management_TheNotesBookCouldNotBe, result.ErrorMessage));
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "PrintNotesBook: {message}", ex.Message);
            View.ShowInfo(string.Format(WinTexts.Management_TheNotesBookCouldNotBe, ex.Message));
        }
    }

    // Prints everything about the note selected in the notes list, as saved in the repository (the panel
    // below the list is a read-only view of it).
    public async Task PrintSelectedNote()
    {
        if (SelectedNoteInfo == null)
        {
            View.ShowInfo(WinTexts.Management_ThereIsNoNoteSelectedTo3);
            return;
        }

        try
        {
            var serviceRef = SelectedServiceRef;
            var noteId = SelectedNoteInfo.NoteId;
            var result = await ReportPreviewCtrl.ShowAsync(Store, serviceRef.Service, async () =>
            {
                using (new WaitCursor())
                {
                    var response = await serviceRef.Service.Notes.GetExtendedAsync(noteId);
                    if (!response.IsValid)
                        throw new InvalidOperationException(response.ErrorMessage);

                    var data = await NoteDetailReportData.CreateAsync(serviceRef.Service, serviceRef.RepositoryRef,
                        new ClientWinReportResources(serviceRef), response.Entity, unsavedChanges: false, Store.Logger);
                    return NoteDetailReport.Build(data, DateTime.Now);
                }
            }, serviceRef.RepositoryRef?.ResourcesContainerRootPath);
            if (!result.IsValid)
                View.ShowInfo(string.Format(WinTexts.Management_TheNoteCouldNotBePrinted, result.ErrorMessage));
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "PrintSelectedNote: {message}", ex.Message);
            View.ShowInfo(string.Format(WinTexts.Management_TheNoteCouldNotBePrinted, ex.Message));
        }
    }

    // Exports the notes list as the user is seeing it to a CSV file (see NotesListCsvExportCtrl).
    public async Task ExportNotesListToCsv()
    {
        if (RefusedForResources())
            return;
        var exportCtrl = new NotesListCsvExportCtrl(Store)
        {
            Service = SelectedServiceRef?.Service,
            Snapshot = NotesSelectorCtrl.GetDisplayedNotes(),
            GetContextAsync = GetNotesListContextAsync
        };
        await exportCtrl.ExportAsync();
    }

    // Where the notes currently listed come from (folder, quick search or structured filter), with every
    // name resolved - used to identify the list in its printed report and in its exported file name.
    // textFilter is the in-memory filter the notes list view applies on top (NotesListSnapshot.TextFilter).
    public async Task<NotesListContext> GetNotesListContextAsync(string textFilter)
    {
        var serviceRef = SelectedServiceRef;
        var context = new NotesListContext
        {
            RepositoryName = serviceRef?.RepositoryRef?.Name,
            RepositoryProvider = serviceRef?.RepositoryRef?.Provider,
            TextFilter = textFilter
        };

        if (SelectMode == EnumSelectMode.Folders)
        {
            context.Source = NotesListSource.Folder;
            context.FolderNumber = SelectedFolderInfo?.FolderNumber;
            if (SelectedFolderInfo != null)
                context.FolderPath = await Store.GetKNoteFolerPath(serviceRef, SelectedFolderInfo.FolderId);
        }
        else if (SelectedNotesInServiceRef?.NotesFilter != null)
        {
            context.Source = NotesListSource.Filter;
            context.FilterCriteria = await DescribeFilterCriteriaAsync(serviceRef, SelectedNotesInServiceRef.NotesFilter);
        }
        else
        {
            var notesSearch = SelectedNotesInServiceRef?.NotesSearch;
            context.Source = NotesListSource.Search;
            context.SearchText = notesSearch?.TextSearch?.Trim();
            context.SearchInDescription = notesSearch?.SearchInDescription ?? false;
            context.SearchInNoteTasks = notesSearch?.SearchInNoteTasks ?? false;
            context.SearchInResources = notesSearch?.SearchInResources ?? false;
            context.SearchByMeaning = notesSearch?.Mode == EnumNotesSearchMode.Meaning;
        }

        return context;
    }

    // The user's own account, which exists once in each linked repository (User menu, double-click on the user in
    // the status bar). The profile is shown as it is in the active repository.
    public async Task UserProfile()
    {
        var service = SelectedServiceRef?.Service ?? Store.GetFirstServiceRef()?.Service;
        if (service == null)
        {
            View.ShowInfo(WinTexts.Management_ThereAreNoLinkedRepositoriesYour);
            return;
        }

        var userProfileCtrl = new UserProfileCtrl(Store);
        var res = await userProfileCtrl.LoadModelAsync(service);
        if (!res.IsValid)
        {
            View.ShowInfo(res.ErrorMessage);
            userProfileCtrl.Finalize();
            return;
        }

        userProfileCtrl.RunModal();
    }

    public async Task ChangePassword()
    {
        var changePasswordCtrl = new ChangePasswordCtrl(Store);
        await changePasswordCtrl.NewModel(SelectedServiceRef?.Service);
        changePasswordCtrl.RunModal();
    }

    public async Task Options()
    {
        var optionsEditorCtrl = new OptionsEditorCtrl(Store);
        var colorMode = Store.Settings.General.ColorMode;
        var uiLanguage = Store.Settings.General.UiLanguage ?? "";
        var authenticationMode = Store.Settings.Security.AuthenticationMode;

        optionsEditorCtrl.LoadModel(
            SelectedServiceRef?.Service,
            OptionsModel.From(Store.Settings, Store.State),
            true);
        var res = optionsEditorCtrl.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            // TODO: refresh context management
            // ... for next major version

            // They are applied once, at startup.
            var changesOnRestart = new List<string>();
            if (!string.Equals(Store.Settings.General.UiLanguage ?? "", uiLanguage, StringComparison.OrdinalIgnoreCase))
                changesOnRestart.Add("language");
            if (Store.Settings.General.ColorMode != colorMode)
                changesOnRestart.Add(WinTexts.Management_ColorMode);
            if (Store.Settings.Security.AuthenticationMode != authenticationMode)
                changesOnRestart.Add(WinTexts.Management_WayOfSigningIn);

            if (changesOnRestart.Count > 0)
                await OfferRestartToApply(string.Join(WinTexts.Management_And, changesOnRestart));
        }
    }

    // What View > Dark mode shows as checked: the configured mode, which only takes effect on the next start.
    public bool IsDarkModeConfigured => Store.Settings.General.ColorMode switch
    {
        AppColorMode.Dark => true,
        AppColorMode.System => AppTheme.IsDark,
        _ => false
    };

    public async Task ToggleDarkMode()
    {
        Store.Settings.General.ColorMode = IsDarkModeConfigured ? AppColorMode.Light : AppColorMode.Dark;
        Store.SaveConfig();
        await OfferRestartToApply(WinTexts.Management_ColorMode);
    }

    // Settings that can't change while the app is running (the color mode, see AppTheme; the way of signing
    // in, see Store.Security): offer to restart it now.
    private async Task OfferRestartToApply(string changedSettings)
    {
        var answer = View.ShowInfo(string.Format(WinTexts.Management_TheNewWillBeAppliedThe, changedSettings, KntConst.AppName, KntConst.AppName),
            KntConst.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
            return;

        Store.RestartRequested = true;
        await FinalizeAppForce();
    }
    
    public void About()
    {
        AboutView.ShowModalView();
    }

    public void Help()
    {
        string url = KntConst.HelpUrl;

        try
        {
            Process.Start(url);
        }
        catch
        {                
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                url = url.Replace("&", "^&");
                Process.Start(new ProcessStartInfo("cmd", $"/c start {url}") { CreateNoWindow = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("xdg-open", url);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", url);
            }
            else
            {
                throw;
            }
        }
    }

    public void Lab()
    {
        var kntLabCtrl = new KntLabCtrl(Store);
        kntLabCtrl.Run();
        kntLabCtrl.ShowLabView();
    }

    #endregion

    #region Events handlers for extension controller 

    private async void PostItEditorCtrl_AddedEntity(EntityAdded<NoteDto> e)
    {
        await OnNoteEditorAdded(e.Entity.GetSimpleDto<NoteMinimalDto>());
    }

    private async void NoteEditorCtrl_AddedEntity(EntityAdded<NoteExtendedDto> e)
    {
        await OnNoteEditorAdded(e.Entity.GetSimpleDto<NoteMinimalDto>());
    }

    private async Task OnNoteEditorAdded(NoteMinimalDto noteInfo)
    {
        if (NotesSelectorCtrl.ListEntities == null)
            return;

        if (NotesSelectorCtrl.ListEntities.Count == 0)
        {
            // The repository of the list (SelectedServiceRef is null in the Search/Filter tab until a search or a filter is applied).
            var service = NotesSelectorCtrl.Service ?? SelectedFolderServiceRef?.Service;
            if (service != null)
            {
                await NoteEditorCtrl.LoadModelById(service, noteInfo.NoteId);
                _selectedNoteInfo = noteInfo;
            }
        }
        NotesSelectorCtrl.AddItem(noteInfo);
    }

    private async void PostItEditorCtrl_SavedEntity(EntitySaved<NoteDto> e)
    {
        await OnNoteEditorSaved(e.Entity.GetSimpleDto<NoteMinimalDto>());
    }

    private async void NoteEditorCtrl_SavedEntity(EntitySaved<NoteExtendedDto> e)
    {
        await OnNoteEditorSaved(e.Entity.GetSimpleDto<NoteMinimalDto>());
    }

    private async void PostItEditorCtrl_ExtendedEdit(ExtendedEditRequested e)
    {
        await EditNote(e.Target.Service, e.Target.NoteId);
    }

    private async void NoteEditorCtrl_PostItEdit(PostItEditRequested e)
    {
        await EditNotePostIt(e.Target.Service, e.Target.NoteId);
    }

    private async Task OnNoteEditorSaved(NoteMinimalDto noteInfo)
    {
        // The embedded editor shows this note: it reads it again with its own service (the repository of the note shown).
        if (NoteEditorCtrl.Model.NoteId == noteInfo.NoteId && NoteEditorCtrl.Service != null)
            await NoteEditorCtrl.LoadModelById(NoteEditorCtrl.Service, noteInfo.NoteId);

        NotesSelectorCtrl.RefreshItem(noteInfo);

        if (NotesSelectorCtrl.ListEntities?.Count == 0)
        {
            NoteEditorCtrl.View.CleanView();
            _selectedNoteInfo = null;
        }                            
    }

    private void PostItEditorCtrl_DeletedEntity(EntityDeleted<NoteDto> e)
    {
        OnNoteEditorDeleted(e.Entity.GetSimpleDto<NoteMinimalDto>());
    }

    private void NoteEditorCtrl_DeletedEntity(EntityDeleted<NoteExtendedDto> e)
    {
        OnNoteEditorDeleted(e.Entity.GetSimpleDto<NoteMinimalDto>());
    }

    private void OnNoteEditorDeleted(NoteMinimalDto noteInfo)
    {            
        NotesSelectorCtrl.DeleteItem(noteInfo);
        if (NotesSelectorCtrl.ListEntities?.Count == 0)
        {
            NoteEditorCtrl.View.CleanView();
            _selectedNoteInfo = null;
        }
    }

    #endregion

    #region Private methods

    private async Task ForceRefreshListNotes()
    {
        if (SelectMode == EnumSelectMode.Folders)
            await RefreshActiveFolderWithServiceRef(SelectedFolderWithServiceRef);
        else if (SelectMode == EnumSelectMode.Filters)                
            await RefreshActiveFilterWithServiceRef(SelectedNotesInServiceRef);
    }

    // The repository editor is modal once it is shown, but it reads its data before: meanwhile the main window still
    // takes clicks, and a second click of the menu opened a second editor. One at a time, whatever its mode.
    private bool _repositoryEditorOpen;

    private async Task NewRepository(EnumRepositoryEditorMode mode)
    {
        if (_repositoryEditorOpen)
            return;

        _repositoryEditorOpen = true;
        try
        {
            var repositoryEditorCtrl = new RepositoryEditorCtrl(Store);
            repositoryEditorCtrl.EditorMode = mode;
            await repositoryEditorCtrl.NewModel();
            var res = repositoryEditorCtrl.RunModal();
            if (res.Entity == EControllerResult.Executed)
                RefreshRepositoryAndFolderTree();
        }
        finally
        {
            _repositoryEditorOpen = false;
        }
    }
    
    private async Task AddNotePostIt(FolderWithServiceRef folderWithServiceRef)
    {
        var postItEditorCtrl = new PostItEditorCtrl(Store);
        postItEditorCtrl.FolderWithServiceRef = folderWithServiceRef;
        if (await postItEditorCtrl.NewModel(folderWithServiceRef.ServiceRef.Service))
            postItEditorCtrl.Run();
        else
            postItEditorCtrl.Finalize();
    }

    private void RunKntChatCtrl(bool visibleView = true)
    {
        var chatCanRun = KntChatCtrl.Run();
        if (chatCanRun.Entity == EControllerResult.Executed)
        {
            KntChatCtrl.ShowChatView(false);
            KntChatCtrl.VisibleView(visibleView);
        }
        else
        {
            KntChatCtrl.Finalize();
            KntChatCtrl = null;
        }
    }

    #endregion
}

#region Public enums 

public enum EnumSelectMode
{
    Folders,
    Filters
}

public enum EnumChangeTag
{
    Add,
    Remove
}

#endregion 
