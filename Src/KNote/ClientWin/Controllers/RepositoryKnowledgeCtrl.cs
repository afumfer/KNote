using KNote.Ai;
using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// Section «Knowledge base» of the KNote Atlas window (AtlasCtrl; KNote Atlas, stage 5, 5.4a, K3, K15, K19, K36): the line of the job
/// «Knowledge base» (K14), the cards grouped as the catalog (KnowledgeSectionRules.Rows) with their sources, date, model and marks, «Open»
/// and «Open the catalog». The actions are of a ProjectManager (the commands decide and the user is told when they are refused): «New
/// card…», «Write now»/«Update now» and «Rewrite» (its notes searched first, without the AI: if nothing changed it says so and nothing is
/// queued; then asked with what it takes; then a run of Store.DocumentProcessing, followed as the extractions), «Archive»/«Reactivate»
/// and the settings. The list is read when the section opens, with «Refresh» and when a run of a card ends; the job line, when the job
/// changes. «Candidates» (5.5b, K9, K12): the subjects that could have a card, read with the list; «Accept…» (the window of «New card…»
/// with its name), «Add to a card…» (5.5c: its notes added to a card that exists) and «Dismiss»
/// (asked first, Cancel by default). Included in the KNote Atlas window (no [KntAuthorize]: anyone reads it).
/// </summary>
public class RepositoryKnowledgeCtrl : CtrlViewEmbeddableBase<IViewKnowledge>
{
    #region Private fields

    // The run after whose end the list was read again (one reading per run).
    private DocumentProcessRun _listedAfterRun;
    private int _version;

    #endregion

    #region Constructor

