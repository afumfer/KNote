using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.ServicesCommands;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>The parts of the KNote Atlas window, in the order of its list.</summary>
public enum EnumAtlasSection
{
    Models,
    Personalization,
    SemanticIndex,
    Resources,
    NoisePolicy,
    PeriodSummary,
    ScheduledSummaries,
    Extraction,
    Knowledge
}

/// <summary>
/// KNote Atlas (Tools › KNote Atlas): everything of the AI of a repository in one window (KNote Atlas 4.3b), a section for
/// each part, each one for its role: the repository's AI models (RepositoryAiModelsCtrl), the semantic index
/// (RepositorySemanticIndexCtrl) and «Process pending resources» (RepositoryResourcesCtrl), for an Admin; the noise policy
/// (RepositoryNoisePolicyCtrl, stage 2), seen by everyone and kept by a ProjectManager; the period summary (RepositoryPeriodSummaryCtrl,
/// 2.3b, D19), for a Staff; the scheduled summaries (RepositoryScheduledSummariesCtrl, stage 3b, B20), for a ProjectManager; the extraction of knowledge (RepositoryExtractionCtrl, stage 5, 5.2), for a Staff; the knowledge base (RepositoryKnowledgeCtrl, 5.4a), seen by everyone and managed by a ProjectManager; and the AI personalization (chapters
/// 19–21), for everyone: the repository's profile, its glossary (with the terms proposed for it, 5.6b, that a ProjectManager decides), the instructions of each task
/// (notes written in the note editor of always, which only ProjectManager and Admin save: a rule of the Service) and what
/// the AI receives. A section the user can't use is disabled, with who can (WhoCanUse). It starts in the active repository
/// and the user can choose another one (the assistant has its own); the AI models and the noise policy not saved are asked about first.
/// </summary>
[KntAuthorize(EnumRoles.Guest)]
public class AtlasCtrl : CtrlViewBase<IViewAtlas>
{
    public AtlasCtrl(Store store) : base(store)
    {
        ControllerName = "KNote Atlas";
        ServiceRef = store.GetActiveOrDefaultServiceRef();
    }

    public static IReadOnlyList<EnumAtlasSection> Sections { get; } = Enum.GetValues<EnumAtlasSection>();

    public static string SectionText(EnumAtlasSection section) => section switch
    {
        EnumAtlasSection.Models => WinTexts.Atlas_RepositoryModels,
        EnumAtlasSection.Personalization => WinTexts.Atlas_AIPersonalization,
        EnumAtlasSection.SemanticIndex => WinTexts.Atlas_SemanticIndex,
        EnumAtlasSection.NoisePolicy => WinTexts.RepositoryNoisePolicyForm_Text,
        EnumAtlasSection.PeriodSummary => WinTexts.RepositoryPeriodSummaryForm_Text,
        EnumAtlasSection.ScheduledSummaries => ScheduledSummaryRules.Title,
        EnumAtlasSection.Extraction => SummaryTexts.ExtractionTitle,
        EnumAtlasSection.Knowledge => WinTexts.Atlas_KnowledgeBase,
        _ => ResourceProcessingTexts.Title
    };

    // Why a section is disabled.
    public static string WhoCanUse(EnumAtlasSection section) => section switch
    {
        EnumAtlasSection.Models => WinTexts.Atlas_OnlyAnAdminChoosesTheAI,
        EnumAtlasSection.SemanticIndex => WinTexts.Atlas_OnlyAnAdminCreatesOrUpdates,
        EnumAtlasSection.Resources => WinTexts.Atlas_OnlyAnAdminProcessesThePending,
        EnumAtlasSection.PeriodSummary => WinTexts.Atlas_OnlyAStaffUserOrHigher,
        EnumAtlasSection.ScheduledSummaries => ScheduledSummaryRules.WhoCanUse,
        EnumAtlasSection.Extraction => WinTexts.Atlas_OnlyAStaffUserOrHigher2,
        _ => ""
    };

    // The role a section needs, said next to it when it is grayed out.
    public static string RoleText(EnumAtlasSection section) => section switch
    {
        EnumAtlasSection.PeriodSummary or EnumAtlasSection.Extraction => "Staff",
        EnumAtlasSection.ScheduledSummaries => "ProjectManager",
        _ => "Admin"
    };

