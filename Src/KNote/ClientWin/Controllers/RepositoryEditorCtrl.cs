using KNote.ClientWin.Core;
using KNote.Model.Dto;
using KNote.Model;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

public class RepositoryEditorCtrl : CtrlEditorBase<IViewEditor<RepositoryRef>, RepositoryRef>
{
    #region Properties 

    public EnumRepositoryEditorMode EditorMode { get; set; }

    /// <summary>
    /// Whether the repository administration tabs (Users, Note types, Trace note types, Attributes) apply:
    /// only to an already linked repository, i.e. in EnumRepositoryEditorMode.Management - which in turn
    /// requires the Admin role in that repository (see RequiredAuthorization).
    /// </summary>
    public bool AdministrationAvailable => EditorMode == EnumRepositoryEditorMode.Management;

    /// <summary>
    /// The retention of the history of the notes (H25), the «History» tab: as the view edits it (null until it is read, only in
    /// Management mode), the day the history started, and as it is kept. Saved with «Accept», after saying what a shorter one shortens.
    /// </summary>
    public HistoryRetentionDto Retention { get; private set; }
    public DateTime? HistorySince { get; private set; }
    private HistoryRetentionDto _storedRetention;

    public bool RetentionChanged => Retention != null && _storedRetention != null && Retention.ToJson() != _storedRetention.ToJson();

    /// <summary>
    /// The mark of the note citations of the repository (NOTE_CITATION_MARK, see NoteCitationLinker), the «Citations» tab: as the
    /// view edits it (null until it is read, only in Management mode) and as it is kept. Saved with «Accept»; a new one makes the
    /// suggested relations job read the @Mentions again.
    /// </summary>
    public string CitationMark { get; set; }
    private string _storedCitationMark;

    public bool CitationMarkChanged => CitationMark != null && _storedCitationMark != null
        && !string.Equals(CitationMark.Trim(), _storedCitationMark, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// What is proposed for the name of a new repository (null in the other modes) and its SQL Server. The view puts it in its boxes and,
    /// while the user doesn't write something else in them, changes it with the name (Propose).
    /// </summary>
    public NewRepositoryProposal Proposal { get; private set; }
    public string ProposedSqlServer => Defaults.SqlServer;

    private NewRepositoryDefaults _defaults;
    private NewRepositoryDefaults Defaults => _defaults ??= new NewRepositoryDefaults(AppUserDataPath.Directory, Store.GetAllServiceRef().Select(s => s.RepositoryRef));

    // Each mode is a different use case: linking a repository is open to anybody who signed in; creating
    // one takes an Admin somewhere (the application role); managing one takes an Admin in that repository.
    protected override KntAuthorizeAttribute RequiredAuthorization => EditorMode switch
    {
        EnumRepositoryEditorMode.Create => new KntAuthorizeAttribute(EnumRoles.Admin, AuthorizationScope.Application),
        EnumRepositoryEditorMode.Management => new KntAuthorizeAttribute(EnumRoles.Admin),
        _ => null
    };

    #endregion

    #region Sub-controllers (repository administration tabs)

    private NoteTypesManageCtrl _noteTypesManageCtrl;
    public NoteTypesManageCtrl NoteTypesManageCtrl
    {
        get
        {
            if (_noteTypesManageCtrl == null)
            {
                _noteTypesManageCtrl = new NoteTypesManageCtrl(Store);

                // A note type rename/add/delete can make the Attributes tab's "Note type" column
                // stale (it displays KAttributeInfoDto.NoteTypeDto.Name from whenever that list was
                // last loaded), so reload it whenever the Note types list changes.
                _noteTypesManageCtrl.ListChanged += async (s, e) => await KAttributesManageCtrl.LoadEntitiesAsync(Service);
            }
            return _noteTypesManageCtrl;
        }
    }

    private KAttributesManageCtrl _kAttributesManageCtrl;
    public KAttributesManageCtrl KAttributesManageCtrl => _kAttributesManageCtrl ??= new KAttributesManageCtrl(Store);

    private UsersManageCtrl _usersManageCtrl;
    public UsersManageCtrl UsersManageCtrl => _usersManageCtrl ??= new UsersManageCtrl(Store);

    private TraceNoteTypesManageCtrl _traceNoteTypesManageCtrl;
    public TraceNoteTypesManageCtrl TraceNoteTypesManageCtrl => _traceNoteTypesManageCtrl ??= new TraceNoteTypesManageCtrl(Store);

    #endregion

    #region Constructor 

    public RepositoryEditorCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.RepositoryEditorForm_Text;
    }

