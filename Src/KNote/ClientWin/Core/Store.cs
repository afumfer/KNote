using KNote.ClientWin.Controllers;
using KNote.Ai;
using KNote.ClientWin.Views;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Repository.EntityFramework.Entities;
using KNote.Service.Core;
using KntScript;
using Microsoft.Extensions.Logging;

using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using KNote.ClientWin.Utils;

namespace KNote.ClientWin.Core;

public class Store
{
    #region Private fields

    private readonly ServiceRefRegistry _serviceRefRegistry;

    private readonly ControllerRegistry _controllerRegistry;

    private ServiceRef _assistantServiceRef;

    #endregion 

    #region Public properties, application state 

    // What the user configures (persisted in KNoteData.config) and what the application remembers by
    // itself between sessions (window positions, last active repository...).
    public AppUserSettings Settings { get; protected set; }

    // The embedding models of this installation (KNote Atlas): its embeddings providers. Given to each repository's
    // service in AddServiceRef (IKntService.EmbeddingGenerators).
    public IKntEmbeddingGenerators EmbeddingGenerators { get; }

    // The reader of the documents (KNote Atlas, stage 4), given to each repository's service as EmbeddingGenerators.
    public IKntDocumentReader DocumentReader { get; } = new AiDocumentReader();

    public AppUserState State { get; protected set; }

    // The user of this session: the Windows account, or the KNote user name typed in the sign-in dialog
    // (see Security.AuthenticationMode). Every ServiceRef is created with it.
    public string AppUserName { get; set; }

    // How AppUserName signed in, and its role in each linked repository (see AuthenticateRepositoryAsync).
    public KntSecurityContext Security { get; } = new();

    // How a refused use case is reported to the user (see CtrlBase.CheckAccess), without creating the
    // refused controller's view. Program sets it to a message box; null (only logged) until then, so a
    // Store built elsewhere (tests) never blocks on a dialog nobody can close.
    public Action<string> AccessDeniedNotifier { get; set; }

    public string ComputerName { get; set; }

    public Version AppVersion { get { return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version; } }

    public readonly IFactoryViews FactoryViews;

    public DomainEventBus Events { get; } = new();

    // The job engine of the app (KNote's background jobs, T.2a): everything the app does in the background goes through it. Started after
    // linking the repositories (Program), stopped when the app closes.
    private DesktopJobs _jobs;
    public DesktopJobs Jobs => _jobs ??= new DesktopJobs(this);

    // The app closes: the engine stops, if it was created (what is done is kept).
    public void StopJobs() => _jobs?.Stop(TimeSpan.FromSeconds(10));

    // Who brings the semantic index up to date for the searches of the app (J6, T5, T14): the IndexRefreshJob of the app's engine.
    private DesktopIndexRefresher _indexRefresher;
    public IKntIndexRefresher IndexRefresher => _indexRefresher ??= new DesktopIndexRefresher(this);

    // The run of the semantic index (KNote Atlas), one at a time in the app (see SemanticIndexJob).
    private SemanticIndexJob _semanticIndex;
    public SemanticIndexJob SemanticIndex => _semanticIndex ??= new SemanticIndexJob(Events, Jobs);

    // The run of «Process pending resources» (KNote Atlas, stage 4), one at a time in the app: see ResourceProcessingJob.
    private ResourceProcessingJob _resourceProcessing;
    public ResourceProcessingJob ResourceProcessing => _resourceProcessing ??= new ResourceProcessingJob(Events, SemanticIndex, Jobs);

    // The summary of a long document (KNote Atlas, stage 2), one at a time in the app: see DocumentProcessingJob.
    private DocumentProcessingJob _documentProcessing;
    public DocumentProcessingJob DocumentProcessing => _documentProcessing ??= new DocumentProcessingJob(Events, SemanticIndex, Jobs);

    // The three runs of KNote Atlas are jobs of the Ai lane of the app's engine: one of each kind at a time, and the engine runs them one
    // after another (one Ollama). Since T.2b no window refuses a run because another kind runs: it waits in the queue (Jobs.AiLaneBusy).

    /// <summary>
    /// The model that describes the photos of a repository: its recommended LLM if it is configured here, else the provider
    /// the assistant starts with (the last one chosen, or the first one).
    /// </summary>
    public async Task<(AiProviderRef Provider, ResourceDescriberDto Info)> GetPhotoDescriberAsync(IKntService service)
    {
        var providers = Settings.Ai.Providers.Where(p => p.IsChat).ToList();
        var lastAlias = State.Session.LastAiProviderAlias;
        var fallback = providers.FirstOrDefault(p => string.Equals(p.Alias, lastAlias, StringComparison.OrdinalIgnoreCase)) ?? providers.FirstOrDefault();

        var models = await service.SystemValues.GetRepositoryAiModelsAsync();
        return await AiPhotoDescriber.ChooseAsync(providers, fallback, models.IsValid ? models.Entity?.LlmModel : null);
    }

    private KntTextUtils _kntTextUtils;
    public KntTextUtils KntTextUtils
    {
        get
        {
            _kntTextUtils ??= new KntTextUtils();
            return _kntTextUtils;
        }
    }

    public FolderWithServiceRef _defaultFolderWithServiceRef;
    public FolderWithServiceRef DefaultFolderWithServiceRef
    {
        set { _defaultFolderWithServiceRef = value; }
        get { return _defaultFolderWithServiceRef; }
    }