    public RepositoryKnowledgeCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.Atlas_KnowledgeBase;
        Store.Events.Subscribe<DocumentProcessingProgressChanged>(OnProgressChanged);
        Store.Events.Subscribe<JobChanged>(OnJobChanged);
        Store.Events.Subscribe<EntitySaved<NoteExtendedDto>>(OnNoteSaved);
        Store.Events.Subscribe<EntitySaved<NoteDto>>(OnNoteSaved);
        Store.Events.Subscribe<EntityDeleted<NoteExtendedDto>>(OnNoteDeleted);
        Store.Events.Subscribe<EntityDeleted<NoteDto>>(OnNoteDeleted);
    }

    #endregion

    #region Properties

    public IKntService Service { get; private set; }

    public List<AiProviderRef> Providers { get; private set; } = new();

    // The model chosen; null: the repository's recommended one (resolved when it is used, as in the web).
    public AiProviderRef Provider { get; set; }

    // The knowledge base as it was read (null until then) and its rows; why it could not be read, or null.
    public KnowledgeBaseDto Base { get; private set; }

    public List<KnowledgeSectionRow> Rows { get; private set; } = new();

    public string LoadError { get; private set; }

    public string Summary => Base == null ? "" : KnowledgeSectionRules.Summary(Base.Cards);

    public string JobLine { get; private set; } = "";

    // The settings being edited (a copy of the ones read).
    public KnowledgeSettingsDto Settings { get; private set; }

    // The card selected in the list (the view writes it).
    public KnowledgeCardInfoDto Selected { get; set; }

    // What the last action said (created, «is up to date», why it can't be written…), or null.
    public string Notice { get; private set; }

    // While «Write now», «Update now» or «Rewrite» searches the notes, before it asks.
    public bool IsChecking { get; private set; }

    // The run of the Store this section follows: the card of this repository queued or running or, without any, the last one.
    public DocumentProcessRun CardRun => Service == null ? null : Store.DocumentProcessing.FindCard(Service);

    public DocumentProcessProgressDto Progress => CardRun?.Progress;

    public bool IsRunning => CardRun?.IsRunning == true;

    public string ProgressText => Progress == null ? "" : SummaryTexts.Progress(Progress);

    public bool CanOpenNote => !IsRunning && SummaryTexts.HasNote(Progress);

    public string WriteLabel => KnowledgeSectionRules.WriteLabel(Selected);

    public bool CanNewCard => Service != null && Base != null;

    public bool CanWrite => Service != null && Selected != null && !IsRunning && !IsChecking && Providers.Count > 0;

    public bool CanRewrite => CanWrite && Selected.IsWritten && !Selected.IsArchived;

    public bool CanArchiveOrReactivate => Service != null && Selected != null;

    public bool CanOpenCatalog => Base?.CatalogNoteId != null;

    // «To review» (5.4b): what asks for the attention of who is responsible, read with the list; the item selected (the view writes it).
    public List<KnowledgeReviewItemDto> ReviewItems { get; private set; } = new();

    public KnowledgeReviewItemDto ReviewSelected { get; set; }

    public string ReviewSummary => Base == null ? "" : KnowledgeReviewRules.Summary(ReviewItems);

    public bool CanMarkReviewed => Service != null && KnowledgeReviewRules.CanMarkReviewed(ReviewSelected);

    public bool CanKeepEdited => Service != null && KnowledgeReviewRules.CanRewriteOrKeepEdited(ReviewSelected);

    public bool CanRewriteReviewed => CanKeepEdited && !IsRunning && !IsChecking && Providers.Count > 0;

    public bool CanArchiveOrKeep => Service != null && KnowledgeReviewRules.CanArchiveOrKeep(ReviewSelected);

    public bool CanOpenReviewCard => ReviewSelected != null;

    // The notes the contradiction selected cites, to open them.
    public List<int> ReviewNotes => KnowledgeReviewRules.Notes(ReviewSelected);

    // «Candidates» (5.5b): the ones waiting (null until they are read), and the one selected (the view writes it).
    public KnowledgeCandidatesDto Candidates { get; private set; }

    public KnowledgeCandidateDto CandidateSelected { get; set; }

    public string CandidatesSummary => Base == null ? "" : KnowledgeCandidateSectionRules.Summary(Candidates);

    public bool CanAcceptCandidate => CanNewCard && CandidateSelected != null;

    public bool CanAddCandidateToCard => CanAcceptCandidate;

    public bool CanDismissCandidate => Service != null && CandidateSelected != null;

    public bool CanOpenExtraction => CandidateSelected?.ExtractionNoteId != null;

    // Some of the notes of the candidate selected, to open them.
    public List<AtlasNoteRefDto> CandidateNotes => KnowledgeCandidateSectionRules.Samples(CandidateSelected);

    // The model (the repository's recommended LLM) and its client (replaced by the tests).
    internal Func<IKntService, Task<(AiProviderRef Provider, ResourceDescriberDto Info)>> ChooseModel { get; set; }

    internal Func<AiProviderRef, IChatClient> CreateChatClient { get; set; }

    // The row of the job «Knowledge base» of the repository (replaced by the tests: the engine of the app is not there).
    internal Func<IKntService, Task<JobScheduledDto>> ReadJobRow { get; set; }

    // Opens a note in the note editor (replaced by the tests).
    internal Func<Guid, Task> OpenNote { get; set; }

    #endregion

    #region Controller implementation

    protected override IViewKnowledge CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<RepositoryKnowledgeCtrl, IViewKnowledge>(this);
    }

    #endregion

    #region Public methods

    /// <summary>The knowledge base of the repository of the window (read again each time the section is shown).</summary>
    public async Task LoadAsync(IKntService service)
    {
        if (service != Service)
        {
            Service = service;
            Providers = Store.Settings.Ai.Providers.Where(p => p.IsChat).ToList();
            Provider = null;
            Base = null;
            Rows = new();
            Settings = null;
            Selected = null;
            Notice = null;
            LoadError = null;
            ReviewItems = new();
            ReviewSelected = null;
            Candidates = null;
            CandidateSelected = null;
            JobLine = "";
            View.RefreshView();
        }
        await RefreshAsync();
    }

    /// <summary>The cards, the classes, the catalog and the job line read again, keeping the card selected.</summary>
    public async Task RefreshAsync()
    {
        var service = Service;
        if (service == null)
            return;
        var version = ++_version;
        try
        {
            var read = await OffUiThread.RunAsync(() => service.Knowledge.GetBaseAsync());
            if (service != Service || version != _version)
                return;
            if (read.IsValid)
            {
                Base = read.Entity;
                Rows = KnowledgeSectionRules.Rows(Base.Cards, Base.ProfileClasses);
                Settings ??= Copy(Base.Settings);
                Selected = Base.Cards.FirstOrDefault(c => c.NoteId == Selected?.NoteId);
                LoadError = null;
            }
            else
                LoadError = read.ErrorMessage;
        }
        catch (Exception ex)
        {
            if (service != Service)
                return;
            Store.Logger?.LogWarning(ex, "KNote Atlas: the knowledge base could not be read.");
            LoadError = ex.Message;
        }
        await ReadReviewAsync(service);
        await ReadCandidatesAsync(service);
        await ReadJobLineAsync();
        if (ControllerState != EControllerState.Finalized)
            View.RefreshView();
    }

    /// <summary>«New card…»: asked until it is right or cancelled; the card created is selected.</summary>
    public Task<bool> NewCardAsync() => CanNewCard ? AskCardAsync(null) : Task.FromResult(false);

    /// <summary>«Accept…» of the candidate selected (K12): its card, empty and with the notes it starts from, asked as «New card…».</summary>
    public Task<bool> AcceptCandidateAsync() => CanAcceptCandidate ? AskCardAsync(CandidateSelected) : Task.FromResult(false);

    /// <summary>«Add to a card…» of the candidate selected (5.5c): its notes added to the card chosen, that is selected then; nothing is
    /// written now. The candidate leaves the list.</summary>
    public async Task<bool> AddCandidateToCardAsync()
    {
        if (!CanAddCandidateToCard)
            return false;
        if (KnowledgeAddRules.Cards(Base.Cards).Count == 0)
        {
            View.ShowInfo(KnowledgeAddRules.NoCards);
            return false;
        }
        var candidate = CandidateSelected;
        var service = Service;
        var input = new KnowledgeAddToCardInput(KnowledgeAddRules.From(candidate), candidate.Name, candidate.NoteIds, Base.Cards, OffersVariant: true);
        if (View.AskCardToAdd(input) is not { } choice)
            return false;
        var notes = new KnowledgeAddNotesDto { CardNoteId = choice.CardNoteId, CandidateKey = candidate.Key, ProposeVariant = choice.ProposeVariant };
        var added = await OffUiThread.RunAsync(() => service.Knowledge.AddNotesToCardAsync(notes));
        if (service != Service)
            return false;
        if (!added.IsValid)
        {
            ShowResultError(added);
            // Somebody else may have decided it, or archived the card.
            if (!added.NotAuthorized)
                await RefreshAsync();
            return false;
        }
        await RefreshAsync();
        Selected = Base?.Cards.FirstOrDefault(c => c.NoteId == choice.CardNoteId) ?? Selected;
        Notice = KnowledgeAddRules.Added(added.Entity, choice.ProposeVariant ? candidate.Name : null);
        View.RefreshView();
        return true;
    }

    /// <summary>«Dismiss» of the candidate selected (K12), asked first: it is not proposed again.</summary>
    public async Task<bool> DismissCandidateAsync()
    {
        if (!CanDismissCandidate)
            return false;
        var candidate = CandidateSelected;
        if (!View.Confirm(KnowledgeCandidateSectionRules.DismissQuestion(candidate), KnowledgeCandidateSectionRules.Dismiss, cancelByDefault: true))
            return false;
        var service = Service;
        var left = await OffUiThread.RunAsync(() => service.Knowledge.DismissCandidateAsync(candidate.Key));
        if (service != Service)
            return false;
        if (!left.IsValid)
        {
            ShowResultError(left);
            // Somebody else may have decided it.
            if (!left.NotAuthorized)
                await RefreshAsync();
            return false;
        }
        ShowCandidates(left.Entity);
        Notice = null;
        View.RefreshView();
        return true;
    }

    /// <summary>The extraction the candidate selected was proposed from, in the note editor.</summary>
    public Task OpenExtractionAsync() => CandidateSelected?.ExtractionNoteId is Guid id ? OpenAsync(id) : Task.CompletedTask;

    /// <summary>
    /// «Write now», «Update now» (rewrite false) or «Rewrite» of the card selected (K15, K17): its notes searched first, without the AI
    /// (an error, as «is up to date», is said in the section and nothing is queued); then asked with what it takes; then queued in the
    /// Store. False if it was not queued.
    /// </summary>
    public async Task<bool> WriteAsync(bool rewrite)
    {
        if (!(rewrite ? CanRewrite : CanWrite))
            return false;
        var card = Selected;
        Notice = KnowledgeSectionRules.WriteError(card, rewrite);
        if (Notice != null)
        {
            View.RefreshView();
            return false;
        }
        var provider = await ProviderToUseAsync();
        if (provider == null)
        {
            View.ShowInfo(WinTexts.LongDocumentSummary_ThereIsNoAIProviderOf);
            return false;
        }
        var service = Service;
        var request = KnowledgeSectionRules.WriteRequest(card, rewrite, Provider?.Alias);
        DocumentProcessEstimateDto estimate;
        IsChecking = true;
        View.RefreshView();
        try
        {
            var checkedCard = await AiDocumentProcessor.EstimateAsync(service, provider, request, Store.Logger, CancellationToken.None,
                CreateChatClient ?? (p => AiChatClientFactory.Create(p)));
            if (service != Service || ControllerState == EControllerState.Finalized)
                return false;
            if (checkedCard.NotAuthorized)
            {
                ShowResultError(checkedCard);
                return false;
            }
            if (!checkedCard.IsValid)
            {
                Notice = checkedCard.ErrorMessage;
                return false;
            }
            estimate = checkedCard.Entity;
            if (estimate != null)
                estimate.JobsAhead = Store.Jobs?.AiJobsAhead() ?? 0;
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "KNote Atlas: a card could not be prepared.");
            View.ShowInfo(ex.Message);
            return false;
        }
        finally
        {
            IsChecking = false;
            if (ControllerState != EControllerState.Finalized)
                View.RefreshView();
        }
        var question = KnowledgeSectionRules.WriteQuestion(card, rewrite, estimate, provider.Provider);
        if (!View.Confirm(question, KnowledgeSectionRules.WriteTitle(card, rewrite), cancelByDefault: rewrite) || !CanWrite)
            return false;
        var index = await Service.SemanticSearch.GetIndexStatusAsync();
        var hasIndex = index.IsValid && index.Entity?.Status != EnumSemanticIndexStatus.None;
        var repositoryName = Store.GetServiceRef(Service.IdServiceRef)?.Name;
        var started = Store.DocumentProcessing.Start(Service, repositoryName, provider, request, hasIndex);
        if (!started.IsValid)
        {
            View.ShowInfo(started.ErrorMessage);
            return false;
        }
        Notice = null;
        View.RefreshView();
        return true;
    }

    /// <summary>«Archive» (asked first) or «Reactivate» of the card selected (K19).</summary>
    public async Task<bool> ArchiveOrReactivateAsync()
    {
        if (!CanArchiveOrReactivate)
            return false;
        var card = Selected;
        if (!card.IsArchived && !View.Confirm(KnowledgeSectionRules.ArchiveQuestion(card), KnowledgeSectionRules.ArchiveText, cancelByDefault: false))
            return false;
        var service = Service;
        var changed = await OffUiThread.RunAsync(() => card.IsArchived ? service.Knowledge.ReactivateCardAsync(card.NoteId)
            : service.Knowledge.ArchiveCardAsync(card.NoteId));
        if (!changed.IsValid)
        {
            ShowResultError(changed);
            return false;
        }
        Notice = null;
        await RefreshAsync();
        return true;
    }

    /// <summary>«Mark as reviewed» of the contradiction selected in «To review» (K18): it leaves the list while its notes don't change. Asked
    /// first, with why it was reviewed (optional: a line in «People's notes» of the card).</summary>
    public async Task<bool> MarkReviewedAsync()
    {
        if (!CanMarkReviewed)
            return false;
        var item = ReviewSelected;
        var comment = View.AskReviewComment(item);
        if (comment == null)
            return false;
        var service = Service;
        return await AfterReviewAsync(await OffUiThread.RunAsync(() =>
            service.Knowledge.MarkContradictionReviewedAsync(new KnowledgeContradictionDto { NoteId = item.NoteId, Hash = item.Hash, Comment = comment })));
    }

    /// <summary>«Keep as edited» of the card edited by hand selected in «To review» (K7), asked first.</summary>
    public async Task<bool> KeepEditedAsync()
    {
        if (!CanKeepEdited)
            return false;
        var item = ReviewSelected;
        if (!View.Confirm(KnowledgeReviewRules.KeepEditedQuestion(item), KnowledgeReviewRules.KeepEdited, cancelByDefault: false))
            return false;
        var service = Service;
        return await AfterReviewAsync(await OffUiThread.RunAsync(() => service.Knowledge.KeepEditedCardAsync(item.NoteId)));
    }

    /// <summary>«Keep» of the card proposed to archive selected in «To review» (K19), asked first.</summary>
    public async Task<bool> KeepAsync()
    {
        if (!CanArchiveOrKeep)
            return false;
        var item = ReviewSelected;
        if (!View.Confirm(KnowledgeReviewRules.KeepQuestion(item), KnowledgeReviewRules.Keep, cancelByDefault: false))
            return false;
        var service = Service;
        return await AfterReviewAsync(await OffUiThread.RunAsync(() => service.Knowledge.KeepCardAsync(item.NoteId)));
    }

    /// <summary>«Archive» of the card proposed to archive selected in «To review»: as «Archive» of the list, with its card selected.</summary>
    public Task<bool> ArchiveReviewedAsync() =>
        CanArchiveOrKeep && SelectReviewCard() ? ArchiveOrReactivateAsync() : Task.FromResult(false);

    /// <summary>«Rewrite» of the card edited by hand selected in «To review»: as «Rewrite» of the list, with its card selected.</summary>
    public Task<bool> RewriteReviewedAsync() =>
        CanRewriteReviewed && SelectReviewCard() ? WriteAsync(rewrite: true) : Task.FromResult(false);

    public Task OpenReviewCardAsync() => ReviewSelected == null ? Task.CompletedTask : OpenAsync(ReviewSelected.NoteId);

    /// <summary>A note the contradiction selected cites, or one of the candidate selected (never a note of KNote: GetCitedNoteAsync).</summary>
    public async Task OpenNoteByNumberAsync(int noteNumber)
    {
        if (Service == null)
            return;
        var service = Service;
        var note = await OffUiThread.RunAsync(() => service.Notes.GetCitedNoteAsync(noteNumber));
        if (!note.IsValid)
            View.ShowInfo(note.ErrorMessage);
        else if (note.Entity == null)
            View.ShowInfo(string.Format(WinTexts.RepositoryKnowledge_NoteNotFound, noteNumber));
        else
            await OpenAsync(note.Entity.NoteId);
    }

    /// <summary>The settings saved (K36, ProjectManager): the ones kept, as the Service leaves them.</summary>
    public async Task<bool> SaveSettingsAsync()
    {
        if (Service == null || Settings == null)
            return false;
        var service = Service;
        var settings = Copy(Settings);
        var saved = await OffUiThread.RunAsync(() => service.Knowledge.SaveSettingsAsync(settings));
        if (!saved.IsValid)
        {
            ShowResultError(saved);
            return false;
        }
        Settings = Copy(saved.Entity);
        Notice = WinTexts.RepositoryKnowledge_SettingsSaved;
        View.RefreshView();
        return true;
    }

    /// <summary>Stops the run of a card of this section (the others of the queue go on).</summary>
    public void Cancel()
    {
        if (CardRun is { IsRunning: true } run)
            Store.DocumentProcessing.Cancel(run);
    }

    public Task OpenSelectedAsync() => Selected == null ? Task.CompletedTask : OpenAsync(Selected.NoteId);

    public Task OpenCatalogAsync() => Base?.CatalogNoteId is Guid id ? OpenAsync(id) : Task.CompletedTask;

    public Task OpenRunNoteAsync() => CanOpenNote && Progress?.NoteId is Guid id ? OpenAsync(id) : Task.CompletedTask;

    public override void Dispose()
    {
        Store.Events.Unsubscribe<DocumentProcessingProgressChanged>(OnProgressChanged);
        Store.Events.Unsubscribe<JobChanged>(OnJobChanged);
        Store.Events.Unsubscribe<EntitySaved<NoteExtendedDto>>(OnNoteSaved);
        Store.Events.Unsubscribe<EntitySaved<NoteDto>>(OnNoteSaved);
        Store.Events.Unsubscribe<EntityDeleted<NoteExtendedDto>>(OnNoteDeleted);
        Store.Events.Unsubscribe<EntityDeleted<NoteDto>>(OnNoteDeleted);
        base.Dispose();
    }

    #endregion

    #region Private methods

    // The window of a new card (candidate null) or of one accepted, asked again with what was written until it is right or cancelled; the
    // card created is selected.
    private async Task<bool> AskCardAsync(KnowledgeCandidateDto candidate)
    {
        KnowledgeNewCardInput input = null;
        while (true)
        {
            input = candidate == null ? View.AskNewCard(Base.ProfileClasses, Base.Cards, input)
                : View.AskAcceptCandidate(Base.ProfileClasses, Base.Cards, candidate, input);
            if (input == null)
                return false;
            var service = Service;
            var create = CreateOrAccept(service, candidate, input, out var error);
            if (create == null)
            {
                View.ShowInfo(error);
                continue;
            }
            var created = await OffUiThread.RunAsync(create);
            if (created.NotAuthorized)
            {
                ShowResultError(created);
                return false;
            }
            if (!created.IsValid)
            {
                View.ShowInfo(created.ErrorMessage);
                if (candidate == null)
                    continue;
                // Somebody else may have decided the candidate: asked again only if it is still there.
                await RefreshAsync();
                if (service != Service || Base == null || KnowledgeCandidateSectionRules.Same(Candidates?.Candidates, candidate) == null)
                    return false;
                continue;
            }
            await RefreshAsync();
            Selected = Base?.Cards.FirstOrDefault(c => c.NoteId == created.Entity.NoteId);
            Notice = string.Format(WinTexts.RepositoryKnowledge_CreatedWritesIt, created.Entity.Topic, KnowledgeSectionRules.WriteNow);
            View.RefreshView();
            return true;
        }
    }

    // The command of what was written, or null and why it is not right.
    private Func<Task<Result<NoteDto>>> CreateOrAccept(IKntService service, KnowledgeCandidateDto candidate, KnowledgeNewCardInput input, out string error)
    {
        if (candidate == null)
        {
            var card = KnowledgeSectionRules.NewCard(input.Name, input.CheckedClasses, input.OtherClasses, input.StartNotes, Base.Cards, out error);
            return card == null ? null : () => service.Knowledge.CreateCardAsync(card);
        }
        var accept = KnowledgeCandidateSectionRules.AcceptRequest(candidate, input.Name, input.CheckedClasses, input.OtherClasses, Base.Cards, out error);
        return accept == null ? null : () => service.Knowledge.AcceptCandidateAsync(accept);
    }

    // «Candidates», read with the list; a failure leaves the ones that were there (the cards are still shown).
    private async Task ReadCandidatesAsync(IKntService service)
    {
        if (service == null || service != Service)
            return;
        try
        {
            var read = await OffUiThread.RunAsync(() => service.Knowledge.GetCandidatesAsync());
            if (service == Service && read.IsValid)
                ShowCandidates(read.Entity);
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "KNote Atlas: the candidates of the knowledge base could not be read.");
        }
    }

    private void ShowCandidates(KnowledgeCandidatesDto read)
    {
        Candidates = read;
        CandidateSelected = KnowledgeCandidateSectionRules.Same(read?.Candidates, CandidateSelected);
    }

    // The card of the item selected in «To review», selected in the list (false if it is no longer there).
    private bool SelectReviewCard()
    {
        var card = Base?.Cards.FirstOrDefault(c => c.NoteId == ReviewSelected?.NoteId);
        if (card == null)
            return false;
        Selected = card;
        return true;
    }

    // After an action of «To review»: its error said, or the list and «To review» read again.
    private async Task<bool> AfterReviewAsync(Result<KnowledgeCardInfoDto> done)
    {
        if (!done.IsValid)
        {
            ShowResultError(done);
            return false;
        }
        Notice = null;
        await RefreshAsync();
        return true;
    }

    // «To review», read with the list; a failure only leaves it empty (the cards are still shown).
    private async Task ReadReviewAsync(IKntService service)
    {
        if (service == null || service != Service)
            return;
        try
        {
            var review = await OffUiThread.RunAsync(() => service.Knowledge.GetCardsToReviewAsync());
            if (service != Service)
                return;
            ReviewItems = review.IsValid ? review.Entity ?? new() : new();
            ReviewSelected = KnowledgeReviewRules.Same(ReviewItems, ReviewSelected);
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "KNote Atlas: the cards to review could not be read.");
            ReviewItems = new();
            ReviewSelected = null;
        }
    }

    private static KnowledgeSettingsDto Copy(KnowledgeSettingsDto settings) => settings == null ? new KnowledgeSettingsDto()
        : new KnowledgeSettingsDto { Language = settings.Language, Words = settings.Words, MaxSources = settings.MaxSources };

    private async Task OpenAsync(Guid noteId)
    {
        if (OpenNote != null)
        {
            await OpenNote(noteId);
            return;
        }
        var editor = new NoteEditorCtrl(Store);
        if (await editor.LoadModelById(Service, noteId, false))
            editor.Run();
        else
            editor.Dispose();
    }

    // The model of the card: the one chosen or the repository's recommended one (else the first chat provider).
    private async Task<AiProviderRef> ProviderToUseAsync()
    {
        if (Provider != null)
            return Provider;
        if (Providers.Count == 0)
            return null;
        var (provider, _) = await (ChooseModel ?? Store.GetPhotoDescriberAsync)(Service);
        return provider ?? Providers.FirstOrDefault();
    }

    private async Task ReadJobLineAsync()
    {
        var service = Service;
        try
        {
            var row = await (ReadJobRow ?? JobRowAsync)(service);
            if (service == Service)
                JobLine = KnowledgeSectionRules.JobLine(row);
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "KNote Atlas: the state of the job «Knowledge base» could not be read.");
        }
    }

    // As the tab Scheduled of «Background jobs» (BackgroundJobsCtrl): the settings and states of the repository and the engine of the app.
    private async Task<JobScheduledDto> JobRowAsync(IKntService service)
    {
        var engine = Store.Jobs?.Engine;
        if (service == null || engine == null)
            return null;
        var settings = await OffUiThread.RunAsync(() => service.Jobs.GetSettingsAsync());
        var states = await OffUiThread.RunAsync(() => service.Jobs.GetStatesAsync());
        if (!settings.IsValid || !states.IsValid)
            return null;
        var repositoryId = service.RepositoryRef?.RepositoryId ?? Guid.Empty;
        return KnowledgeSectionRules.JobRow(JobScheduledRules.Rows(repositoryId, engine.PeriodicKinds(), settings.Entity, states.Entity,
            engine.Snapshot(), engine.Holder, DateTime.UtcNow));
    }

    // The progress of the card of this section; when it ends, the list is read again (once per run).
    private void OnProgressChanged(DocumentProcessingProgressChanged change)
    {
        if (Service == null || ControllerState == EControllerState.Finalized || change.Run != CardRun)
            return;
        View.RefreshView();
        if (change.Run.Progress?.IsFinished == true && change.Run != _listedAfterRun)
        {
            _listedAfterRun = change.Run;
            _ = RefreshAsync();
        }
    }

    // The job «Knowledge base» of this repository changed: its line (and the cards it wrote) read again.
    private async void OnJobChanged(JobChanged message)
    {
        var job = message.Job;
        if (job?.Kind != JobKinds.KnowledgeMaintenance || Service == null || ControllerState == EControllerState.Finalized
            || job.RepositoryId != Service.RepositoryRef?.RepositoryId)
            return;
        if (job.State is EnumJobState.Running)
        {
            await ReadJobLineAsync();
            View.RefreshView();
        }
        else
            await RefreshAsync();
    }

    // A card saved or deleted in an editor (its classes, its name, archived or edited by hand): the list read again. The events don't
    // say the repository: the note is looked for among the cards of this section.
    private void OnNoteSaved(EntitySaved<NoteExtendedDto> e) => OnNoteChanged(e.Entity?.NoteId);

    private void OnNoteSaved(EntitySaved<NoteDto> e) => OnNoteChanged(e.Entity?.NoteId);

    private void OnNoteDeleted(EntityDeleted<NoteExtendedDto> e) => OnNoteChanged(e.Entity?.NoteId);

    private void OnNoteDeleted(EntityDeleted<NoteDto> e) => OnNoteChanged(e.Entity?.NoteId);

    private void OnNoteChanged(Guid? noteId)
    {
        if (noteId == null || Service == null || ControllerState == EControllerState.Finalized || Base?.Cards.Any(c => c.NoteId == noteId) != true)
            return;
        _ = RefreshAsync();
    }

    #endregion
}
