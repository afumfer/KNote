using KNote.Ai;
using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// Section «Extract knowledge» of the KNote Atlas window (AtlasCtrl; KNote Atlas, stage 5, 5.2, CU-33): the request, its format, words,
/// where to search (a folder and its subfolders, a period), where to save it, the language and the model. «Estimate» asks the AI for the
/// concepts and searches the notes (AiDocumentProcessor with a client of the model; it can be cancelled): what it shows, and what
/// «Review sources…» (ReviewSourcesCtrl, modal) lets choose, only for this extraction. «Extract» queues it in the Store
/// (Store.DocumentProcessing, as a period summary: after the others, and it goes on if the window is closed) with the concepts and the
/// choice of the estimate, if there is one; its progress, «Cancel» and «Open the note». A change of any field discards the estimate and
/// the choice. Format, words, language, model and folders are kept for the user and the repository (AppUserState.Session.Extractions);
/// the request and the period, not. «Saved extractions» (5.2b, K31, K35): the extractions of the repository, read when the section opens,
/// with «Refresh» and when its run ends; «Open» and «Update» (asked first: what it will do with the note; then a run of the same queue,
/// with the model chosen in the section); «Propose as knowledge card…» (5.5b, K13): a candidate of «Knowledge base», with the name asked;
/// «Add to a card…» (5.5c): its notes added to a card that exists (a ProjectManager: the command decides).
/// Included in the KNote Atlas window (no [KntAuthorize]: the commands decide, Staff).
/// </summary>
public class RepositoryExtractionCtrl : CtrlViewEmbeddableBase<IViewExtraction>
{
    #region Private fields

    private int _version;
    private CancellationTokenSource _estimateCancellation;
    private AiProviderRef _usedProvider;
    // While the fields of a repository are being applied, nothing is kept (they would be kept half applied).
    private bool _applying;

    private AiProviderRef _provider;
    private string _request = "";
    private EnumExtractionFormat _format = EnumExtractionFormat.Synthesis;
    private int _words = ExtractionDocument.DefaultWords;
    private DateTime? _from;
    private DateTime? _to;
    private string _language = "";
    // The run after whose end the list was read again (one reading per run).
    private DocumentProcessRun _listedAfterRun;

    #endregion

    #region Constructor

    public RepositoryExtractionCtrl(Store store) : base(store)
    {
        ControllerName = SummaryTexts.ExtractionTitle;
        SaveSettings = () => Store.SaveConfig();
        Store.Events.Subscribe<DocumentProcessingProgressChanged>(OnProgressChanged);
        Store.Events.Subscribe<SemanticIndexProgressChanged>(OnOtherJobChanged);
        Store.Events.Subscribe<ResourceProcessingProgressChanged>(OnOtherJobChanged);
    }

    #endregion

    #region Properties

    public IKntService Service { get; private set; }

    public List<AiProviderRef> Providers { get; private set; } = new();

    public string Request { get => _request; set => Change(ref _request, value ?? "", WinTexts.RepositoryExtraction_Request, remember: false); }

    public EnumExtractionFormat Format { get => _format; set => Change(ref _format, value, WinTexts.RepositoryExtraction_Format); }

    public int Words { get => _words; set => Change(ref _words, value, WinTexts.NotesSearchParamForm_RadioSearchWords); }

    public DateTime? From { get => _from; set => Change(ref _from, value?.Date, WinTexts.RepositoryExtraction_Period, remember: false); }

    public DateTime? To { get => _to; set => Change(ref _to, value?.Date, WinTexts.RepositoryExtraction_Period, remember: false); }

    public string Language { get => _language; set => Change(ref _language, value ?? "", WinTexts.LongDocumentSummaryForm_LabelLanguage); }

    // The model chosen; null: the repository's recommended one (resolved when it is used, as in the web).
    public AiProviderRef Provider { get => _provider; set => Change(ref _provider, value, WinTexts.LongDocumentSummaryForm_LabelModel); }