    public FolderWithServiceRef _activeFolderWithServiceRef;
    public FolderWithServiceRef ActiveFolderWithServiceRef
    {            
        get { return _activeFolderWithServiceRef; }            
    }

    public SelectedNotesInServiceRef _selectedNotesInServiceRef;
    public SelectedNotesInServiceRef ActiveFilterWithServiceRef
    {            
        get { return _selectedNotesInServiceRef; }
    }

    public ILogger Logger { get; set; }

    // Set before finalizing the app to have Program.Main start it again once it has closed (e.g. to apply
    // a new color mode, see AppTheme).
    public bool RestartRequested { get; set; }

    private string _kNoteWebViewStyle = null;    
    public string KNoteWebViewStyle
    {
        get
        {
            if (_kNoteWebViewStyle == null)
            {
                if (File.Exists(@$"{AppContext.BaseDirectory}\Resources\KNoteWebViewStyle.css"))
                {
                    var css = File.ReadAllText(@$"{AppContext.BaseDirectory}\Resources\KNoteWebViewStyle.css");
                    _kNoteWebViewStyle = $"<style>{css}</style>";
                }
                else
                    _kNoteWebViewStyle = "";
            }
            return _kNoteWebViewStyle;
        }
    }

    #endregion

    #region Constructor 

    public Store(IFactoryViews factoryViews)
    {
        Settings = new AppUserSettings();
        State = new AppUserState();

        _controllerRegistry = new ControllerRegistry();
        _serviceRefRegistry = new ServiceRefRegistry();
        FactoryViews = factoryViews; //
        // Read from the settings each time: the user edits the AI providers while the app runs.
        EmbeddingGenerators = new AiEmbeddingGenerators(() => Settings?.Ai?.Providers);
    }

    public Store(AppUserSettings settings, AppUserState state, IFactoryViews factoryViews) : this (factoryViews)
    {
        Settings = settings;
        State = state;
    }

    #endregion

    #region Actions    

    public event EventHandler<ControllerEventArgs<FolderWithServiceRef>> ChangedActiveFolderWithServiceRef;
    public void ChangeActiveFolderWithServiceRef(FolderWithServiceRef activeFolderWithServiceRef)
    {
        if(_activeFolderWithServiceRef != activeFolderWithServiceRef)
        {
            _activeFolderWithServiceRef = activeFolderWithServiceRef;
            Logger?.LogTrace("ChangeActiveFolderWithServiceRef {message}", activeFolderWithServiceRef?.ToString());

            // Remembered so the next startup can reactivate the same folder (see
            // KNoteManagementCtrl.OnInitialized). Actually written to disk by the next SaveConfig().
            if (activeFolderWithServiceRef?.FolderInfo != null && activeFolderWithServiceRef.ServiceRef != null)
                State.Session.LastActiveFolderId = activeFolderWithServiceRef.FolderInfo.FolderId;

            ChangedActiveFolderWithServiceRef?.Invoke(this, new ControllerEventArgs<FolderWithServiceRef>(activeFolderWithServiceRef));
        }
    }

    public event EventHandler<ControllerEventArgs<SelectedNotesInServiceRef>> ChangedActiveFilterWithServiceRef;
    public void ChangeSelectedNotesInServiceRef(SelectedNotesInServiceRef selectedNotesInServiceRef)
    {
        if (_selectedNotesInServiceRef != selectedNotesInServiceRef)
        {
            _selectedNotesInServiceRef = selectedNotesInServiceRef;
            Logger?.LogTrace("ChangeActiveFilterWithServiceRef {message}", selectedNotesInServiceRef?.ToString());
            ChangedActiveFilterWithServiceRef?.Invoke(this, new ControllerEventArgs<SelectedNotesInServiceRef>(selectedNotesInServiceRef));
        }
    }
  
    public void AddServiceRef(ServiceRef serviceRef)
    {
        if(serviceRef is null)
            throw new ArgumentNullException(nameof(serviceRef));

        serviceRef.Service.EmbeddingGenerators = EmbeddingGenerators;
        serviceRef.Service.DocumentReader = DocumentReader;
        // The search asks the app's engine for the update of the semantic index (J6, T14).
        serviceRef.Service.IndexRefresher = IndexRefresher;
        // The installation it runs in (T51: the Application info notices it consumes are noted with it).
        serviceRef.Service.JobHost = Jobs.Host;
        serviceRef.Service.CommandExecuting += ServiceRef_CommandExecuting;
        serviceRef.Service.CommandExecuted += ServiceRef_CommandExecuted;

        _serviceRefRegistry.Add(serviceRef);
        Logger?.LogInformation("Added ServiceRef {component}", serviceRef.ToString());
        Events.Publish(new ServiceRefAdded(serviceRef));
    }

    // Republishes every IKntService.CommandExecuting/CommandExecuted from every ServiceRef Store
    // manages onto Store.Events - see DomainEvents.cs's ServiceCommandExecuting/ServiceCommandExecuted
    // doc comment and MonitorCtrl for a reference subscriber.
    private void ServiceRef_CommandExecuting(object sender, CommandExecutingEventArgs e)
        => Events.Publish(new ServiceCommandExecuting(e));

    private void ServiceRef_CommandExecuted(object sender, CommandExecutedEventArgs e)
        => Events.Publish(new ServiceCommandExecuted(e));