    #endregion

    #region Controller editor implementation 

    protected override IViewEditor<RepositoryRef> CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<RepositoryEditorCtrl, IViewEditor<RepositoryRef>>(this);
    }

    public async override Task<bool> LoadModelById(IKntService service, Guid id, bool refreshView = true)
    {
        try
        {
            Service = service;

            var repositoryForEdit = Store.GetServiceRef(id).RepositoryRef;

            Model.RepositoryId = repositoryForEdit.RepositoryId;
            Model.Name = repositoryForEdit.Name;
            Model.ConnectionString = repositoryForEdit.ConnectionString;
            Model.Provider = repositoryForEdit.Provider;
            Model.Orm = repositoryForEdit.Orm;
            Model.ResourcesContainer = repositoryForEdit.ResourcesContainer;
            Model.ResourceContentInDB = repositoryForEdit.ResourceContentInDB;
            Model.ResourcesContainerRootPath = repositoryForEdit.ResourcesContainerRootPath;
            Model.ResourcesContainerRootUrl = repositoryForEdit.ResourcesContainerRootUrl;
            Model.SetIsDirty(false);

            // Not loaded for a user who will be refused the management screen anyway (see RunModal).
            if (AdministrationAvailable && IsAuthorized())
            {
                await NoteTypesManageCtrl.LoadEntitiesAsync(service);
                await KAttributesManageCtrl.LoadEntitiesAsync(service);
                await UsersManageCtrl.LoadEntitiesAsync(service);
                await TraceNoteTypesManageCtrl.LoadEntitiesAsync(service);

                var retention = await service.History.GetRetentionAsync();
                if (retention.IsValid && retention.Entity?.Retention != null)
                {
                    _storedRetention = retention.Entity.Retention;
                    Retention = HistoryRetentionDto.FromJson(_storedRetention.ToJson());
                    HistorySince = retention.Entity.Since;
                }

                await LoadCitationMarkAsync(service);
            }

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

    // The mark of the note citations, read from the repository (another app may have changed it).
    internal async Task LoadCitationMarkAsync(IKntService service)
    {
        Service = service;
        var info = await service.SystemValues.GetRepositoryInfoAsync();
        if (info.IsValid && info.Entity != null)
        {
            _storedCitationMark = info.Entity.CitationMark;
            CitationMark = _storedCitationMark;
        }
    }

    public override Task<bool> NewModel(IKntService service = null)
    {
        Service = service;

        Model = new RepositoryRef { ResourcesContainer = NewRepositoryDefaults.ResourcesContainer };

        if (EditorMode == EnumRepositoryEditorMode.Create)
        {
            Model.Name = Defaults.Name;
            Propose(Model.Name);
            Model.Provider = "Microsoft.Data.Sqlite";
            Model.ConnectionString = $"Data Source={Path.Combine(Proposal.DataFolder, Proposal.DatabaseFile)}";
            Model.ResourcesContainerRootPath = Proposal.ResourcesFolder;
            Model.ResourcesContainerRootUrl = ResourcesRootUrl.FromFolder(Proposal.ResourcesFolder);
        }

        return Task.FromResult(true);
    }

    /// <summary>The proposal for another name, with the Sqlite file in databaseFolder (null: the proposed one).</summary>
    public void Propose(string name, string databaseFolder = null) => Proposal = Defaults.For(name, databaseFolder);

    public async override Task<bool> SaveModel()
    {
        View.RefreshModel();
        // Empty, the root URL of the resources is the one of their folder.
        Model.ResourcesContainerRootUrl = ResourcesRootUrl.OrFromFolder(Model.ResourcesContainerRootUrl, Model.ResourcesContainerRootPath);

        // The retention of the history (H25): checked and, if shorter, confirmed before anything is saved.
        if (EditorMode == EnumRepositoryEditorMode.Management && RetentionChanged)
        {
            var retentionError = Retention.GetErrorMessage();
            if (!string.IsNullOrEmpty(retentionError))
            {
                View.ShowInfo(retentionError);
                return false;
            }
            var reductions = KNote.Model.Core.HistoryRules.RetentionReductions(_storedRetention, Retention);
            if (reductions.Count > 0 && View.ShowInfo(string.Join(Environment.NewLine, reductions) + Environment.NewLine + Environment.NewLine
                    + KNote.Model.Core.HistoryRules.RetentionApplies + Environment.NewLine + Environment.NewLine + WinTexts.RepositoryEditor_SaveTheShorterRetention,
                    WinTexts.RepositoryEditor_AShorterRetention, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;
            var resRetention = await Service.History.SaveRetentionAsync(Retention);
            if (!resRetention.IsValid)
            {
                View.ShowInfo(resRetention.ErrorMessage);
                return false;
            }
            _storedRetention = resRetention.Entity;
            Retention = HistoryRetentionDto.FromJson(_storedRetention.ToJson());
        }

        // The mark of the note citations: the command checks it.
        if (EditorMode == EnumRepositoryEditorMode.Management && CitationMarkChanged)
        {
            var resMark = await Service.SystemValues.SaveCitationMarkAsync(CitationMark);
            if (!resMark.IsValid)
            {
                View.ShowInfo(resMark.ErrorMessage);
                return false;
            }
            _storedCitationMark = resMark.Entity.CitationMark;
            CitationMark = _storedCitationMark;
            Store.GetServiceRef(Service.IdServiceRef).RepositoryRef.CitationMark = _storedCitationMark;
        }

        if (!Model.IsDirty())
            return true;

        var msgVal = ValidateName() ?? CreateProposedFolders() ?? Model.GetErrorMessage();
        if (!string.IsNullOrEmpty(msgVal))
        {
            View.ShowInfo(msgVal);
            return false;
        }

        try
        {
            if (EditorMode == EnumRepositoryEditorMode.Management)
            {
                var repositoryForEdit = Store.GetServiceRef(Service.IdServiceRef).RepositoryRef;

                // The name is kept in the repository's database, not in the configuration.
                if (Model.Name != repositoryForEdit.Name)
                {
                    var resName = await Service.SystemValues.SaveRepositoryNameAsync(Model.Name);
                    if (!resName.IsValid)
                    {
                        View.ShowInfo(resName.ErrorMessage);
                        return false;
                    }
                    repositoryForEdit.Name = resName.Entity.Name;
                }

                repositoryForEdit.ConnectionString = Model.ConnectionString ;
                repositoryForEdit.Provider = Model.Provider ;
                repositoryForEdit.Orm = Model.Orm;
                repositoryForEdit.ResourcesContainer = Model.ResourcesContainer;
                repositoryForEdit.ResourceContentInDB = Model.ResourceContentInDB;
                repositoryForEdit.ResourcesContainerRootPath = Model.ResourcesContainerRootPath;
                repositoryForEdit.ResourcesContainerRootUrl = Model.ResourcesContainerRootUrl;
                Model.SetIsDirty(false);
                Store.SaveConfig();
                OnSavedEntity(Model);
            }

            else if (EditorMode == EnumRepositoryEditorMode.AddLink)
            {                    
                // Add link repository
                var newService = new ServiceRef(Model, Store.AppUserName, false, Store.Logger);
                if (await newService.Service.TestDbConnection())
                {
                    var msgLinked = ValidateNotLinkedYet(newService);
                    if (msgLinked != null)
                    {
                        View.ShowInfo(msgLinked);
                        return false;
                    }

                    // Only linked if the session's user may use it (registered, or registering now; with
                    // the session's password, when signed in with a KNote user).
                    var authentication = await Store.AuthenticateRepositoryAsync(newService.Service);
                    if (!authentication.IsValid)
                    {
                        View.ShowInfo(authentication.ErrorMessage);
                        return false;
                    }

                    Store.AddServiceRef(newService);
                    Store.AddServiceRefInSettings(newService);
                    Model.SetIsDirty(false);
                    Store.SaveConfig();
                    OnAddedEntity(Model);
                }
                else
                {
                    View.ShowInfo(WinTexts.RepositoryEditor_InvalidDatabase);
                    return false;
                }
            }

            else if (EditorMode == EnumRepositoryEditorMode.Create)
            {
                // Create repository and add link                    
                ServiceRef newService;
                using (new WaitCursor())
                    newService = new ServiceRef(Model, Store.AppUserName, false, Store.Logger, createDatabase: true);
                if (await newService.Service.CreateDataBase())
                {
                    // The database chosen may already exist (and so keeps its own name).
                    var msgLinked = ValidateNotLinkedYet(newService);
                    if (msgLinked != null)
                    {
                        View.ShowInfo(msgLinked);
                        return false;
                    }

                    // Same as for a linked repository. Being the first user registered in this new
                    // database, the current user becomes its Admin (see KntUsersRegisterAsyncCommand).
                    var authentication = await Store.AuthenticateRepositoryAsync(newService.Service);
                    if (!authentication.IsValid)
                    {
                        View.ShowInfo(string.Format(WinTexts.RepositoryEditor_TheRepositoryHasBeenCreatedBut, Environment.NewLine, authentication.ErrorMessage));
                        return false;
                    }

                    Store.AddServiceRef(newService);
                    Store.AddServiceRefInSettings(newService);
                    Model.SetIsDirty(false);
                    Store.SaveConfig();
                    OnAddedEntity(Model);
                }
                else
                {
                    View.ShowInfo(WinTexts.RepositoryEditor_CanTCreateDatabase);
                    return false;
                }
            }

            Finalize();
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }

        return true;
    }

    public async override Task<bool> DeleteModel()
    {
        return await DeleteModel(Service, Service.IdServiceRef);
    }

    public async override Task<bool> DeleteModel(IKntService service, Guid id)
    {            
        Service = service;
        var serviceForDelete = Store.GetServiceRef(id);

        var result = View.ShowInfo(string.Format(WinTexts.RepositoryEditor_AreYouSureYouWantRemove, serviceForDelete?.RepositoryRef.Name), WinTexts.KNoteManagementForm_ToolDeleteNote_ToolTipText, MessageBoxButtons.YesNo);
        if (result == DialogResult.Yes || result == DialogResult.Yes)
        {
            try
            {
                await Store.SaveAndCloseActiveNotes(service.IdServiceRef);
                Store.RemoveServiceRef(serviceForDelete);
                Store.SaveConfig();
                OnDeletedEntity(serviceForDelete.RepositoryRef);
                return true;
            }
            catch (Exception ex)
            {
                View.ShowInfo(ex.Message);
            }
        }
        return false;
    }

    #endregion 

    #region Private methods

    // The name is typed when creating a repository and can be changed when editing it (it is kept in its
    // database, see SaveModel); a linked repository brings its own. RepositoryId is what tells repositories
    // apart, but the user does it by name, so two linked repositories can't be given the same one.
    private string ValidateName()
    {
        if (EditorMode == EnumRepositoryEditorMode.AddLink)
            return null;

        if (string.IsNullOrWhiteSpace(Model.Name))
            return WinTexts.RepositoryEditor_TheRepositoryNameIsRequired;

        var sameName = Store.GetAllServiceRef().FirstOrDefault(s => s.RepositoryId != Model.RepositoryId
            && string.Equals(s.Name?.Trim(), Model.Name.Trim(), StringComparison.OrdinalIgnoreCase));

        return sameName == null ? null : string.Format(WinTexts.RepositoryEditor_ThereIsAlreadyALinkedRepository, sameName.Name);
    }

    // The folders KNote proposed are created with the repository; one the user wrote has to exist (RepositoryRef.Validate).
    private string CreateProposedFolders()
    {
        if (Proposal == null)
            return null;

        try
        {
            if (Model.Provider == "Microsoft.Data.Sqlite" && Path.GetDirectoryName(Model.GetConnectionProperties()["Data Source"]) == Proposal.DataFolder)
                Directory.CreateDirectory(Proposal.DataFolder);
            if (Model.ResourcesContainerRootPath == Proposal.ResourcesFolder)
                Directory.CreateDirectory(Proposal.ResourcesFolder);
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    // Copying a database copies its DB_REPOSITORYID too, so the copy can't be linked next to the original.
    private string ValidateNotLinkedYet(ServiceRef newService)
    {
        var linked = Store.GetServiceRefByRepositoryId(newService.RepositoryId);

        return linked == null ? null : string.Format(WinTexts.RepositoryEditor_ThisDatabaseIsAlreadyLinkedAs, linked.Name);
    }

    #endregion
}

#region Public enums 

public enum EnumRepositoryEditorMode
{
    AddLink,
    Create,
    Management
}

#endregion