    // The section shown; it starts in the one everybody can use.
    public EnumAtlasSection Section { get; set; } = EnumAtlasSection.Personalization;

    // Whether the user can use a section in the chosen repository (the role of the commands it runs).
    public bool IsAvailable(EnumAtlasSection section) => section switch
    {
        EnumAtlasSection.Models => IsAllowed(typeof(KntSystemValueSaveRepositoryAiModelsAsyncCommand)),
        EnumAtlasSection.SemanticIndex => IsAllowed(typeof(KntSemanticSearchRunIndexAsyncCommand)),
        EnumAtlasSection.Resources => IsAllowed(typeof(KntResourceContentPrepareProcessingAsyncCommand)),
        EnumAtlasSection.PeriodSummary => IsAllowed(typeof(KntSummaryPrepareSelectionAsyncCommand)),
        EnumAtlasSection.ScheduledSummaries => IsAllowed(typeof(KntSummaryGetScheduledSummariesAsyncCommand)),
        EnumAtlasSection.Extraction => IsAllowed(typeof(KntSummaryPrepareExtractionAsyncCommand)),
        _ => true
    };

    private RepositoryAiModelsCtrl _modelsCtrl;
    public RepositoryAiModelsCtrl ModelsCtrl
    {
        get
        {
            if (_modelsCtrl == null)
            {
                _modelsCtrl = new RepositoryAiModelsCtrl(Store);
                // A new embedding model is another index.
                _modelsCtrl.SavedEntity += async (_, _) => await SemanticIndexCtrl.RefreshStatusAsync();
            }
            return _modelsCtrl;
        }
    }

    private RepositorySemanticIndexCtrl _semanticIndexCtrl;
    public RepositorySemanticIndexCtrl SemanticIndexCtrl => _semanticIndexCtrl ??= new RepositorySemanticIndexCtrl(Store);

    private RepositoryResourcesCtrl _resourcesCtrl;
    public RepositoryResourcesCtrl ResourcesCtrl => _resourcesCtrl ??= new RepositoryResourcesCtrl(Store);

    private RepositoryNoisePolicyCtrl _noisePolicyCtrl;
    public RepositoryNoisePolicyCtrl NoisePolicyCtrl => _noisePolicyCtrl ??= new RepositoryNoisePolicyCtrl(Store);

    private RepositoryPeriodSummaryCtrl _periodSummaryCtrl;
    public RepositoryPeriodSummaryCtrl PeriodSummaryCtrl => _periodSummaryCtrl ??= new RepositoryPeriodSummaryCtrl(Store);

    private RepositoryScheduledSummariesCtrl _scheduledSummariesCtrl;
    public RepositoryScheduledSummariesCtrl ScheduledSummariesCtrl => _scheduledSummariesCtrl ??= new RepositoryScheduledSummariesCtrl(Store);

    private RepositoryExtractionCtrl _extractionCtrl;
    public RepositoryExtractionCtrl ExtractionCtrl => _extractionCtrl ??= new RepositoryExtractionCtrl(Store);

    private RepositoryKnowledgeCtrl _knowledgeCtrl;
    public RepositoryKnowledgeCtrl KnowledgeCtrl => _knowledgeCtrl ??= new RepositoryKnowledgeCtrl(Store);

    // AI models or a noise policy not saved (they are asked about before changing the repository or closing).
    public bool HasPendingChanges => _modelsCtrl?.HasPendingChanges() == true || _noisePolicyCtrl?.HasPendingChanges() == true;

    public async Task<bool> ResolvePendingChangesAsync() =>
        (_modelsCtrl == null || await _modelsCtrl.ResolvePendingChangesAsync())
        && (_noisePolicyCtrl == null || await _noisePolicyCtrl.ResolvePendingChangesAsync());

    public ServiceRef ServiceRef { get; private set; }

    public IKntService Service => ServiceRef?.Service;

    protected override IKntService AuthorizationResource => Service;

    public string RepositoryName => ServiceRef?.Name;

    public List<ServiceRef> Repositories => Store.GetAllServiceRef();

    public AtlasProfileInfoDto Profile { get; private set; }