    public void AddServiceRefInSettings(ServiceRef serviceRef)
    {
        if (serviceRef is null)
            throw new ArgumentNullException(nameof(serviceRef));

        Settings.Repositories.Items.Add(serviceRef.RepositoryRef);
    }

    public void RemoveServiceRef(ServiceRef serviceRef)
    {
        if (serviceRef is null)
            throw new ArgumentNullException(nameof(serviceRef));

        serviceRef.Service.CommandExecuting -= ServiceRef_CommandExecuting;
        serviceRef.Service.CommandExecuted -= ServiceRef_CommandExecuted;

        _serviceRefRegistry.Remove(serviceRef);
        Security.RemoveRepository(serviceRef.Service);
        Logger?.LogInformation("Removed ServiceRef {component}", serviceRef.ToString());
        Settings.Repositories.Items.Remove(serviceRef.RepositoryRef);
        Events.Publish(new ServiceRefRemoved(serviceRef));
    }

    public List<ServiceRef> GetAllServiceRef()
    {
        return _serviceRefRegistry.GetAll();
    }

    /// <summary>
    /// Whether the search by meaning can be offered in a repository (KNote Atlas): a semantic index with notes and this
    /// installation with its model (SemanticIndexTexts.CanSearch). Without it, the search panels only search by words.
    /// </summary>
    public Task<bool> CanSearchByMeaningAsync(ServiceRef serviceRef) =>
        serviceRef == null ? Task.FromResult(false) : CanSearchByMeaningAsync(serviceRef.Service);

