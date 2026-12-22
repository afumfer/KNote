using KNote.Ai;
using KNote.ClientWin.Core;
using KNote.ClientWin.Views;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.ServicesCommands;
using KntScript;
using Microsoft.Extensions.AI;
using System.Text;
using System.Text.Json;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

// Built on Microsoft.Extensions.AI's IChatClient abstraction (provider-agnostic: OpenAI, Anthropic,
// Ollama - see KNote.Ai's AiChatClientFactory). Replaces the retired KntChatGPTCtrl (OpenAI-only, built
// directly on the OpenAI.Chat SDK).
[KntAuthorize(EnumRoles.Staff, AuthorizationScope.Application)]
public class KNoteAIAssistantCtrl : CtrlBase
{
    #region Private fields

    private IChatClient _chatClient;
    private KNoteAiTools _tools;
    // The kinds of action not to ask about again in this conversation.
    private readonly HashSet<string> _autoApprovedKinds = new();

    private readonly List<PendingAttachment> _pendingAttachments = new();
    private IReadOnlyList<AiChatAttachmentDto> _turnAttachments = Array.Empty<AiChatAttachmentDto>();
    private readonly Dictionary<Guid, string> _previews = new();
    private string _activity;

    #endregion

    #region Properties

    private List<ChatMessage> _chatMessages = new List<ChatMessage>();
    public List<ChatMessage> ChatMessages
    {
        get { return _chatMessages; }
    }

    private StringBuilder _chatTextMessages = new StringBuilder();
    public StringBuilder ChatTextMessages
    {
        get { return _chatTextMessages; }
    }

    // The same conversation turn by turn (kept in step with ChatMessages/ChatTextMessages), in the form shared
    // with the Web assistant and the sessions: what is sent with the next prompt, what is saved, and what the
    // views that show each question and answer on its own paint (all with CurrentProviderRef).
    private readonly List<AiChatTurnDto> _chatTurns = new List<AiChatTurnDto>();
    public IReadOnlyList<AiChatTurnDto> ChatTurns
    {
        get { return _chatTurns; }
    }

    // The answer received so far by the running StreamCompletionAsync (or by the last one, until the next
    // starts), so a view can repaint it while it streams in.
    // What has arrived of the reasoning of the running turn.
    private readonly StringBuilder _streamingReasoning = new StringBuilder();
    // The answer being written, to stop it (StopAnswer); null when there is none.
    private CancellationTokenSource _answerCancellation;
    public string StreamingReasoning => _streamingReasoning.ToString();

    private readonly StringBuilder _streamingResult = new StringBuilder();
    public string StreamingResult
    {
        get { return _streamingResult.ToString(); }
    }

    // Former, misspelled name: scripts saved in users' notes may still use it.
    [Obsolete("Misspelled name kept only so existing scripts keep working; use ChatTextMessages.")]
    public StringBuilder ChatTextMessasges => ChatTextMessages;

    private string _prompt = "";
    public string Prompt
    {
        get { return _prompt; }
    }

    private string _result = "";
    public string Result
    {
        get { return _result; }
    }

    private int _totalTokens = 0;
    public int TotalTokens
    {
        get { return _totalTokens; }
    }

    private TimeSpan _totalProcessingTime = TimeSpan.Zero;
    public TimeSpan TotalProcessingTime
    {
        get { return _totalProcessingTime; }
    }

    public bool AutoCloseCtrlOnViewExit { get; set; } = false;

    // Whether each answer saves the conversation as an AI session of the user (IKntService.AiSessions, in
    // ServiceRef - the repository the tools work on), which can be resumed later here or in the Web assistant.
    // On when the assistant is opened from the menu (ShowAIAssistantView(..., persistSession: true)); a script
    // driving the ctrl doesn't create sessions unless it turns this on.
    public bool PersistSession { get; set; } = false;

    // The session being held: NoteId is Guid.Empty until its first answer is saved.
    private AiChatSessionDto _session = new();
    public Guid SessionNoteId => _session.NoteId;
    public string SessionTopic => _session.Topic;

    // The last save of the session failed: it is saved again before leaving it.
    public bool SessionPendingSave { get; private set; }

    public string Tag { get; set; } = "KNoteAIAssistantCtrl v0.1";

    // The repository the assistant works in: its tools search its notes, create_task saves there and the sessions are
    // kept there. Chosen in the view (SetRepository) among Repositories; the assistant opened from the menu starts in
    // the last one chosen (State.Session.LastAiRepositoryId), a script in the active folder's repository.
    public ServiceRef ServiceRef { get; private set; }

    // The linked repositories the assistant can work in: those where the user's role allows the AI sessions (Staff).
    public List<ServiceRef> Repositories =>
        Store.GetAllServiceRef().Where(s => Store.Security.IsAuthorized(typeof(KntAiSessionsSaveAsyncCommand), s.Service)).ToList();

    // The instructions of the conversation (KNote Atlas, D6): KNote's default one, or the System of a @Prompt of the
    // catalog or the one a script gives, which replace the task's instructions (layer 2) and nothing else: the fixed
    // rules, the profile and the glossary of the repository always go (AiAssistantContext).
    public string RootSystemChat { get; set; }