    public AtlasGlossaryInfoDto Glossary { get; private set; }

    // The terms proposed for the glossary (5.6b), the one selected and what the last decision did.
    public List<GlossaryProposalDto> Proposals { get; private set; } = new();

    public GlossaryProposalDto ProposalSelected { get; set; }

    public string ProposalNotice { get; private set; } = "";

    public List<AtlasTaskPromptStatusDto> Tasks { get; private set; } = new();

    // What the AI receives for TaskKey, with the glossary terms of TestText. Null if the user cannot see it (Staff).
    public AiComposedPromptDto Composed { get; private set; }

    public string TaskKey { get; set; } = AiTaskCatalog.AssistantKey;

    public string TestText { get; set; } = "";

    public bool CanCreateProfile => IsAllowed(typeof(KntAtlasContextCreateProfileAsyncCommand));

    public bool CanFillProfile => IsAllowed(typeof(KntAtlasContextFillProfileFoldersAndTypesAsyncCommand));

    public bool CanCreateGlossary => IsAllowed(typeof(KntAtlasContextCreateGlossaryAsyncCommand));

    public bool CanDecideProposal => ProposalSelected != null && !_deciding && IsAllowed(typeof(KntAtlasContextAcceptGlossaryProposalAsyncCommand));

    public bool CanCustomizeTask => IsAllowed(typeof(KntAtlasContextCustomizeTaskAsyncCommand));

    public bool CanCompose => IsAllowed(typeof(KntAtlasContextComposeAsyncCommand));

    protected override IViewAtlas CreateView() => Store.FactoryViews.Registry.Resolve<AtlasCtrl, IViewAtlas>(this);

    // The note editor can outlive the window, and it asks for a new read when a note is saved.
    private bool IsClosed => !PreconditionsMet || ControllerState == EControllerState.Finalized;

    // The sections already read in the repository shown: each one is read the first time it is shown (T.0, F3).
    private readonly HashSet<EnumAtlasSection> _read = new();

    private int _reading;

    // A section is being read: the window says it (its title).
    public bool IsReading => _reading > 0;

    /// <summary>
    /// The repository again (opened, another one chosen, a note saved in the editor): the section shown is read and the others will be
    /// read when they are shown. The window is already on screen, and the reads run off the UI thread (OffUiThread).
    /// </summary>
    public async Task LoadAsync()
    {
        if (IsClosed)
            return;

        _read.Clear();
        if (!IsAvailable(Section))
            Section = EnumAtlasSection.Personalization;
        await ReadSectionAsync(Section);
    }

    /// <summary>Another section of the list: read the first time it is shown in the repository. A section the user can't use is not shown.</summary>
    public async Task SelectSectionAsync(EnumAtlasSection section)
    {
        if (IsClosed || !IsAvailable(section))
            return;

        Section = section;
        View.RefreshView();
        if (!_read.Contains(section))
            await ReadSectionAsync(section);
    }

    private async Task ReadSectionAsync(EnumAtlasSection section)
    {
        var service = Service;
        _read.Add(section);
        _reading++;
        View.RefreshView();
        try
        {
            using (KntTimings.Measure($"KNote Atlas · section «{SectionText(section)}» read"))
                await (section switch
                {
                    EnumAtlasSection.Models => ModelsCtrl.NewModel(service),
                    EnumAtlasSection.SemanticIndex => SemanticIndexCtrl.LoadAsync(service, RepositoryName),
                    EnumAtlasSection.Resources => ResourcesCtrl.LoadAsync(service, RepositoryName),
                    // A note saved in the editor reads the repository again: the policy being edited is kept.
                    EnumAtlasSection.NoisePolicy => NoisePolicyCtrl.Service != service || !NoisePolicyCtrl.HasPendingChanges()
                        ? NoisePolicyCtrl.LoadAsync(service) : Task.CompletedTask,
                    EnumAtlasSection.PeriodSummary => PeriodSummaryCtrl.LoadAsync(service),
                    EnumAtlasSection.ScheduledSummaries => ScheduledSummariesCtrl.LoadAsync(service),
                    EnumAtlasSection.Extraction => ExtractionCtrl.LoadAsync(service),
                    EnumAtlasSection.Knowledge => KnowledgeCtrl.LoadAsync(service),
                    _ => ReadPersonalizationAsync(service)
                });
        }
        finally
        {
            _reading--;
            if (!IsClosed)
                View.RefreshView();
        }
    }