    // Where to search (null: the whole repository) and where to save (null: «KNote Summary»).
    public FolderInfoDto SearchFolder { get; private set; }

    public string SearchFolderText { get; private set; } = ExtractionSectionRules.AllFolders;

    public FolderInfoDto SaveFolder { get; private set; }

    public string SaveFolderText { get; private set; } = ExtractionSectionRules.DefaultSaveFolder;

    public string FieldsError => ExtractionSectionRules.Error(Request, From, To);

    public DocumentProcessEstimateDto Estimate { get; private set; }

    public string EstimateError { get; private set; }

    public bool IsEstimating { get; private set; }

    // Why the last estimate is gone, if a field discarded it (DiscardBy); null after a new one or another repository.
    public string DiscardedText { get; private set; }

    // The notes chosen in «Review sources…» (null: the ones KNote finds).
    public List<Guid> ChosenSourceIds { get; private set; }

    public string EstimateText
    {
        get
        {
            if (EstimateError != null)
                return EstimateError;
            if (IsEstimating)
                return WinTexts.RepositoryExtraction_EstimatingTheAISplitsTheRequest;
            if (Estimate == null)
                return "";
            var lines = SummaryTexts.EstimateLines(Estimate, _usedProvider?.Provider).ToList();
            if (ChosenSourceIds != null)
                lines.Add(ExtractionSectionRules.ReviewedText(ChosenSourceIds.Count));
            return string.Join("\r\n", lines);
        }
    }

    // The run of the Store this section follows (T30): the extraction of this repository queued or running or, without any, the last one.
    public DocumentProcessRun ExtractionRun => Service == null ? null : Store.DocumentProcessing.FindExtraction(Service);

    public DocumentProcessProgressDto Progress => ExtractionRun?.Progress;

    public bool IsRunning => ExtractionRun?.IsRunning == true;

    public string ProgressText => Progress == null ? "" : SummaryTexts.Progress(Progress);

    public bool CanEstimate => Service != null && !IsRunning && !IsEstimating && !IsCheckingUpdate && Providers.Count > 0 && FieldsError == null;

    public bool CanReview => !IsEstimating && Estimate?.Extraction?.Sources.Count > 0;

    public bool CanExtract => Service != null && !IsRunning && !IsEstimating && !IsCheckingUpdate && Providers.Count > 0 && FieldsError == null;

    public bool CanOpenNote => !IsRunning && SummaryTexts.HasNote(Progress);

    // «Saved extractions»: the newest first; null until they are read.
    public List<SavedExtractionDto> SavedExtractions { get; private set; }

    // Why the list could not be read, or null.
    public string SavedError { get; private set; }

    // The one selected in the list (the view writes it).
    public SavedExtractionDto SelectedSaved { get; set; }

    public bool CanOpenSaved => Service != null && SelectedSaved != null;

    public bool CanProposeSaved => Service != null && KnowledgeCandidateSectionRules.CanPropose(SelectedSaved);

    public bool CanAddSavedToCard => CanProposeSaved;

    public bool CanUpdateSaved => Service != null && !IsRunning && !IsEstimating && !IsCheckingUpdate && Providers.Count > 0 && SelectedSaved?.CanUpdate == true;

    // While «Update» searches the notes again, before it asks.
    public bool IsCheckingUpdate { get; private set; }

    // The model (the repository's recommended LLM) and its client (replaced by the tests).
    internal Func<IKntService, Task<(AiProviderRef Provider, ResourceDescriberDto Info)>> ChooseModel { get; set; }

    internal Func<AiProviderRef, IChatClient> CreateChatClient { get; set; }

    // Chooses a folder of the repository, from the one given (the folder selector; replaced by the tests).
    internal Func<Guid?, FolderInfoDto> ChooseFolder { get; set; }

    // Runs «Review sources…» (replaced by the tests).
    internal Action<ReviewSourcesCtrl> RunReview { get; set; }

    // Writes the fields kept (Store.State) to disk: at «Estimate», «Extract» and when the section is closed. Store.SaveConfig is the
    // app's: the tests replace it.
    internal Action SaveSettings { get; set; }