    // The system message of the last turn, put together (or of the next one, GetSystemPromptAsync).
    public AiComposedPromptDto LastSystemPrompt { get; private set; }

    private string InstructionsOverride =>
        string.IsNullOrWhiteSpace(RootSystemChat) || RootSystemChat == KntConst.DefaultRootSystemChat ? null : RootSystemChat;

    // Default response mode the view should preselect (Get Stream / Get Completion radios) when
    // it's shown - Stream matches the pre-existing manual-use default (KNoteManagement menu). A
    // caller that drives the ctrl itself before ever showing the view (e.g. the "ln" script engine,
    // which always calls GetCompletionAsync) sets this to Completion first so the view reflects how
    // the already-obtained result was actually produced, without changing the default for normal use.
    public EAiResponseMode ResponseMode { get; set; } = EAiResponseMode.Stream;

    // Whether the view shows the conversation as its Markdown source instead of as a chat (the default).
    // Remembered in KNoteState.config (State.Session.AiAssistantMarkdownView), like the last provider.
    public bool MarkdownResultView
    {
        get { return Store.State.Session.AiAssistantMarkdownView; }
        set
        {
            if (Store.State.Session.AiAssistantMarkdownView == value)
                return;

            Store.State.Session.AiAssistantMarkdownView = value;
            SaveState();
        }
    }

    // Whether the view shows the usage of each answer (tokens, processing time) below it. Remembered in
    // KNoteState.config (State.Session.AiAssistantShowModelInfo).
    public bool ShowModelInfo
    {
        get { return Store.State.Session.AiAssistantShowModelInfo; }
        set
        {
            if (Store.State.Session.AiAssistantShowModelInfo == value)
                return;

            Store.State.Session.AiAssistantShowModelInfo = value;
            SaveState();
        }
    }

    // KNoteAIAssistant plan (Phase 3): the configured provider/model collection and the one
    // currently active. AiProviderRefs is exposed live from the settings so the view's picker
    // always reflects whatever is currently in KNoteData.config (Phase 4 will add a maintenance
    // UI for it; for now entries are added by hand to the config file). Only the chat models: the embeddings
    // providers are KNote Atlas' (AiProviderRef.Kind).
    public List<AiProviderRef> AiProviderRefs => Store.Settings.Ai.Providers.Where(p => p.IsChat).ToList();

    private AiProviderRef _currentProviderRef;
    public AiProviderRef CurrentProviderRef => _currentProviderRef;

    // "Search the Internet" (KNote Atlas, chapter 23): off in each conversation until the user turns it on, and only with a
    // provider that can (OpenAI, Anthropic, or Ollama with its web search key).
    public bool SupportsWebSearch => _currentProviderRef?.SupportsWebSearch == true;

    private bool _webSearch;
    public bool WebSearch
    {
        get => _webSearch && SupportsWebSearch;
        set => _webSearch = value;
    }

    #endregion

    #region Constructor