    // The profile, the glossary, the tasks and what the AI receives; the user is told of the first thing that failed.
    private async Task ReadPersonalizationAsync(IKntService service)
    {
        var profile = await OffUiThread.RunAsync(() => service.AtlasContext.GetProfileInfoAsync());
        var glossary = await OffUiThread.RunAsync(() => service.AtlasContext.GetGlossaryInfoAsync());
        var proposals = await OffUiThread.RunAsync(() => service.AtlasContext.GetGlossaryProposalsAsync());
        var tasks = await OffUiThread.RunAsync(() => service.AtlasContext.GetTaskPromptsAsync());
        var composed = CanCompose ? await ComposeResultAsync(service) : null;

        // Another repository was chosen meanwhile: its own read shows it.
        if (IsClosed || service != Service)
            return;

        Profile = profile.IsValid ? profile.Entity : null;
        Glossary = glossary.IsValid ? glossary.Entity : null;
        ShowProposals(proposals.IsValid ? proposals.Entity : new());
        Tasks = tasks.IsValid ? tasks.Entity : new();
        Composed = composed?.IsValid == true ? composed.Entity : null;

        var failed = new ResultBase[] { profile, glossary, proposals, tasks, composed }.FirstOrDefault(r => r?.IsValid == false);
        if (failed != null)
            ShowResultError(failed);
    }

    /// <summary>Another repository: false if the AI models not saved keep this one.</summary>
    public async Task<bool> SelectRepositoryAsync(ServiceRef repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        if (!await ResolvePendingChangesAsync())
            return false;
        ServiceRef = repository;
        ProposalNotice = "";
        await LoadAsync();
        return true;
    }

    public async Task CreateProfileAsync() => await ShowNoteAsync(await Service.AtlasContext.CreateProfileAsync());

    public async Task FillProfileAsync() => await ShowNoteAsync(await Service.AtlasContext.FillProfileFoldersAndTypesAsync());

    public async Task CreateGlossaryAsync() => await ShowNoteAsync(await Service.AtlasContext.CreateGlossaryAsync());

    private bool _deciding;

    /// <summary>«Accept» of the proposed term selected (5.6b, K23), as proposed: a row of the glossary, saved as a change of the user. Another
    /// name of a card whose term is not in the glossary needs its meaning: it is asked as «Edit…».</summary>
    public Task<bool> AcceptProposalAsync()
    {
        if (!CanDecideProposal)
            return Task.FromResult(false);
        if (ProposalSelected.NeedsMeaning)
            return EditProposalAsync();
        var proposal = ProposalSelected;
        var request = new GlossaryProposalAcceptDto { Key = proposal.Key };
        return DecideAsync(service => service.AtlasContext.AcceptGlossaryProposalAsync(request), GlossaryProposalSectionRules.Accepted(proposal, request));
    }

    /// <summary>«Edit…»: the term as the person leaves it, accepted; asked until it is right, cancelled or no longer in the list.</summary>
    public async Task<bool> EditProposalAsync()
    {
        if (!CanDecideProposal)
            return false;
        var proposal = ProposalSelected;
        var input = GlossaryProposalSectionRules.Input(proposal);
        while (true)
        {
            input = View.AskGlossaryTerm(proposal, input);
            if (input == null)
                return false;
            var request = GlossaryProposalSectionRules.Request(proposal, input, out var error);
            if (request == null)
            {
                View.ShowInfo(error);
                continue;
            }
            if (await DecideAsync(service => service.AtlasContext.AcceptGlossaryProposalAsync(request), GlossaryProposalSectionRules.Accepted(proposal, request)))
                return true;
            if (!CanDecideProposal || Proposals.All(p => p.Key != proposal.Key))
                return false;
        }
    }

    /// <summary>«Dismiss»: the AI doesn't propose it again. Not asked: the term can still be written in the glossary.</summary>
    public async Task<bool> DismissProposalAsync()
    {
        if (!CanDecideProposal)
            return false;
        var proposal = ProposalSelected;
        return await DecideAsync(service => service.AtlasContext.DismissGlossaryProposalAsync(proposal.Key), GlossaryProposalSectionRules.Dismissed(proposal));
    }