    // Asks before «Update» (replaced by the tests): the question and whether Cancel is the default; true, go on.
    internal Func<string, bool, bool> Confirm { get; set; }

    #endregion

    #region Controller implementation

    protected override IViewExtraction CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<RepositoryExtractionCtrl, IViewExtraction>(this);
    }

    #endregion

    #region Public methods

    // The repository of the window, with the fields as the user left them in it (the request and the period stay as they are).
    public async Task LoadAsync(IKntService service)
    {
        var changed = service != Service;
        if (changed && Service != null)
            SaveSettings?.Invoke();
        Service = service;
        if (changed)
        {
            Discard();
            Providers = Store.Settings.Ai.Providers.Where(p => p.IsChat).ToList();
            await ApplyParametersAsync(service);
            SavedExtractions = null;
            SavedError = null;
            SelectedSaved = null;
            View.RefreshView();
            await LoadSavedAsync();
            return;
        }
        View.RefreshView();
    }

    /// <summary>The saved extractions of the repository (read from their notes each time), keeping the one selected.</summary>
    public async Task LoadSavedAsync()
    {
        var service = Service;
        if (service == null)
            return;
        try
        {
            var read = await OffUiThread.RunAsync(() => service.Summaries.GetSavedExtractionsAsync());
            if (service != Service)
                return;
            if (read.IsValid)
            {
                SavedExtractions = read.Entity ?? new();
                SavedError = null;
                SelectedSaved = SavedExtractions.FirstOrDefault(s => s.NoteId == SelectedSaved?.NoteId);
            }
            else
                SavedError = read.ErrorMessage;
        }
        catch (Exception ex)
        {
            if (service != Service)
                return;
            Store.Logger?.LogWarning(ex, "KNote Atlas: the saved extractions could not be read.");
            SavedError = ex.Message;
        }
        if (ControllerState != EControllerState.Finalized)
            View.RefreshView();
    }

    public DocumentProcessRequestDto ExtractionRequest(bool withEstimate = true) => new()
    {
        Kind = EnumDocumentProcessKind.Extraction,
        ProviderAlias = Provider?.Alias,
        Language = Language?.Trim(),
        Extraction = ExtractionSectionRules.Request(Request, Format, Words, SearchFolder?.FolderId, From, To, SaveFolder?.FolderId,
            withEstimate ? Estimate?.Extraction?.Concepts : null, withEstimate ? ChosenSourceIds : null)
    };

    /// <summary>What the extraction would read and take: the AI splits the request in concepts and the notes are searched.</summary>
    public async Task EstimateAsync()
    {
        if (!CanEstimate)
            return;
        Discard();
        SaveSettings?.Invoke();
        var version = _version;
        var service = Service;
        IsEstimating = true;
        _estimateCancellation = new CancellationTokenSource();
        var cancellationToken = _estimateCancellation.Token;
        View.RefreshView();
        try
        {
            _usedProvider = await ProviderToUseAsync();
            if (_usedProvider == null)
            {
                EstimateError = WinTexts.LongDocumentSummary_ThereIsNoAIProviderOf;
                return;
            }
            var estimate = await AiDocumentProcessor.EstimateAsync(service, _usedProvider, ExtractionRequest(withEstimate: false), Store.Logger,
                cancellationToken, CreateChatClient ?? (p => AiChatClientFactory.Create(p)));
            if (version != _version || service != Service)
                return;
            if (estimate.NotAuthorized)
            {
                ShowResultError(estimate);
                return;
            }
            if (estimate.IsValid)
            {
                Estimate = estimate.Entity;
                // What it would wait for in the queue of the app (T.3a, T24).
                if (Estimate != null)
                    Estimate.JobsAhead = Store.Jobs.AiJobsAhead();
            }
            else
                EstimateError = estimate.ErrorMessage;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (version == _version)
                EstimateError = ex.Message;
        }
        finally
        {
            if (version == _version)
            {
                IsEstimating = false;
                _estimateCancellation?.Dispose();
                _estimateCancellation = null;
                if (ControllerState != EControllerState.Finalized)
                    View.RefreshView();
            }
        }
    }

    /// <summary>Stops the estimate going on (nothing is kept) or else the run of this section (the others of the queue go on).</summary>
    public void Cancel()
    {
        if (IsEstimating)
        {
            Discard();
            View.RefreshView();
        }
        else if (ExtractionRun is { IsRunning: true } run)
            Store.DocumentProcessing.Cancel(run);
    }

    /// <summary>«Review sources…»: the choice accepted is used by «Extract».</summary>
    public bool ReviewSources()
    {
        if (!CanReview)
            return false;
        var review = new ReviewSourcesCtrl(Store, Service, Estimate.Extraction, ChosenSourceIds);
        (RunReview ?? (r => r.RunModal()))(review);
        if (!review.Accepted)
            return false;
        ChosenSourceIds = review.Chosen;
        View.RefreshView();
        return true;
    }

    /// <summary>Queues the extraction in the Store (T.3a, T24: after the others of the queue): false (and why) with too many queued.</summary>
    public async Task<bool> ExtractAsync()
    {
        if (!CanExtract)
            return false;
        var provider = await ProviderToUseAsync();
        if (provider == null)
        {
            View.ShowInfo(WinTexts.LongDocumentSummary_ThereIsNoAIProviderOf);
            return false;
        }
        var index = await Service.SemanticSearch.GetIndexStatusAsync();
        var hasIndex = index.IsValid && index.Entity?.Status != EnumSemanticIndexStatus.None;
        var repositoryName = Store.GetServiceRef(Service.IdServiceRef)?.Name;
        var started = Store.DocumentProcessing.Start(Service, repositoryName, provider, ExtractionRequest(), hasIndex);
        if (!started.IsValid)
        {
            View.ShowInfo(started.ErrorMessage);
            return false;
        }
        SaveSettings?.Invoke();
        View.RefreshView();
        return true;
    }

    /// <summary>
    /// «Update» of the saved extraction selected (K31): its notes searched again first (its estimate: without the AI if it kept its
    /// concepts; else one call for them, not made again by the run), then asked with what changed, what it takes and what it does with the
    /// note (Cancel by default if nothing changed), then queued as an extraction with its own request and the model of the section. False
    /// if it was not queued.
    /// </summary>
    public async Task<bool> UpdateSavedAsync()
    {
        if (!CanUpdateSaved)
            return false;
        var saved = SelectedSaved;
        var provider = await ProviderToUseAsync();
        if (provider == null)
        {
            View.ShowInfo(WinTexts.LongDocumentSummary_ThereIsNoAIProviderOf);
            return false;
        }
        var service = Service;
        DocumentProcessEstimateDto estimate;
        IsCheckingUpdate = true;
        View.RefreshView();
        try
        {
            var checkedUpdate = await AiDocumentProcessor.EstimateAsync(service, provider, ExtractionSectionRules.UpdateRequest(saved, Provider?.Alias),
                Store.Logger, CancellationToken.None, CreateChatClient ?? (p => AiChatClientFactory.Create(p)));
            if (service != Service || ControllerState == EControllerState.Finalized)
                return false;
            if (!checkedUpdate.IsValid)
            {
                ShowResultError(checkedUpdate);
                return false;
            }
            estimate = checkedUpdate.Entity;
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "KNote Atlas: the update of an extraction could not be checked.");
            View.ShowInfo(ex.Message);
            return false;
        }
        finally
        {
            IsCheckingUpdate = false;
            if (ControllerState != EControllerState.Finalized)
                View.RefreshView();
        }
        var question = ExtractionSectionRules.UpdateQuestion(saved, provider.Model, estimate);
        var cancelByDefault = ExtractionSectionRules.NothingChanged(saved, estimate);
        var confirm = Confirm ?? ((q, c) => View.Confirm(q, ExtractionSectionRules.SavedTitle, c));
        if (!confirm(question, cancelByDefault) || !CanUpdateSaved)
            return false;
        var index = await Service.SemanticSearch.GetIndexStatusAsync();
        var hasIndex = index.IsValid && index.Entity?.Status != EnumSemanticIndexStatus.None;
        var repositoryName = Store.GetServiceRef(Service.IdServiceRef)?.Name;
        var started = Store.DocumentProcessing.Start(Service, repositoryName, provider, ExtractionSectionRules.UpdateRequest(saved, Provider?.Alias, estimate), hasIndex);
        if (!started.IsValid)
        {
            View.ShowInfo(started.ErrorMessage);
            return false;
        }
        View.RefreshView();
        return true;
    }

    /// <summary>«Propose as knowledge card…» of the saved extraction selected (K13): the name asked until it is right or cancelled. A
    /// ProjectManager decides it in «Knowledge base».</summary>
    public async Task<bool> ProposeSavedAsync()
    {
        if (!CanProposeSaved)
            return false;
        var saved = SelectedSaved;
        var service = Service;
        var cards = await ReadCardsAsync(service);
        string name = null;
        while (true)
        {
            name = View.AskCardName(saved, cards.Entity ?? new(), name);
            if (name == null)
                return false;
            var error = KnowledgeRules.NameError(name, null);
            if (error != null)
            {
                View.ShowInfo(error);
                continue;
            }
            var proposal = new KnowledgeCardProposalDto { ExtractionNoteId = saved.NoteId, Name = name };
            var proposed = await OffUiThread.RunAsync(() => service.Knowledge.ProposeCardAsync(proposal));
            if (proposed.NotAuthorized)
            {
                ShowResultError(proposed);
                return false;
            }
            if (proposed.IsValid)
            {
                View.ShowInfo(KnowledgeCandidateSectionRules.Proposed(proposed.Entity));
                return true;
            }
            View.ShowInfo(proposed.ErrorMessage);
        }
    }

    /// <summary>«Add to a card…» of the saved extraction selected (5.5c): the notes it read added to the card chosen; nothing is written now
    /// and the extraction doesn't change.</summary>
    public async Task<bool> AddSavedToCardAsync()
    {
        if (!CanAddSavedToCard)
            return false;
        var saved = SelectedSaved;
        var service = Service;
        var cards = await ReadCardsAsync(service);
        if (!cards.IsValid)
        {
            ShowResultError(cards);
            return false;
        }
        if (KnowledgeAddRules.Cards(cards.Entity).Count == 0)
        {
            View.ShowInfo(KnowledgeAddRules.NoCards);
            return false;
        }
        var input = new KnowledgeAddToCardInput(KnowledgeAddRules.From(saved), KnowledgeCandidateSectionRules.ProposedName(saved),
            KnowledgeAddRules.NoteIds(saved), cards.Entity);
        if (View.AskCardToAdd(input) is not { } choice)
            return false;
        var added = await OffUiThread.RunAsync(() => service.Knowledge.AddNotesToCardAsync(new KnowledgeAddNotesDto { CardNoteId = choice.CardNoteId, ExtractionNoteId = saved.NoteId }));
        if (!added.IsValid)
        {
            ShowResultError(added);
            return false;
        }
        View.ShowInfo(KnowledgeAddRules.Added(added.Entity));
        return true;
    }

    // The cards of the knowledge base, that this section doesn't show: to choose one, or to warn of the one a name looks like.
    private static Task<Result<List<KnowledgeCardInfoDto>>> ReadCardsAsync(IKntService service) =>
        OffUiThread.RunAsync(() => service.Knowledge.GetCardsAsync());

    /// <summary>The note of the saved extraction selected, in the note editor.</summary>
    public Task OpenSavedAsync() => CanOpenSaved ? OpenAsync(SelectedSaved.NoteId) : Task.CompletedTask;

    /// <summary>The note with the extraction, in the note editor.</summary>
    public async Task OpenNoteAsync()
    {
        if (Progress?.NoteId is Guid noteId)
            await OpenAsync(noteId);
    }

    private async Task OpenAsync(Guid noteId)
    {
        var editor = new NoteEditorCtrl(Store);
        if (await editor.LoadModelById(Service, noteId, false))
            editor.Run();
        else
            editor.Dispose();
    }

    public async Task<bool> ChooseSearchFolderAsync()
    {
        var folder = Service == null ? null : (ChooseFolder ?? ChooseWithSelector)(SearchFolder?.FolderId);
        if (folder == null)
            return false;
        SearchFolder = folder;
        SearchFolderText = await PathOfAsync(Service, folder);
        FieldChanged(WinTexts.RepositoryExtraction_SearchIn);
        return true;
    }

    public void ClearSearchFolder()
    {
        if (SearchFolder == null)
            return;
        SearchFolder = null;
        SearchFolderText = ExtractionSectionRules.AllFolders;
        FieldChanged(WinTexts.RepositoryExtraction_SearchIn);
    }

    public async Task<bool> ChooseSaveFolderAsync()
    {
        var folder = Service == null ? null : (ChooseFolder ?? ChooseWithSelector)(SaveFolder?.FolderId);
        if (folder == null)
            return false;
        SaveFolder = folder;
        SaveFolderText = await PathOfAsync(Service, folder);
        FieldChanged(WinTexts.RepositoryExtraction_SaveIn);
        return true;
    }

    public void ClearSaveFolder()
    {
        if (SaveFolder == null)
            return;
        SaveFolder = null;
        SaveFolderText = ExtractionSectionRules.DefaultSaveFolder;
        FieldChanged(WinTexts.RepositoryExtraction_SaveIn);
    }

    public override void Dispose()
    {
        Store.Events.Unsubscribe<DocumentProcessingProgressChanged>(OnProgressChanged);
        Store.Events.Unsubscribe<SemanticIndexProgressChanged>(OnOtherJobChanged);
        Store.Events.Unsubscribe<ResourceProcessingProgressChanged>(OnOtherJobChanged);
        _estimateCancellation?.Cancel();
        if (Service != null)
            SaveSettings?.Invoke();
        base.Dispose();
    }

    #endregion

    #region Private methods

    private Guid RepositoryId => Service?.RepositoryRef?.RepositoryId ?? Guid.Empty;

    // A field changed: the estimate and the choice of the sources are of the fields as they were. label: the field's, to say why.
    private void Change<T>(ref T field, T value, string label, bool remember = true)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        if (remember)
            Remember();
        if (!_applying)
            DiscardBy(label);
    }

    private void FieldChanged(string label)
    {
        Remember();
        DiscardBy(label);
        View.RefreshView();
    }

    // The estimate discarded by a change of a field: the section says which one (an estimate lost without a reason was a bug report).
    private void DiscardBy(string label)
    {
        var hadEstimate = Estimate != null || IsEstimating || ChosenSourceIds != null;
        Discard();
        if (hadEstimate)
            DiscardedText = ExtractionSectionRules.DiscardedText(label);
    }

    // The estimate (one going on is cancelled and left behind) and the choice of the sources.
    private void Discard()
    {
        _version++;
        if (_estimateCancellation != null)
        {
            _estimateCancellation.Cancel();
            _estimateCancellation.Dispose();
            _estimateCancellation = null;
        }
        IsEstimating = false;
        Estimate = null;
        EstimateError = null;
        DiscardedText = null;
        ChosenSourceIds = null;
    }

    // The model of the extraction: the one chosen or the repository's recommended one (else the first chat provider).
    private async Task<AiProviderRef> ProviderToUseAsync()
    {
        if (Provider != null)
            return Provider;
        if (Providers.Count == 0)
            return null;
        var (provider, _) = await (ChooseModel ?? Store.GetPhotoDescriberAsync)(Service);
        return provider ?? Providers.FirstOrDefault();
    }

    private RepositoryExtractionState SavedState() => Store.State.Session.Extractions
        .FirstOrDefault(s => s.RepositoryId == RepositoryId && string.Equals(s.UserName ?? "", Store.AppUserName ?? "", StringComparison.OrdinalIgnoreCase));

    // The fields kept as they are now, in Store.State for the user and the repository (written to disk by SaveSettings).
    private void Remember()
    {
        if (_applying || Service == null)
            return;
        var state = SavedState();
        if (state == null)
            Store.State.Session.Extractions.Add(state = new RepositoryExtractionState { RepositoryId = RepositoryId, UserName = Store.AppUserName });
        state.Parameters = new ExtractionParametersDto
        {
            Format = Format, Words = Words, Language = Language, ProviderAlias = Provider?.Alias,
            SearchFolderId = SearchFolder?.FolderId, FolderId = SaveFolder?.FolderId
        };
    }

    // The fields as the user left them in this repository (the defaults the first time). A folder or a model that no longer exists is
    // left out.
    private async Task ApplyParametersAsync(IKntService service)
    {
        var parameters = SavedState()?.Parameters;
        _applying = true;
        try
        {
            Format = parameters?.Format ?? EnumExtractionFormat.Synthesis;
            Words = ExtractionDocument.ClampWords(parameters?.Words ?? ExtractionDocument.DefaultWords);
            Language = parameters?.Language ?? "";
            Provider = string.IsNullOrEmpty(parameters?.ProviderAlias) ? null : Providers.FirstOrDefault(p => p.Alias == parameters.ProviderAlias);
            (SearchFolder, SearchFolderText) = await FolderAsync(service, parameters?.SearchFolderId, ExtractionSectionRules.AllFolders);
            (SaveFolder, SaveFolderText) = await FolderAsync(service, parameters?.FolderId, ExtractionSectionRules.DefaultSaveFolder);
        }
        finally
        {
            _applying = false;
        }
    }

    private async Task<(FolderInfoDto Folder, string Text)> FolderAsync(IKntService service, Guid? folderId, string noneText)
    {
        if (folderId is not Guid id)
            return (null, noneText);
        try
        {
            var folder = await OffUiThread.RunAsync(() => service.Folders.GetAsync(id));
            if (folder.IsValid && folder.Entity != null)
                return (folder.Entity, await PathOfAsync(service, folder.Entity));
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "KNote Atlas: a folder of the extraction could not be read.");
        }
        return (null, noneText);
    }

    private static async Task<string> PathOfAsync(IKntService service, FolderInfoDto folder)
    {
        var path = await OffUiThread.RunAsync(() => service.Folders.GetPathAsync(folder.FolderId));
        return path.IsValid && !string.IsNullOrEmpty(path.Entity) ? path.Entity : folder.Name;
    }

    // The progress of the extraction of this section.
    private void OnProgressChanged(DocumentProcessingProgressChanged change)
    {
        if (Service == null || ControllerState == EControllerState.Finalized || change.Run != ExtractionRun)
            return;
        View.RefreshView();
        // Its note is in the list now (once per run).
        if (change.Run.Progress?.Phase == EnumDocumentProcessPhase.Completed && change.Run != _listedAfterRun)
        {
            _listedAfterRun = change.Run;
            _ = LoadSavedAsync();
        }
    }

    // Another run of KNote Atlas that starts or ends: «Extract» waits for it.
    private void OnOtherJobChanged<T>(T change)
    {
        if (Service != null && ControllerState != EControllerState.Finalized)
            View.RefreshView();
    }

    private FolderInfoDto ChooseWithSelector(Guid? selected)
    {
        var folderSelector = new FoldersSelectorCtrl(Store);
        folderSelector.ServicesRef = new List<ServiceRef> { Store.GetServiceRef(Service.IdServiceRef) };
        folderSelector.SelectedFolderId = selected;
        var res = folderSelector.RunModal();
        return res.Entity == EControllerResult.Executed ? folderSelector.SelectedEntity?.FolderInfo : null;
    }

    #endregion
}