    public KNoteAIAssistantCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.AIAssistant_KNoteAIAssistantController;
        ServiceRef = store.GetActiveOrDefaultServiceRef();
        RootSystemChat = KntConst.DefaultRootSystemChat;
        SessionsFilter = new ConversationFilter(FindSessionsAsync);
    }

    #endregion

    #region Events

    public event EventHandler<ControllerEventArgs<string>> StreamToken;

    // What the model is doing in the running turn, as the web shows it: "Thinking…" or "Using search_notes", until it
    // writes (null).
    public event EventHandler<ControllerEventArgs<string>> ActivityChanged;

    #endregion

    #region Protected methods

    protected override Result<EControllerResult> OnInitialized()
    {
        try
        {
            // Not an error of the assistant: says only what to do.
            if (AiProviderRefs.Count == 0)
            {
                var res = new Result<EControllerResult>(EControllerResult.Error);
                res.AddErrorMessage(WinTexts.AIAssistant_NoAIProvidersAreConfiguredYet);
                AIAssistantView.ShowInfo(WinTexts.AIAssistant_NoAIProvidersAreConfiguredYet);
                return res;
            }

            // The provider the user picked last (State.Session.LastAiProviderAlias), else the first one.
            ApplyProvider(GetPreferredProvider());

            return new Result<EControllerResult>(EControllerResult.Executed);
        }
        catch (Exception ex)
        {
            var res = new Result<EControllerResult>(EControllerResult.Error);
            var resMessage = string.Format(WinTexts.AIAssistant_OnInitializedKNoteAIAssistantControllerError, ex.Message);
            res.AddErrorMessage(resMessage);
            AIAssistantView.ShowInfo(resMessage);
            return res;
        }
    }

    #endregion

    #region Views

    IViewBase _aiAssistantView;

    protected IViewBase AIAssistantView
    {
        get
        {
            if (_aiAssistantView == null)
                _aiAssistantView = Store.FactoryViews.Registry.Resolve<KNoteAIAssistantCtrl, IViewBase>(this);
            return _aiAssistantView;
        }
    }

    public void ShowAIAssistantView(bool autoCloseCtrlOnViewExit, bool persistSession)
    {
        // Refused by Run() (CheckPreconditions): already finalized, nothing to show.
        if (!PreconditionsMet)
            return;

        AutoCloseCtrlOnViewExit = autoCloseCtrlOnViewExit;
        PersistSession = persistSession;
        // Its sessions are in the repository chosen last: the same place each time, whatever folder is active.
        if (persistSession && GetPreferredRepository() is { } preferred && preferred != ServiceRef)
            ApplyRepository(preferred);
        AIAssistantView.ShowView();
    }

    // For use in KntScript
    public void ShowAIAssistantView()
    {
        if (!PreconditionsMet)
            return;

        if(ControllerState == EControllerState.Started)
        {
            AIAssistantView.ShowView();
        }
        else
        {
            AIAssistantView.ShowInfo(WinTexts.AIAssistant_KNoteAIAssistantControllerIsNoStarted);
        }
    }

    #endregion

    #region Public Methods

    // Switching provider mid-session invalidates the in-flight conversation (a different
    // provider/model can't continue the same message history), so this always resets it.
    // The view is responsible for confirming with the user first if there is one in progress.
    // The choice is remembered in KNoteState.config (State.Session.LastAiProviderAlias) so the next session
    // - of this assistant or of any other component built on it, like KntServerCOMCtrl - starts with it.
    public void SetProvider(AiProviderRef providerRef)
    {
        ApplyProvider(providerRef);
        SaveLastProviderAlias(providerRef.Alias);
    }

    // The provider to start with: the last one chosen by the user if it still exists, else the first
    // configured one, else null (no providers configured).
    public AiProviderRef GetPreferredProvider()
    {
        var lastAlias = Store.State.Session.LastAiProviderAlias;
        var preferred = string.IsNullOrEmpty(lastAlias) ? null :
            AiProviderRefs.FirstOrDefault(p => string.Equals(p.Alias, lastAlias, StringComparison.OrdinalIgnoreCase));

        return preferred ?? AiProviderRefs.FirstOrDefault();
    }

    private void ApplyProvider(AiProviderRef providerRef)
    {
        if (providerRef is null)
            throw new ArgumentNullException(nameof(providerRef));

        _currentProviderRef = providerRef;
        _tools = new KNoteAiTools(ServiceRef.Service, new KNoteAiToolsHost(Store, ServiceRef));
        _chatClient = AiChatClientFactory.Create(providerRef, _tools.GetTools());
        RestartAIAssistant();
    }

    // Another repository: its sessions and its notes, so a new conversation (as with another provider). The view
    // confirms it with the user and leaves the current conversation first (LeaveSessionAsync). Remembered in
    // KNoteState.config (State.Session.LastAiRepositoryId) for the next time the assistant is opened.
    public void SetRepository(ServiceRef repository)
    {
        ApplyRepository(repository);

        var repositoryId = repository.RepositoryId == Guid.Empty ? (Guid?)null : repository.RepositoryId;
        if (Store.State.Session.LastAiRepositoryId != repositoryId)
        {
            Store.State.Session.LastAiRepositoryId = repositoryId;
            SaveState();
        }
    }

    // The repository to start with: the last one chosen if it is still linked (and allowed), else the current one.
    public ServiceRef GetPreferredRepository()
    {
        var lastId = Store.State.Session.LastAiRepositoryId;
        var preferred = lastId == null ? null : Repositories.FirstOrDefault(s => s.RepositoryId == lastId);
        return preferred ?? ServiceRef;
    }

    // Internal for the tests (SetRepository also saves the user's real configuration files).
    internal void ApplyRepository(ServiceRef repository)
    {
        ServiceRef = repository ?? throw new ArgumentNullException(nameof(repository));
        RootSystemChat = KntConst.DefaultRootSystemChat;
        if (_currentProviderRef != null)
            ApplyProvider(_currentProviderRef);
        else
            RestartAIAssistant();
    }

    private void SaveLastProviderAlias(string alias)
    {
        if (Store.State.Session.LastAiProviderAlias == alias)
            return;

        Store.State.Session.LastAiProviderAlias = alias;
        SaveState();
    }

    // Also used by the view to remember its window bounds and panel sizes.
    public void SaveState()
    {
        try
        {
            Store.SaveConfig();
        }
        catch (Exception)
        {
            // Remembering a choice is a convenience: failing to write the config file must not
            // undo a provider switch (or a view change) that already succeeded.
        }
    }

    // Test seam (ClientWin.Tests): sets the chat client directly, bypassing KNote.Ai's AiChatClientFactory, so
    // unit tests can exercise GetCompletionAsync/StreamCompletionAsync/RestartAIAssistant against a
    // fake IChatClient with no real network call or API key.
    internal void SetChatClientForTesting(IChatClient chatClient, AiProviderRef providerRef = null)
    {
        _chatClient = chatClient;
        _tools = null;
        _currentProviderRef = providerRef;
    }

    // Test seam (ClientWin.Tests): a turn of the conversation, as if it had been answered.
    internal void AddTurnForTesting(AiChatTurnDto turn) => AddTurn(turn);

    public void RestartAIAssistant()
    {
        _autoApprovedKinds.Clear();
        _webSearch = false;
        _pendingAttachments.Clear();
        _turnAttachments = Array.Empty<AiChatAttachmentDto>();
        _previews.Clear();
        _prompt = "";
        _result = "";

        _chatMessages.Clear();
        _chatMessages.Add(new ChatMessage(ChatRole.System, RootSystemChat));

        _chatTextMessages.Clear();
        _chatTurns.Clear();
        _streamingResult.Clear();
        _totalTokens = 0;
        _totalProcessingTime = TimeSpan.Zero;

        _session = new AiChatSessionDto();
        SessionPendingSave = false;
    }

    // automatic: the turn the app sends after a card, not a question of the user.
    public async Task GetCompletionAsync(string prompt, bool automatic = false)
    {
        // Streamed and put together (RunTurnAsync) rather than one GetResponseAsync call: the answer then comes
        // in as it is written, so a long one can't run into the HTTP timeout of a single response (10 minutes in
        // the Anthropic SDK). It is still shown all at once.
        var turn = await RunTurnAsync(prompt, null);
        turn.Answer = turn.Answer.Replace("\n", "\r\n");
        turn.Automatic = automatic;
        AddTurn(turn);

        _chatTextMessages.Append($"\r\n");
        _chatTextMessages.Append(WinTexts.AIAssistant_User);
        _chatTextMessages.Append($"{prompt}\r\n");
        _chatTextMessages.Append($"\r\n");
        _chatTextMessages.Append(WinTexts.AIAssistant_Assistant);
        _chatTextMessages.Append(_result);
        _chatTextMessages.Append($"\r\n\r\n\r\n");
        _chatTextMessages.Append(string.Format(WinTexts.AIAssistant_TokensTokens, turn.InputTokens ?? 0));
        _chatTextMessages.Append(string.Format(WinTexts.AIAssistant_TokensTokens, turn.OutputTokens ?? 0));
        _chatTextMessages.Append(string.Format(WinTexts.AIAssistant_TokensTokens, turn.TotalTokens));
        _chatTextMessages.Append(string.Format(WinTexts.AIAssistant_ProcessingTime, turn.ProcessingTime));
        _chatTextMessages.Append($"\r\n");
        _chatTextMessages.Append($"\r\n");

        await SaveAnsweredTurnAsync();
    }

    // --------------------------------------------------------------------------
    // Warning: this method can cause a deadlock in single-threaded environments
    // (for example, Windows Forms or WPF applications) or ASP.NET applications.
    // It is recommended to use the asynchronous version of this method.
    // Use only in KntScript
    public void GetCompletion(string prompt)
    {
        Task.Run(() => GetCompletionAsync(prompt)).Wait();
    }
    // --------------------------------------------------------------------------

    public async Task StreamCompletionAsync(string prompt, bool automatic = false)
    {
        // Cleared before the first await, so a view repainting StreamingResult never shows the previous answer.
        StringBuilder resAssistant = _streamingResult;
        resAssistant.Clear();

        var intro = string.Format(WinTexts.AIAssistant_UserAssistant, prompt);
        _chatTextMessages.Append(intro);
        StreamToken?.Invoke(this, new ControllerEventArgs<string>(intro));

        AiChatTurnDto turn;
        try
        {
            turn = await RunTurnAsync(prompt, text =>
            {
                var res = text.Replace("\n", "\r\n");
                resAssistant.Append(res);
                StreamToken?.Invoke(this, new ControllerEventArgs<string>(res));
            });
        }
        catch
        {
            // Roll back the transcript's dangling intro, so a retry doesn't pile up orphaned turns. Whatever
            // partial text already reached the view via StreamToken is left as-is; the turn itself (resent to the
            // provider, and persisted) is only added once answered.
            _chatTextMessages.Length -= intro.Length;
            throw;
        }

        turn.Answer = resAssistant.ToString();
        turn.Automatic = automatic;
        AddTurn(turn);
        _chatTextMessages.Append(resAssistant.ToString());
        _chatTextMessages.Append($"\r\n\r\n");

        StreamToken?.Invoke(this, new ControllerEventArgs<string>($"\r\n\r\n"));

        await SaveAnsweredTurnAsync();
    }

    // One turn, the same as the Web assistant (KNote.Ai's AiChatTurnStreamer): the system prompt and the turns so
    // far are sent with the prompt, and the answer comes back piece by piece (onText) and then whole, with its
    // usage. Nothing is added to the conversation here: an unanswered prompt (the provider failed) leaves no
    // orphaned user message behind to be resent with the next one.
    // What the last answer proposes, waiting for the user.
    public IReadOnlyList<AiActionDto> PendingActions =>
        _chatTurns.LastOrDefault()?.Actions.Where(a => a.Status == EnumAiActionStatus.Proposed).ToList() ?? new List<AiActionDto>();

    // A new message without answering the card rejects what it proposed. True if there was something.
    public bool RejectPendingActions() => AiActionRules.RejectPending(_chatTurns);

    // The card: what is not accepted is rejected, the rest is run with the permissions of the user. True if anything was
    // accepted: the view then lets the assistant go on (D3).
    public async Task<bool> AnswerActionsAsync(IReadOnlyCollection<Guid> accepted, bool dontAskAgain)
    {
        var proposed = PendingActions;
        var toRun = proposed.Where(a => accepted.Contains(a.ActionId)).ToList();
        foreach (var action in proposed.Except(toRun))
            action.Status = EnumAiActionStatus.Rejected;

        if (toRun.Count > 0)
        {
            var tools = _tools ?? new KNoteAiTools(ServiceRef.Service, new KNoteAiToolsHost(Store, ServiceRef));
            await tools.ExecuteActionsAsync(toRun);
            if (dontAskAgain)
                _autoApprovedKinds.UnionWith(AiActionRules.ApprovedKinds(toRun));
        }

        await SaveAnsweredTurnAsync();
        return toRun.Count > 0;
    }

    private void SetActivity(string activity)
    {
        if (_activity == activity)
            return;
        _activity = activity;
        ActivityChanged?.Invoke(this, new ControllerEventArgs<string>(activity));
    }

    // Stops the answer being written, as the Web's Stop button: the turn ends with an OperationCanceledException and nothing
    // is added to the conversation, so the question (and its files) can be sent again.
    public void StopAnswer() => _answerCancellation?.Cancel();

    public bool AnswerRunning => _answerCancellation != null;

    private async Task<AiChatTurnDto> RunTurnAsync(string prompt, Action<string> onText)
    {
        using var cancellation = new CancellationTokenSource();
        _answerCancellation = cancellation;
        try
        {
            return await RunTurnAsync(prompt, onText, cancellation.Token);
        }
        catch (Exception ex) when (cancellation.IsCancellationRequested && ex is not OperationCanceledException)
        {
            // A provider's SDK may wrap the cancellation in its own exception: stopped is stopped.
            throw new OperationCanceledException("The answer was stopped.", ex, cancellation.Token);
        }
        finally
        {
            _answerCancellation = null;
        }
    }

    private async Task<AiChatTurnDto> RunTurnAsync(string prompt, Action<string> onText, CancellationToken cancellationToken)
    {
        _streamingReasoning.Clear();
        RejectPendingActions();
        var history = _chatTurns.ToList();
        AiChatTurnDto completed = null;

        LastSystemPrompt = await AiAssistantContext.ComposeAsync(ServiceRef?.Service, InstructionsOverride, history, prompt);
        var attachments = _turnAttachments.Count > 0
            ? await AiTurnAttachments.LoadAsync(ServiceRef.Service, _currentProviderRef, _session.NoteId, _turnAttachments)
            : null;

        // The tools are the repository's of this moment: an index or a glossary can appear during a conversation.
        if (_tools != null)
        {
            _tools.BeginTurn(history, _autoApprovedKinds, _session.NoteId, _turnAttachments);
            _tools.ModelSeesImages = await AiModelCapabilities.SupportsImagesAsync(_currentProviderRef);
        }
        var tools = _tools != null ? await _tools.GetToolsAsync() : null;
        var webSearch = WebSearch;
        if (webSearch)
            tools = (tools ?? []).Concat(AiWebSearch.ToolsFor(_currentProviderRef)).ToList();
        var systemPrompt = AiWebSearch.SystemPrompt(LastSystemPrompt.Text, _currentProviderRef, webSearch);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await foreach (var e in AiChatTurnStreamer.StreamAsync(_chatClient, systemPrompt, history, prompt, tools, attachments, _tools?.TurnImages,
                cancellationToken))
            {
                if (e.Type == AiChatStreamEventTypes.Delta)
                {
                    SetActivity(null);
                    onText?.Invoke(e.Text);
                }
                else if (e.Type == AiChatStreamEventTypes.Reasoning)
                {
                    _streamingReasoning.Append(e.Text);
                    SetActivity(AiChatTurnDto.ThinkingText);
                }
                else if (e.Type == AiChatStreamEventTypes.Tool)
                    SetActivity(AiChatTurnDto.ToolActivityText(e.Text));
                else if (e.Type == AiChatStreamEventTypes.Completed)
                    completed = e.Turn;
            }
        }
        finally
        {
            SetActivity(null);
        }

        if (completed != null && _tools != null)
            completed.Actions = _tools.TurnActions;

        // Answered: if it failed, the message goes back to the box with its files, to send it again.
        if (completed != null)
        {
            _pendingAttachments.Clear();
            _turnAttachments = Array.Empty<AiChatAttachmentDto>();
        }

        return completed ?? throw new InvalidOperationException("The AI provider ended the answer unexpectedly.");
    }

    #region Attachments

    // A file of the message being written. Saved: already in the note of the session, if the message has to be sent again.
    public sealed class PendingAttachment
    {
        public string FileName { get; init; }
        public string ContentType { get; init; }
        public byte[] Content { get; init; }
        public AiChatAttachmentDto Saved { get; set; }
    }

    public IReadOnlyList<PendingAttachment> PendingAttachments => _pendingAttachments;

    // The files of the message being sent, for the view.
    public IReadOnlyList<AiChatAttachmentDto> TurnAttachments => _turnAttachments;

    // A conversation that is not saved (a script) has no note to keep them in.
    public bool CanAttach => PersistSession;

    // A paid provider: the images leave the computer, and KNote says so.
    public string ImagesSentTo => _pendingAttachments.Any(a => AiAttachmentRules.IsImage(a.ContentType)) && _currentProviderRef?.Provider != EnumAiProvider.Ollama
        ? _currentProviderRef?.Provider
        : null;

    // Null, or why it can't be attached.
    public string AddAttachment(string fileName, byte[] content)
    {
        if (_pendingAttachments.Count >= AiAttachmentRules.MaxPerMessage)
            return string.Format(WinTexts.AIAssistant_AMessageCanHaveFilesAt, AiAttachmentRules.MaxPerMessage);

        var error = AiAttachmentRules.SizeError(fileName, content.LongLength);
        if (error != null)
            return error;

        _pendingAttachments.Add(new PendingAttachment { FileName = fileName, ContentType = AiAttachmentRules.ContentTypeOf(fileName), Content = content });
        return null;
    }

    public void RemoveAttachment(PendingAttachment attachment) => _pendingAttachments.Remove(attachment);

    public Task<bool> SupportsImagesAsync() => AiModelCapabilities.SupportsImagesAsync(_currentProviderRef);

    // The files go to the note of the session first: from there they reach the model and the conversation. False if one could
    // not be saved: nothing is sent, and they are kept.
    public async Task<bool> SaveAttachmentsAsync(string prompt)
    {
        foreach (var file in _pendingAttachments.Where(a => a.Saved == null))
        {
            var res = await ServiceRef.Service.AiSessions.AddAttachmentAsync(new AiChatAttachmentUploadDto
            {
                SessionNoteId = _session.NoteId,
                Provider = _currentProviderRef?.Provider,
                Model = _currentProviderRef?.Model,
                Topic = prompt,
                FileName = file.FileName,
                ContentType = file.ContentType,
                ContentBase64 = Convert.ToBase64String(file.Content)
            });
            if (!res.IsValid)
            {
                AIAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_CouldNotBeAttached, file.FileName, res.ErrorMessage));
                return false;
            }

            file.Saved = res.Entity;
            _session.NoteId = res.Entity.SessionNoteId;
            await AddPreviewAsync(res.Entity.ResourceId, file.ContentType, file.Content);
        }

        _turnAttachments = _pendingAttachments.Select(a => a.Saved).ToList();
        return true;
    }

    // The image of a message as a data: url, or null: it is left as its name.
    public string PreviewOf(Guid resourceId) => _previews.GetValueOrDefault(resourceId);

    private async Task AddPreviewAsync(Guid resourceId, string contentType, byte[] content)
    {
        if (!AiAttachmentRules.IsImage(contentType))
            return;

        var preview = await Task.Run(() => AiImageReducer.Preview(content, contentType));
        if (preview != null)
            _previews[resourceId] = preview.DataUrl;
    }

    private async Task LoadPreviewsAsync(Guid sessionNoteId, IEnumerable<AiChatTurnDto> turns)
    {
        foreach (var attachment in turns.SelectMany(t => t.Attachments).Where(a => a.IsImage))
        {
            var file = await ServiceRef.Service.AiSessions.GetAttachmentAsync(sessionNoteId, attachment.ResourceId);
            if (file.IsValid)
                await AddPreviewAsync(attachment.ResourceId, file.Entity.ContentType, Convert.FromBase64String(file.Entity.ContentBase64));
        }
    }

    #endregion

    // An answered turn joins the conversation: the messages kept for scripts (ChatMessages), the turns of the
    // views and of the session, and the totals.
    private void AddTurn(AiChatTurnDto turn)
    {
        _chatMessages.Add(new ChatMessage(ChatRole.User, turn.Prompt));
        _chatMessages.Add(new ChatMessage(ChatRole.Assistant, turn.Answer));
        _chatTurns.Add(turn);

        _prompt = turn.Prompt;
        _result = turn.Answer;
        _totalTokens += (int)turn.TotalTokens;
        _totalProcessingTime += turn.ProcessingTime;
    }

    #region Sessions

    // The user's sessions in ServiceRef, most recently modified first, read by GetSessionsAsync.
    public List<AiChatSessionInfoDto> Sessions { get; private set; } = new();

    // The filter of the sessions list, and the ones it lets through. The session in the chat stays open without being in them.
    public ConversationFilter SessionsFilter { get; }

    public List<AiChatSessionInfoDto> ShownSessions => SessionsFilter.Apply(Sessions);

    // Reads the sessions again (none when they can't be read), with the filter there was.
    public async Task<List<AiChatSessionInfoDto>> GetSessionsAsync()
    {
        var sessions = await ReadSessionsAsync();
        var isNew = IsCurrent(sessions) && !IsCurrent(Sessions);
        Sessions = sessions;

        // A conversation just saved for the first time has to be seen, whatever was being looked for.
        if (isNew)
            SessionsFilter.Clear();
        else
            _ = SessionsFilter.RefreshAsync();
        return sessions;

        bool IsCurrent(List<AiChatSessionInfoDto> list) => list.Any(s => s.NoteId == _session.NoteId);
    }

    // In another thread: Sqlite works synchronously, and reading many conversations would stop the window.
    private Task<Result<List<Guid>>> FindSessionsAsync(string text)
    {
        var service = ServiceRef.Service;
        return Task.Run(() => service.AiSessions.FindAsync(text));
    }

    private async Task<List<AiChatSessionInfoDto>> ReadSessionsAsync()
    {
        try
        {
            var res = await ServiceRef.Service.AiSessions.GetUserSessionsAsync();
            if (res.IsValid)
                return res.Entity ?? new List<AiChatSessionInfoDto>();
            AIAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_TheAISessionsCouldNotBe, res.ErrorMessage));
        }
        catch (Exception ex)
        {
            AIAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_TheAISessionsCouldNotBe, ex.Message));
        }
        return new List<AiChatSessionInfoDto>();
    }

    // Saves the session if it has something unsaved (SessionPendingSave). False if that failed.
    public async Task<bool> SaveSessionAsync()
    {
        if (!SessionPendingSave || _chatTurns.Count == 0)
            return true;

        try
        {
            // The session is held with the provider of its last answer (see AiProviderSelection).
            _session.Provider = _currentProviderRef?.Provider;
            _session.Model = _currentProviderRef?.Model;
            _session.Turns = _chatTurns.ToList();

            var res = await ServiceRef.Service.AiSessions.SaveAsync(_session);
            if (res.IsValid)
            {
                _session.NoteId = res.Entity.NoteId;
                _session.NoteNumber = res.Entity.NoteNumber;
                _session.Topic = res.Entity.Topic;
                _session.CreationDateTime = res.Entity.CreationDateTime;
                _session.ModificationDateTime = res.Entity.ModificationDateTime;
                SessionPendingSave = false;
                return true;
            }
            AIAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_TheAISessionCouldNotBe, res.ErrorMessage));
        }
        catch (Exception ex)
        {
            AIAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_TheAISessionCouldNotBe, ex.Message));
        }
        return false;
    }

    // Before leaving the conversation (a new one, another session, another provider): saved if it has something
    // unsaved; when that fails, the user decides whether to discard it. False to stay in it.
    public async Task<bool> LeaveSessionAsync()
    {
        if (!PersistSession || await SaveSessionAsync())
            return true;

        return AIAssistantView.ShowInfo(WinTexts.AIAssistant_TheConversationCouldNotBeSaved,
            "KNote", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
    }

    // Starts a new conversation, with the default system prompt. False if the current one is kept.
    public async Task<bool> NewSessionAsync()
    {
        if (!await LeaveSessionAsync())
            return false;

        RootSystemChat = KntConst.DefaultRootSystemChat;
        RestartAIAssistant();
        return true;
    }

    // Resumes a saved session, with its provider and model or, when they are no longer configured, with the
    // preferred one. False if it couldn't be opened (or the current conversation is kept).
    public async Task<bool> OpenSessionAsync(Guid noteId)
    {
        if (noteId == _session.NoteId || !await LeaveSessionAsync())
            return false;

        _autoApprovedKinds.Clear();
        _webSearch = false;

        Result<AiChatSessionDto> res;
        try
        {
            res = await ServiceRef.Service.AiSessions.GetAsync(noteId);
        }
        catch (Exception ex)
        {
            AIAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_TheAISessionCouldNotBe2, ex.Message));
            return false;
        }
        if (!res.IsValid)
        {
            AIAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_TheAISessionCouldNotBe2, res.ErrorMessage));
            return false;
        }

        var session = res.Entity;
        var providerRef = AiProviderSelection.ForSession(AiProviderRefs, session.Provider, session.Model);
        if (providerRef == null)
        {
            providerRef = GetPreferredProvider();
            if (providerRef == null)
                return false;
            AIAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_TheModelOfThisSessionIs, session.Provider, session.Model, providerRef.Alias));
        }

        RootSystemChat = KntConst.DefaultRootSystemChat;
        ApplyProvider(providerRef);

        foreach (var turn in session.Turns)
        {
            AddTurn(turn);
            _chatTextMessages.Append(string.Format(WinTexts.AIAssistant_UserAssistant2, turn.Prompt, turn.Answer));
        }
        await LoadPreviewsAsync(session.NoteId, session.Turns);
        _session = session;
        _session.Turns = new List<AiChatTurnDto>();
        return true;
    }

    // After each answer, when the conversation is persisted.
    private async Task SaveAnsweredTurnAsync()
    {
        if (!PersistSession)
            return;

        SessionPendingSave = true;
        await SaveSessionAsync();
    }

    #endregion

    /// <summary>
    /// What the assistant can do in this conversation (KNote.Ai's AiAssistantGuide): with the repository's tools of this moment, the
    /// user's role and what the provider can do (images, Internet). Without a provider, as if its model saw no images. Null without
    /// a repository.
    /// </summary>
    public async Task<AiAssistantGuideDto> GetGuideAsync()
    {
        if (ServiceRef == null)
            return null;

        var tools = _tools ?? new KNoteAiTools(ServiceRef.Service, new KNoteAiToolsHost(Store, ServiceRef));
        tools.ModelSeesImages = _currentProviderRef != null && await AiModelCapabilities.SupportsImagesAsync(_currentProviderRef);
        return await tools.GetGuideAsync(SupportsWebSearch);
    }

    /// <summary>What the AI receives in this conversation (View › System): the rules, the instructions, the profile and the glossary.</summary>
    public async Task<AiComposedPromptDto> GetSystemPromptAsync() =>
        await AiAssistantContext.ComposeAsync(ServiceRef?.Service, InstructionsOverride, _chatTurns.ToList(), null);

    public async Task<KntAssistantInfo> GetCatalogPrompt()
    {
        if (!await LeaveSessionAsync())
            return null;

        var assistantServiceRef = Store.GetAssistantServiceRef() ?? ServiceRef;
        var catalogItem = await Store.GetCatalogItem(assistantServiceRef, KntConst.PromptTag, WinTexts.AIAssistant_SelectPrompt);

        if (string.IsNullOrEmpty(catalogItem?.Description))
            return null;

        var chatTemplate = new KntAssistantInfo();

        try
        {
            chatTemplate = JsonSerializer.Deserialize<KntAssistantInfo>(catalogItem.Description);
        }
        catch
        {
            chatTemplate.User = catalogItem.Description;
        }
        chatTemplate.Name = catalogItem.Topic;
        if (!string.IsNullOrEmpty(chatTemplate.System))
            RootSystemChat = chatTemplate.System;
        else
            RootSystemChat = KntConst.DefaultRootSystemChat;

        RestartAIAssistant();

        return chatTemplate;
    }

    public async Task ExecChatAssistant()
    {
        // A KNote assistant is a KntScript script: running it takes the role any script does.
        if (!Store.CheckCanRunScripts())
            return;

        var assistantServiceRef = Store.GetAssistantServiceRef() ?? ServiceRef;
        var catalogItem = await Store.GetCatalogItem(assistantServiceRef, KntConst.AssistantTag, WinTexts.AIAssistant_SelectKNoteAssistant);
        if (catalogItem == null)
            return;  // Action cancelled.

        var kntScript = new KntSEngine(new InOutDeviceForm(), new KNoteScriptLibrary(Store));
        var assistantInfo = new KntAssistantInfo();
        var assistantScript = "";

        try
        {
            NoteDto codeInfo;
            string err = "";

            assistantInfo = JsonSerializer.Deserialize<KntAssistantInfo>(catalogItem.Description);

            if (assistantInfo.AssistantScriptNumber != 0)
            {
                codeInfo = (await assistantServiceRef.Service.Notes.GetAsync(assistantInfo.AssistantScriptNumber)).Entity;
                if (codeInfo == null)
                    err = WinTexts.AIAssistant_TheAssistantCannotBeRunThe;
            }
            else
            {
                codeInfo = (await assistantServiceRef.Service.Notes.GetAsync(catalogItem.NoteId)).Entity;
                if (codeInfo == null)
                    err = WinTexts.AIAssistant_TheAssistantCannotBeRunThe2;
            }

            if (string.IsNullOrEmpty(err))
                assistantScript = codeInfo.Script;
            else
            {
                _aiAssistantView.ShowInfo(err);
                return;
            }
        }
        catch
        {
            assistantInfo.User = catalogItem.Description;
        }

        // Inject variables for KntScript
        if (!string.IsNullOrEmpty(assistantInfo.System))
            kntScript.AddVar("_rootSystemChat", assistantInfo.System);
        else
            kntScript.AddVar("_rootSystemChat", KntConst.DefaultRootSystemChat);
        if (string.IsNullOrEmpty(assistantInfo.User))
            assistantInfo.User = "";
        kntScript.AddVar("_promptChat", assistantInfo.User);
        // kntScript.AddVar("_knote", Model);

        try
        {
            using (KNote.Service.Core.KntHistoryOrigin.Begin(EnumHistoryOrigin.Script)) // its changes are the script's (history, H11)
                kntScript.Run(assistantScript);
        }
        catch (Exception ex)
        {
            _aiAssistantView.ShowInfo(string.Format(WinTexts.AIAssistant_TheAssistantCannotBeRun, ex.Message));
        }
    }

    #endregion
}

public enum EAiResponseMode
{
    Stream,
    Completion
}