    // A decision, and everything read again: the glossary and what the AI receives change with it, and somebody else may have decided it.
    private async Task<bool> DecideAsync(Func<IKntService, Task<Result<List<GlossaryProposalDto>>>> decide, string notice)
    {
        var service = Service;
        _deciding = true;
        View.RefreshView();
        try
        {
            var left = await OffUiThread.RunAsync(() => decide(service));
            if (IsClosed || service != Service)
                return false;
            ProposalNotice = left.IsValid ? notice : "";
            if (!left.IsValid)
                ShowResultError(left);
            await ReadPersonalizationAsync(service);
            return left.IsValid;
        }
        finally
        {
            _deciding = false;
            if (!IsClosed)
                View.RefreshView();
        }
    }

    // The one selected stays or, once it is decided, the one that took its place: the list is gone through without choosing each one.
    private void ShowProposals(List<GlossaryProposalDto> proposals)
    {
        var index = ProposalSelected == null ? -1 : Proposals.FindIndex(p => p.Key == ProposalSelected.Key);
        ProposalSelected = GlossaryProposalSectionRules.Next(proposals, ProposalSelected, index);
        Proposals = proposals;
    }

    /// <summary>«Customize»: the note of instructions of the task, created (Mode Add) if it has none, in the note editor.</summary>
    public async Task CustomizeTaskAsync(string taskKey) => await ShowNoteAsync(await Service.AtlasContext.CustomizeTaskAsync(taskKey));

    /// <summary>«See KNote's»: the fixed rules and the default instructions of the task, as the AI receives them.</summary>
    public static string KNoteInstructions(string taskKey)
    {
        var task = AiTaskCatalog.Find(taskKey);
        return task == null ? "" : $"# {AiPromptComposer.RulesLayer}\n\n{task.FixedRules}\n\n# {AiPromptComposer.InstructionsLayer}\n\n{task.DefaultInstructions}";
    }

    /// <summary>What the AI receives, again: another task or another test text.</summary>
    public async Task ComposeAsync()
    {
        var res = await ComposeResultAsync(Service);
        if (res.IsValid)
            Composed = res.Entity;
        else
            ShowResultError(res);
        View.RefreshView();
    }

    public async Task<bool> OpenInEditorAsync(Guid noteId)
    {
        var noteEditorCtrl = new NoteEditorCtrl(Store);
        if (!await noteEditorCtrl.LoadModelById(Service, noteId, false))
        {
            noteEditorCtrl.Dispose();
            return false;
        }
        noteEditorCtrl.SavedEntity += async (_, _) => await LoadAsync();
        noteEditorCtrl.Run();
        return true;
    }

    private Task<Result<AiComposedPromptDto>> ComposeResultAsync(IKntService service)
    {
        var request = new AiComposeRequestDto
        {
            TaskKey = TaskKey,
            Texts = string.IsNullOrWhiteSpace(TestText) ? new List<string>() : new List<string> { TestText }
        };
        return OffUiThread.RunAsync(() => service.AtlasContext.ComposeAsync(request));
    }

    private bool IsAllowed(Type command) => Service != null && Store.Security.IsAuthorized(command, Service);

    protected override Result<EControllerResult> OnFinalized()
    {
        // The embedded sections listen to the Store's events.
        _modelsCtrl?.Dispose();
        _semanticIndexCtrl?.Dispose();
        _resourcesCtrl?.Dispose();
        _noisePolicyCtrl?.Dispose();
        _periodSummaryCtrl?.Dispose();
        _scheduledSummariesCtrl?.Dispose();
        _extractionCtrl?.Dispose();
        _knowledgeCtrl?.Dispose();
        return base.OnFinalized();
    }

    // A note created or changed by a command: the window shows it and the note editor opens it.
    private async Task ShowNoteAsync(Result<NoteDto> res)
    {
        if (!res.IsValid)
        {
            ShowResultError(res);
            return;
        }
        await LoadAsync();
        if (res.Entity != null)
            await OpenInEditorAsync(res.Entity.NoteId);
    }
}