    public async Task<bool> CanSearchByMeaningAsync(IKntService service)
    {
        if (service == null)
            return false;
        try
        {
            var status = await service.SemanticSearch.GetIndexStatusAsync();
            return status.IsValid && SemanticIndexTexts.CanSearch(status.Entity);
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "The semantic index of {repository} could not be read.", service.RepositoryRef?.Name);
            return false;
        }
    }

    public ServiceRef GetServiceRef(Guid id)
    {
        return _serviceRefRegistry.GetById(id);
    }

    // The repository's own id (RepositoryRef.RepositoryId), not ServiceRef.IdServiceRef.
    public ServiceRef GetServiceRefByRepositoryId(Guid repositoryId)
    {
        return _serviceRefRegistry.GetByRepositoryId(repositoryId);
    }

    // By the name the user sees (KntScript functions take it), which, unlike RepositoryId, can change.
    public ServiceRef GetServiceRef(string name)
    {
        return _serviceRefRegistry.GetByName(name);
    }

    public ServiceRef GetFirstServiceRef()
    {
        return _serviceRefRegistry.GetFirst();
    }

    public IKntService GetActiveOrDefaultService()
    {
        if (ActiveFolderWithServiceRef != null)
            return ActiveFolderWithServiceRef.ServiceRef.Service;
        else
            return GetFirstServiceRef().Service;
    }

    public ServiceRef GetActiveOrDefaultServiceRef()
    {
        if (ActiveFolderWithServiceRef != null)
            return ActiveFolderWithServiceRef.ServiceRef;
        else
            return GetFirstServiceRef();
    }

    public void SetAssistantServiceRef(ServiceRef assistantServiceRef)
    {
        _assistantServiceRef = assistantServiceRef;
    }

    public ServiceRef GetAssistantServiceRef()
    {
        return _assistantServiceRef ;
    }

    // A note open in an editor window (the preview of the main window does not count): what is changed elsewhere would be
    // overwritten when that editor saves it.
    public bool IsNoteBeingEdited(Guid noteId) => _controllerRegistry.All.Any(c => !c.EmbededMode
        && ((c is NoteEditorCtrl editor && editor.Model?.NoteId == noteId) || (c is PostItEditorCtrl postIt && postIt.Model?.NoteId == noteId)));

    public void AddController(CtrlBase controller)
    {
        controller.StateControllerChanged += Controller_StateCtrlChanged;

        _controllerRegistry.Add(controller);
        Logger?.LogInformation("Added Component {component}", controller.ToString());
        Events.Publish(new ControllerAdded(controller));
    }

    public void RemoveController(CtrlBase controller)
    {
        controller.StateControllerChanged -= Controller_StateCtrlChanged;

        _controllerRegistry.Remove(controller);
        Logger?.LogInformation("Removed Component {component}", controller.ToString());
        Events.Publish(new ControllerRemoved(controller));
    }

    // Both files live next to each other; see AppConfigStorage.
    private AppConfigStorage _configStorage;

    private AppConfigStorage GetConfigStorage(string configFile)
    {
        if (string.IsNullOrEmpty(configFile))
            configFile = AppUserDataPath.ConfigFile;

        if (_configStorage == null || !string.Equals(_configStorage.SettingsFile, configFile, StringComparison.OrdinalIgnoreCase))
            _configStorage = new AppConfigStorage(configFile, new DpapiSecretProtector());

        return _configStorage;
    }

    public void SaveConfig(string configFile = null)
    {
        try
        {
            GetConfigStorage(configFile).Save(Settings, State);
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "SaveConfig: {message}", configFile ?? AppUserDataPath.ConfigFile);
            throw;
        }
    }

    public void LoadConfig(string configFile = null)
    {
        try
        {
            var result = GetConfigStorage(configFile).Load();
            if (result == null)
                return;

            Settings = result.Settings;
            State = result.State;
            _configNotices.AddRange(result.Notices);

            foreach (var notice in result.Notices)
                Logger?.LogWarning("LoadConfig: {message}", notice);
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "LoadConfig: {message}", configFile ?? AppUserDataPath.ConfigFile);
            throw;
        }
    }

    // Things worth telling the user that were found while loading the configuration (it was upgraded, a
    // backup had to be used, secrets must be entered again...). Returned once, then cleared.
    private readonly List<string> _configNotices = new();

    public void AddConfigNotice(string notice)
    {
        // Linking the repositories can be retried at startup (see Program.LinkRepositoriesAsync): the same
        // notice is only worth telling once.
        if (!_configNotices.Contains(notice))
            _configNotices.Add(notice);
    }

    public IReadOnlyList<string> TakeConfigNotices()
    {
        var notices = _configNotices.ToList();
        _configNotices.Clear();
        return notices;
    }

    public Task<bool> CheckNoteIsActive(Guid noteId)
    {
        foreach (var com in _controllerRegistry.All)
        {
            if (com is NoteEditorCtrl)
            {
                var comNote = (NoteEditorCtrl)com;
                if (comNote.Model.NoteId == noteId && comNote.EditMode == true )
                    return Task.FromResult(true);

            }
        }
        return Task.FromResult(false);
    }

    public Task<bool> CheckPostItIsActive(Guid noteId)
    {
        foreach (var com in _controllerRegistry.All)
        {
            if (com is PostItEditorCtrl)
                if (((PostItEditorCtrl)com).Model.NoteId == noteId)
                    return Task.FromResult(true);
        }
        return Task.FromResult(false);
    }

    // Single rule for "this note is already open on the user's desktop" (in a NoteEditor being
    // edited or in a PostIt) - a note must never have more than one open instance. Every entry
    // point that opens a note from outside its own editor/PostIt (management window, alarms
    // timer, Application info panel, ...) goes through this instead of repeating the two checks.
    public async Task<bool> CheckNoteIsOpenOnDesktop(Guid noteId)
    {
        return await CheckNoteIsActive(noteId) || await CheckPostItIsActive(noteId);
    }

    public async Task<bool> SaveActiveNotes()
    {
        try
        {
            foreach (var com in _controllerRegistry.All)
            {
                // Only PostIts already shown: a PostItEditorCtrl registers itself in its constructor,
                // so one still inside LoadModelById (opened by an alarm or at startup) is also listed
                // here, and saving it would read its not yet filled view back into the model. Same
                // purpose as the EditMode check below, which is only set once a NoteEditorCtrl runs.
                if (com is PostItEditorCtrl postIt && postIt.ControllerState == EControllerState.Started)
                    await postIt.SaveModel();

                // A note open in consult mode can't be saved: skipped without a word (see NoteEditorCtrl).
                if (com is NoteEditorCtrl)
                {
                    var comNote = (NoteEditorCtrl)com;
                    if (comNote.EditMode && !comNote.ConsultMode)
                        await comNote.SaveModel();
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "SaveActiveNotes.");
            return false;
        }
    }

    public async Task<bool> SaveAndCloseActiveNotes(Guid serviceId)
    {
        var stackPostIts = new Stack<PostItEditorCtrl>();
        var stackNotes = new Stack<NoteEditorCtrl>();

        try
        {
            foreach (var com in _controllerRegistry.All)
            {
                if (com is PostItEditorCtrl)
                {                        
                    var comNote = (PostItEditorCtrl)com;
                    if (comNote.ServiceRef.IdServiceRef == serviceId)
                    {
                        await comNote.SaveModel();                            
                        stackPostIts.Push(comNote);
                    }
                }
                if (com is NoteEditorCtrl)
                {
                    var comNote = (NoteEditorCtrl)com;
                    if (comNote.ServiceRef.IdServiceRef == serviceId)
                    {
                        if (comNote.EditMode && !comNote.ConsultMode)
                        {
                            await comNote.SaveModel();                                
                            stackNotes.Push(comNote);
                        }
                    }                        
                }
            }
            while(stackPostIts.Count > 0)
            {
                var postIt = stackPostIts.Pop();
                postIt.Finalize();
            }
            while (stackNotes.Count > 0)
            {
                var note = stackNotes.Pop();
                note.Finalize();
            }

            return true;
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "SaveAndCloseActiveNotes.");
            return false;
        }
    }

    public void HidePostIts()
    {
        foreach (var com in _controllerRegistry.All)
        {
            if (com is PostItEditorCtrl)
            {
                ((PostItEditorCtrl)com).HidePostIt();
            }
        }            
    }

    public void ActivatePostIts()
    {
        foreach (var com in _controllerRegistry.All)
        {
            if (com is PostItEditorCtrl)
                ((PostItEditorCtrl)com).ActivatePostIt();
        }
    }

    public async Task<Guid?> GetUserId(IKntService service)
    {
        var userDto = (await service.Users.GetByUserNameAsync(this.AppUserName)).Entity;
        if (userDto != null)
            return userDto.UserId;
        else
            return null;
    }


    /// <summary>
    /// Decides whether the session's user (AppUserName) can use a repository before it is linked, and
    /// records its role there in Security. Signed in with the Windows account, being registered is enough;
    /// signed in with a KNote user name, the session's password must match too. A user not registered yet
    /// is offered the registration dialog (its role then comes from KntUsersRegisterAsyncCommand). An
    /// invalid result (wrong password, registration cancelled, disabled user...) explains why, and means
    /// the repository must not be linked in this session.
    /// </summary>
    public async Task<Result> AuthenticateRepositoryAsync(IKntService service)
    {
        var result = new Result();
        var alias = service.RepositoryRef?.Name;

        var user = await service.GetCurrentUserAsync();
        if (user == null)
        {
            var userRegisterCtrl = new UserRegisterCtrl(this);
            await userRegisterCtrl.NewModel(service);
            if (userRegisterCtrl.RunModal().Entity != EControllerResult.Executed)
            {
                result.AddErrorMessage($"The user '{AppUserName}' is not registered in the repository '{alias}', so it is not available in this session.");
                return result;
            }
        }
        else if (Security.AuthenticationMode == AppAuthenticationMode.Credentials && !await PasswordIsValidAsync(service))
        {
            result.AddErrorMessage($"The password of the user '{AppUserName}' is not valid in the repository '{alias}', so it is not available in this session. " +
                "An administrator of that repository can set a new one (File > Repositories > Edit repository properties > Users).");
            return result;
        }

        var role = await service.GetCurrentUserRoleAsync();
        if (role == null)
        {
            result.AddErrorMessage($"The user '{AppUserName}' is disabled or has no role in the repository '{alias}', so it is not available in this session.");
            return result;
        }

        Security.SetRepositoryRole(service, role.Value);
        return result;
    }

    private async Task<bool> PasswordIsValidAsync(IKntService service)
    {
        try
        {
            var res = await service.Users.AuthenticateAsync(new UserCredentialsDto { UserName = AppUserName, Password = Security.Password });
            return res.IsValid;
        }
        catch (Exception ex)
        {
            // A user created from the users management screen may have no password at all yet: checking
            // it throws instead of just failing.
            Logger?.LogWarning(ex, "Authenticating {user} in repository {alias} failed.", AppUserName, service.RepositoryRef?.Name);
            return false;
        }
    }

    /// <summary>
    /// Reads again the session user's role in a linked repository (e.g. after its users were edited from
    /// the repository management screen). A user that has lost every role there keeps the repository
    /// linked, without a role (every command is then refused).
    /// </summary>
    public void NotifyAccessDenied(string message)
    {
        Logger?.LogInformation("Access denied: {message}", message);
        AccessDeniedNotifier?.Invoke(message);
    }

    /// <summary>
    /// Running code (KntScript, C#, Python, JavaScript, a natural language request, a shell command) needs
    /// the ProjectManager role, application-wide: a script may touch any repository, and what it does
    /// there is still authorized by the Service layer with the user's role in each one. Every way of
    /// running code goes through the Run*/ExecuteCommand methods below, which check this first (or calls
    /// CheckCanRunScripts itself, see there).
    /// </summary>
    public static readonly KntAuthorizeAttribute RunScriptsRequirement = new(EnumRoles.ProjectManager, AuthorizationScope.Application);

    public bool CanRunScripts => Security.IsAuthorized(RunScriptsRequirement);

    // False (and the user told, unless silent) when the user can't run code. Also called by the few use cases
    // that run a KntScript engine of their own: the KNote assistants of the catalog (KNoteAIAssistantCtrl,
    // NoteEditorCtrl), whose script is code like any other.
    public bool CheckCanRunScripts(bool silent = false)
    {
        if (CanRunScripts)
            return true;

        var message = $"Running scripts requires the role '{KntConst.Roles[RunScriptsRequirement.MinimumRole]}'.";
        if (silent)
            Logger?.LogInformation("Access denied: {message}", message);
        else
            NotifyAccessDenied(message);
        return false;
    }

    public async Task RefreshRepositoryRoleAsync(IKntService service)
    {
        service.ResetCurrentUser();
        var role = await service.GetCurrentUserRoleAsync();
        if (role == null)
            Security.RemoveRepository(service);
        else
            Security.SetRepositoryRole(service, role.Value);
    }

    #endregion

    #region Common controllers extensions

    private NotesSelectorCtrl _notesSelector = null;
    protected NotesSelectorCtrl NotesSelector
    {
        get
        {
            if (_notesSelector == null)
            {
                _notesSelector = new NotesSelectorCtrl(this);
                _notesSelector.EmbededMode = false;
                // NoteNumber and Tags stay visible: EnableTextFilter's second filter is applied
                // against those columns, so hiding them would make the filter hard to reason about.
                _notesSelector.HiddenColumns = "Priority, InternalTags, ModificationDateTime, CreationDateTime";
                _notesSelector.EnableTextFilter = true;
            }
            return _notesSelector;
        }
    }

    #endregion 

    #region Helper event handlers

    private void Controller_StateCtrlChanged(object sender, ControllerEventArgs<EControllerState> e)
    {
        Events.Publish(new ControllerStateChanged((CtrlBase)sender, e.Entity));
    }

    internal void OnControllerNotification(CtrlBase controller, string message)
    {
        Events.Publish(new ControllerNotification(controller, message));
    }

    #endregion

    #region Utils public methods

    // "item" is a NoteType name (e.g. KntConst.TemplateTag/CodeTag/PromptTag/AssistantTag - kept as
    // the same "@..." identifiers, just now naming a NoteType instead of a Tags value): catalog notes
    // (templates, code snippets, prompts, assistants) are classified by NoteTypeId, resolved here by
    // name, rather than by a tag on Tags. The 5 callers (NoteEditorCtrl.GetCatalogTemplate/GetCatalogCode/
    // ExecKNoteAssistant, KNoteAIAssistantCtrl.GetCatalogPrompt/ExecChatAssistant) are unaffected by
    // this - they still just pass the same KntConst string.
    public async Task<NoteDto> GetCatalogItem(ServiceRef serviceRef, string item, string viewTitle)
    {
        var noteTypesRes = await serviceRef.Service.NoteTypes.GetAllAsync();
        var noteType = noteTypesRes.Entity?.FirstOrDefault(nt => nt.Name == item);

        if (noteType == null)
        {
            KntMessageBox.Show(
                $"The repository \"{serviceRef.Name}\" does not have the note type \"{item}\" yet. An administrator can add it: in the properties of the repository, tab \"Note types\", check \"{SystemTypes.ShowTypes}\", choose it and press \"{SystemTypes.AddToRepository}\".",
                "KNote", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        await NotesSelector.LoadFilteredEntities(serviceRef.Service, new NotesFilterDto { NoteTypeId = noteType.NoteTypeId }, false);
        NotesSelector.ViewTitle = viewTitle;

        var res = NotesSelector.RunModal();

        if (res.Entity == EControllerResult.Executed)
        {
            //return NotesSelector.SelectedEntity;
            return NotesSelector.Service.Notes.GetAsync(NotesSelector.SelectedEntity.NoteId).Result.Entity;
        }
        else
            return null;
    }

    // The folder's path in the folders tree (Service: Folders.GetPathAsync, shared with the web app).
    public async Task<string> GetKNoteFolerPath(ServiceRef serviceRef, Guid folderId)
    {
        if (serviceRef == null)
            return string.Empty;

        var res = await serviceRef.Service.Folders.GetPathAsync(folderId);
        if (!res.IsValid)
            Logger?.LogError("GetKNoteFolerPath: {message}", res.ErrorMessage);
        return res.IsValid ? res.Entity : string.Empty;
    }

    #endregion

    #region KntScript and C# code execution

    // service: the one of the repository of the note, where the code it includes is (GetIncludeCode).
    public async Task RunCode(NoteDto note, IKntService service, bool runInNewTask = true, CtrlBase caller = null)
    {
        if (!CheckCanRunScripts())
            return;

        var ct = note.GetContentTypeExt();
        if (ct == null || string.IsNullOrEmpty(ct.ForScript))
            return;

        var code = note?.Script ?? "";

        // Minor UX indicator that a script is running (Fase A+B: wait cursor, always reliable even
        // when the engine below blocks the UI thread synchronously; status bar message via the
        // existing ControllerNotification "toast" channel, shown by KNoteManagementForm when visible -
        // best-effort only for the "knt" + runInNewTask=true case, which fires the script on its own
        // thread and returns immediately, and for cs/py/js/ln below, which just open their own
        // window and return - the indicator only covers the hand-off, not the full run, for those).
        Cursor.Current = Cursors.WaitCursor;
        OnControllerNotification(caller, $"Running {ScriptEngineLabel(ct.ForScript)}...");
        try
        {
            switch (ct.ForScript)
            {
                // runInNewTask repurposed for cs/py/js: it already meant "F5 vs Ctrl+F5" /
                // "the primary run vs the alternate one" for every engine before the interactive
                // console existed - false picks KNote's own embedded console (captures output,
                // accepts input, same as KntScriptConsole's plain "Run" menu), true picks a
                // standalone OS console window (same as its "...in stdout console" entries),
                // fired off on a background task so it doesn't block the caller either way. A
                // dedicated Shift+F5 ("...in stdout console", RunCodeInStdOutConsole below) also
                // reaches the OS-console path explicitly regardless of this flag.
                case "cs":
                case "py":
                case "js":
                    code = AppendIncludeCode(code, await GetIncludeCode(service, note.NoteId, ct.ForScript));
                    if (runInNewTask)
                        RunScriptInOsConsole(ct.ForScript, code);
                    else
                        ShowInteractiveScriptConsole(code, ct.ForScript);
                    break;

                case "ln":
                    // Unlike cs/py/js there's no Process.WaitForExit() to move off the UI thread here -
                    // GetCompletionAsync is already non-blocking async I/O - so runInNewTask doesn't apply.
                    await RunNaturalLanguageCode(code);
                    break;

                default:
                    code = AppendIncludeCode(code, await GetIncludeCode(service, note.NoteId, "knt"));

                    if (runInNewTask)
                        RunKntSCodeInNewThread(code);
                    else
                        RunKntSCode(code);
                    break;
            }
        }
        finally
        {
            Cursor.Current = Cursors.Default;
            OnControllerNotification(caller, "");
        }
    }

    // ContentTypeExt.ForScript code -> display text, in the order the script type selectors show them
    // (NoteEditorForm.comboScriptType, KntScriptConsoleForm.comboLanguage).
    public static readonly (string Code, string Text)[] ScriptTypes =
    {
        ("knt", "KNote Script"),
        ("cs", "C# Script"),
        ("py", "Python Script"),
        ("js", "JavaScript Script"),
        ("ln", "Natural Language"),
    };

    private static string ScriptEngineLabel(string forScript) => forScript switch
    {
        "cs" => "C# script",
        "py" => "Python script",
        "js" => "JavaScript script",
        "ln" => "natural-language prompt",
        _ => "KntScript",
    };

    // cs/py/js are the only engines that shell out to a real OS process, so they're the only ones
    // a standalone "stdout console" window makes sense for - knt runs in-process (KntSEngine) and
    // ln has no process/console at all. Used both by RunCodeInStdOutConsole's own guard and by the
    // UI (NoteEditorForm) to enable/disable its "...in stdout console" menu item per script type.
    public static bool SupportsStdOutConsole(string forScript) =>
        forScript == "cs" || forScript == "py" || forScript == "js";

    // "...in new task" (runInNewTask=true through RunCode) only means something distinct from the
    // primary run (F5) for "knt": RunKntSCodeInNewThread really does move it off the UI thread.
    // For cs/py/js, F5 already opens the (always non-blocking) embedded console, so "in new task"
    // there is now just an alternate name for what "...in stdout console" already does explicitly -
    // redundant, not a real alternative - and for "ln" RunCode ignores runInNewTask entirely. Used
    // by the UI (NoteEditorForm, KNoteManagementCtrl) to disable/skip that option everywhere it no
    // longer adds anything.
    public static bool SupportsNewTaskMode(string forScript) => forScript == "knt";

    public void RunKntSCodeInNewThread(string code)
    {
        var t = new Thread(() => RunKntSCode(code));        
        t.IsBackground = false;
        t.Start();
    }

    // Only ever reached from a note/alarm/KNoteManagement-triggered "knt" run (F5/Ctrl+F5 or an
    // alarm) - the manually-opened KntScript console (Tools menu) has its own separate, embedded
    // KntSEngine/InOutDeviceForm (KntScriptConsoleCtrl's _kntSEngine) and never calls this. So,
    // same as cs/py/js's auto-run console, this window is always a single unattended run: closing
    // it once KntSEngine.Run() returns (which only happens once the script - including any
    // interactive ReadVars prompt, itself a blocking modal dialog - has fully finished) matches
    // that, instead of leaving it sitting there for the user to close by hand.
    public void RunKntSCode(string code)
    {
        if (string.IsNullOrEmpty(code) || !CheckCanRunScripts())
            return;

        var inOutDevice = new InOutDeviceForm();
        var kntScript = new KntSEngine(inOutDevice, new KNoteScriptLibrary(this), false);
        using (KNote.Service.Core.KntHistoryOrigin.Begin(EnumHistoryOrigin.Script)) // its changes are the script's (history, H11)
            kntScript.Run(code);
        inOutDevice.Close();
    }

    // "Natural language" script engine: the note's Script field is sent as a prompt to
    // KNoteAIAssistantCtrl (same completion path used by the AI assistant UI/KntScript's
    // GetKNoteAIAssistantMessage), and the reply is shown in its own view. A fresh Ctrl per
    // execution, closed on view exit, so each run starts a clean conversation - same as
    // cs/py/js/knt, none of which carry state between executions either.
    public async Task RunNaturalLanguageCode(string prompt)
    {
        if (string.IsNullOrEmpty(prompt) || !CheckCanRunScripts())
            return;

        var assistantCtrl = new KNoteAIAssistantCtrl(this);
        assistantCtrl.ResponseMode = EAiResponseMode.Completion;
        var runResult = assistantCtrl.Run();
        if (!runResult.IsValid)
            return;

        await assistantCtrl.GetCompletionAsync(prompt);
        assistantCtrl.ShowAIAssistantView(autoCloseCtrlOnViewExit: true, persistSession: false);
    }

    // cs/py/js script engine: opens KntScriptConsole pre-loaded with the note's code and running
    // it immediately (ConfigureAutoRun), instead of shelling out to a bare, non-capturing process
    // the way this used to. Gives scripts triggered from a note/alarm/KNoteManagement the same
    // live output + stdin interaction already available from the console's own "Run" menu. A
    // fresh Ctrl per execution, same as the other engines - none of them carry state between runs.
    private void ShowInteractiveScriptConsole(string code, string forScript)
    {
        var consoleCtrl = new KntScriptConsoleCtrl(this);
        consoleCtrl.ConfigureAutoRun(code, forScript);
        consoleCtrl.Run();
    }

    // Fire-and-forget on a background task so the caller (RunCode/RunCodeInStdOutConsole) is never
    // blocked by the external process - same as KntScriptConsoleCtrl.RunCSCodeStdOut/RunPyCodeStdOut/
    // RunJsCodeStdOut, which launch the very same "own OS console" mode from its "Run" menu.
    private void RunScriptInOsConsole(string forScript, string code)
    {
        switch (forScript)
        {
            case "cs": _ = Task.Run(() => RunCSCode(code, false)); break;
            case "py": _ = Task.Run(() => RunPyCode(code, false)); break;
            case "js": _ = Task.Run(() => RunJsCode(code, false)); break;
        }
    }

    // Explicit "Shift+F5" entry point (NoteEditor/KNoteManagement): always runs in a standalone OS
    // console, regardless of runInNewTask - unlike RunCode, which only takes that path when
    // runInNewTask happens to be true. Returns false (does nothing) for engines with no OS-process
    // console to speak of (knt, ln) - SupportsStdOutConsole - so the caller can tell the user this
    // note's script type doesn't support it instead of silently doing nothing.
    public async Task<bool> RunCodeInStdOutConsole(NoteDto note, IKntService service, CtrlBase caller = null)
    {
        if (!CheckCanRunScripts())
            return false;

        var ct = note.GetContentTypeExt();
        if (ct == null || !SupportsStdOutConsole(ct.ForScript))
            return false;

        var code = AppendIncludeCode(note?.Script ?? "", await GetIncludeCode(service, note.NoteId, ct.ForScript));

        Cursor.Current = Cursors.WaitCursor;
        OnControllerNotification(caller, $"Running {ScriptEngineLabel(ct.ForScript)} in stdout console...");
        try
        {
            RunScriptInOsConsole(ct.ForScript, code);
        }
        finally
        {
            Cursor.Current = Cursors.Default;
            OnControllerNotification(caller, "");
        }

        return true;
    }

    public (string, string) RunCSCode(string code, bool redirectStandardOut)
        => RunScriptCode(code, "cs", "dotnet run {0}", redirectStandardOut);

    public (string, string) RunPyCode(string code, bool redirectStandardOut)
        => RunScriptCode(code, "py", "python {0}", redirectStandardOut);

    public (string, string) RunJsCode(string code, bool redirectStandardOut)
        => RunScriptCode(code, "js", "node {0}", redirectStandardOut);

    // Shared by every "write to a temp file, then shell out to an interpreter/compiler" script
    // engine (C#, Python, JavaScript, and future ones) - only the file extension and the launch
    // command differ.
    // runCommandTemplate gets the generated file name via {0} (e.g. "dotnet run {0}", "python {0}").
    private (string, string) RunScriptCode(string code, string fileExtension, string runCommandTemplate, bool redirectStandardOut)
    {
        if (!CheckCanRunScripts())
            return ("", "Not authorized to run scripts.");

        string tempDir = Path.GetTempPath();
        string nameFile = $"kntTmpCodeFile_{Guid.NewGuid().ToString()}.{fileExtension}";
        string tempFullFileName = Path.Combine(tempDir, nameFile);

        File.WriteAllText(tempFullFileName, code);

        (var result, var error) = ExecuteCommand(string.Format(runCommandTemplate, nameFile), tempDir, redirectStandardOut);

        File.Delete(tempFullFileName);

        return (result, error);
    }

    public (string, string) ExecuteCommand(string command, string dir, bool redirectStandardOut = true)
    {
        if (!CheckCanRunScripts())
            return ("", "Not authorized to run commands.");

        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    // /C tells CMD to execute the command or set of commands specified below and then terminate.
                    // Multiple commands can be concatenated like this: / C command1 && command2 && command3
                    //   Example: Arguments = $"/C {command} && echo %cd%",
                    Arguments = $"/C {command}",
                    RedirectStandardOutput = redirectStandardOut,
                    RedirectStandardError = redirectStandardOut,
                    UseShellExecute = !redirectStandardOut,
                    CreateNoWindow = !redirectStandardOut,
                    WorkingDirectory = dir
                }
            };

            process.Start();
            string result = "";
            string resultError = "";
            if (redirectStandardOut)
            {
                result = process.StandardOutput.ReadToEnd();
                resultError = process.StandardError.ReadToEnd();
            }
            process.WaitForExit();            
            return (result , resultError);
        }
        catch (System.Exception ex)
        {
            return ("Exception message:", $"Error: {ex.Message}");
        }
    }
    
    // Includes are only pulled from notes explicitly linked to noteId via a TraceNote of type
    // "IncludeCode" (FromId = note providing the code, ToId = noteId, the note being run) - not
    // from every note in the database anymore. Several such TraceNotes are followed in TraceNote.Order.
    // service: the one of the repository of the note. The relations of a note are in its own database, so the
    // catalog repository (GetAssistantServiceRef) has nothing to say here.
    public async Task<string> GetIncludeCode(IKntService service, Guid noteId, string codeType)
    {
        string codeResult = string.Empty;

        var traceNoteTypes = await service.TraceNoteTypes.GetAllAsync();
        var includeType = traceNoteTypes.Entity?.FirstOrDefault(t => t.Name == KntConst.IncludeCode);
        if (includeType == null)
            return codeResult;

        var incomingTraces = await service.Notes.GetTraceNotesFromAsync(noteId);
        if (incomingTraces.Entity == null)
            return codeResult;

        var orderedIncludes = incomingTraces.Entity
            .Where(t => t.TraceNoteTypeId == includeType.TraceNoteTypeId)
            .OrderBy(t => t.Order);

        foreach (var trace in orderedIncludes)
        {
            var inc = await service.Notes.GetAsync(trace.FromId);
            var ct = inc.Entity?.GetContentTypeExt();
            if (ct != null && ct.ForScript == codeType)
                codeResult += $"\r\n\r\n{inc.Entity.Script}";
        }

        return codeResult;
    }

    // Not a real #include: plain text concatenation, one script after another, main note first -
    // the combined text is what actually gets run as a single script.
    private static string AppendIncludeCode(string code, string includeCode) =>
        string.IsNullOrEmpty(includeCode) ? code : $"{code}\r\n\r\n{includeCode}";

    #endregion
}
  