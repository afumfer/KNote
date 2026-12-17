using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.ClientWin.Tests;

/// <summary>
/// AtlasCtrl (Tools › KNote Atlas): the window reads the profile, the glossary, the tasks and what the AI receives
/// of one repository, the user chooses the repository there, and each button depends on the role of its command. Its
/// sections (4.3b): the AI models, the semantic index and the pending resources only for an Admin (and only read for
/// one), and the AI models not saved asked about before choosing another repository.
/// </summary>
[TestClass]
public class AtlasCtrlTests
{
    // A linked repository whose context answers with these values and remembers what it was asked.
    private sealed class Repository
    {
        public Repository(Store store, EnumRoles role)
        {
            var service = new FakeKntService();
            Atlas = service.AtlasContextFake;
            Atlas.GetProfileInfoAsyncImpl = () =>
            {
                Reads++;
                return Task.FromResult(new Result<AtlasProfileInfoDto>(Profile));
            };
            Atlas.GetGlossaryInfoAsyncImpl = () => Task.FromResult(new Result<AtlasGlossaryInfoDto>(Glossary));
            Atlas.GetGlossaryProposalsAsyncImpl = () => Task.FromResult(new Result<List<GlossaryProposalDto>>(Proposals.ToList()));
            Atlas.AcceptGlossaryProposalAsyncImpl = request =>
            {
                Accepted.Add(request);
                return DecideAsync(request.Key);
            };
            Atlas.DismissGlossaryProposalAsyncImpl = key =>
            {
                Dismissed.Add(key);
                return DecideAsync(key);
            };
            Atlas.GetTaskPromptsAsyncImpl = () => Task.FromResult(new Result<List<AtlasTaskPromptStatusDto>>(Tasks));
            Atlas.ComposeAsyncImpl = request =>
            {
                ComposeRequests.Add(request);
                return Task.FromResult(new Result<AiComposedPromptDto>(Composed));
            };

            // The sections of the Admin.
            service.SystemValuesFake.GetRepositoryAiModelsAsyncImpl = () =>
            {
                ModelReads++;
                return Task.FromResult(new Result<RepositoryAiModelsDto>(new RepositoryAiModelsDto()));
            };
            service.SemanticSearchFake.GetIndexStatusAsyncImpl = () =>
            {
                IndexReads++;
                return Task.FromResult(new Result<SemanticIndexStatusDto>(new SemanticIndexStatusDto()));
            };
            service.ResourceContentFake.GetProcessingStatusAsyncImpl = () =>
            {
                ResourceReads++;
                return Task.FromResult(new Result<ResourceProcessingStatusDto>(new ResourceProcessingStatusDto()));
            };

            // The noise policy, for everyone.
            service.SummariesFake.GetNoisePolicyAsyncImpl = () =>
            {
                NoiseReads++;
                return Task.FromResult(new Result<NoisePolicyDto>(new NoisePolicyDto()));
            };
            service.SummariesFake.CountNoiseAsyncImpl = _ => Task.FromResult(new Result<NoiseCountDto>(new NoiseCountDto()));

            // The period summary, for a Staff.
            service.SummariesFake.PrepareSelectionAsyncImpl = (request, _) =>
            {
                SelectionReads++;
                SelectionRequests.Add(request);
                return Task.FromResult(new Result<NoteSelectionResultDto>(new NoteSelectionResultDto()));
            };
            // The scheduled summaries, for a ProjectManager (stage 3b, B20).
            service.SummariesFake.GetScheduledSummariesAsyncImpl = () =>
            {
                ScheduleReads++;
                return Task.FromResult(new Result<ScheduledSummariesInfoDto>(new ScheduledSummariesInfoDto()));
            };
            service.NoteTypesFake.GetAllAsyncImpl = () => Task.FromResult(new Result<List<NoteTypeDto>>(new List<NoteTypeDto>
            {
                new() { NoteTypeId = MeetingId, Name = "Meeting" }
            }));

            Ref = TestServiceRefFactory.CreateWithFakeService(service);
            store.AddServiceRef(Ref);
            store.Security.SetRepositoryRole(service, role);
        }

        // The proposal out of the list, or the error to say.
        private Task<Result<List<GlossaryProposalDto>>> DecideAsync(string key)
        {
            var result = new Result<List<GlossaryProposalDto>>();
            if (DecideErrors.Count > 0)
                result.AddErrorMessage(DecideErrors.Dequeue());
            else
            {
                Proposals.RemoveAll(p => p.Key == key);
                result.Entity = Proposals.ToList();
            }
            return Task.FromResult(result);
        }

        // «Proposed terms» (5.6b).
        public List<GlossaryProposalDto> Proposals { get; } = new();
        public List<GlossaryProposalAcceptDto> Accepted { get; } = new();
        public List<string> Dismissed { get; } = new();
        public Queue<string> DecideErrors { get; } = new();

        public ServiceRef Ref { get; }
        public FakeKntAtlasContextService Atlas { get; }
        public AtlasProfileInfoDto Profile { get; } = new();
        public AtlasGlossaryInfoDto Glossary { get; } = new();
        public List<AtlasTaskPromptStatusDto> Tasks { get; } = new();
        public AiComposedPromptDto Composed { get; } = new();
        public int Reads { get; private set; }
        public int ModelReads { get; private set; }
        public int IndexReads { get; private set; }
        public int ResourceReads { get; private set; }
        public int NoiseReads { get; private set; }
        public int SelectionReads { get; private set; }
        public int ScheduleReads { get; private set; }
        public List<NoteSelectionRequestDto> SelectionRequests { get; } = new();
        public List<AiComposeRequestDto> ComposeRequests { get; } = new();
    }

    private static readonly Guid MeetingId = Guid.NewGuid();

    // The window: the terms written in «Edit…», in order (then null: cancelled), and what each one was asked with.
    private sealed class FakeAtlasView : FakeBaseView, IViewAtlas
    {
        public Queue<GlossaryTermInput> Terms { get; } = new();
        public List<(GlossaryProposalDto Proposal, GlossaryTermInput Previous)> TermsAsked { get; } = new();

        public GlossaryTermInput AskGlossaryTerm(GlossaryProposalDto proposal, GlossaryTermInput previous)
        {
            TermsAsked.Add((proposal, previous));
            return Terms.Count > 0 ? Terms.Dequeue() : null!;
        }
    }

    private static GlossaryProposalDto Proposal(string term, string? variantOf = null, bool needsMeaning = false) => new()
    {
        Key = GlossaryProposalRules.Key(term), Term = term, Meaning = variantOf == null ? $"What {term} is" : null, VariantOf = variantOf, NeedsMeaning = needsMeaning
    };

    // The views of the AI models and of the noise policy of the last window created.
    private FakeEditorView<RepositoryAiModelsDto> modelsView = null!;
    private FakeNoisePolicyView noiseView = null!;

    private (AtlasCtrl Ctrl, FakeAtlasView View, Repository First, Repository Second) CreateCtrl(EnumRoles role = EnumRoles.Admin)
    {
        var factoryViews = new TestFactoryViews();
        var view = new FakeAtlasView();
        factoryViews.Registry.Register<AtlasCtrl, IViewAtlas>(_ => view);
        modelsView = new FakeEditorView<RepositoryAiModelsDto>();
        var models = modelsView;
        factoryViews.Registry.Register<RepositoryAiModelsCtrl, IViewEditorEmbeddable<RepositoryAiModelsDto>>(_ => models);
        factoryViews.Registry.Register<RepositorySemanticIndexCtrl, IViewSemanticIndex>(_ => new FakeSemanticIndexView());
        factoryViews.Registry.Register<RepositoryResourcesCtrl, IViewResourceProcessing>(_ => new FakeResourceProcessingView());
        noiseView = new FakeNoisePolicyView();
        var noise = noiseView;
        factoryViews.Registry.Register<RepositoryNoisePolicyCtrl, IViewNoisePolicy>(_ => noise);
        factoryViews.Registry.Register<RepositoryPeriodSummaryCtrl, IViewPeriodSummary>(_ => new FakePeriodSummaryView());
        factoryViews.Registry.Register<RepositoryScheduledSummariesCtrl, IViewScheduledSummaries>(_ => new FakeScheduledSummariesView());
        factoryViews.Registry.Register<RepositoryExtractionCtrl, IViewExtraction>(_ => new FakeExtractionView());
        factoryViews.Registry.Register<RepositoryKnowledgeCtrl, IViewKnowledge>(_ => new FakeKnowledgeView());
        var store = new Store(factoryViews);
        var first = new Repository(store, role);
        var second = new Repository(store, role);

        var ctrl = new AtlasCtrl(store);
        // Not the real Store.SaveConfig, which writes the user's config files.
        ctrl.PeriodSummaryCtrl.SaveSettings = () => { };
        ctrl.ExtractionCtrl.SaveSettings = () => { };
        ctrl.Run();
        return (ctrl, view, first, second);
    }

    [TestMethod]
    public async Task LoadAsync_ReadsEverythingOfTheActiveRepository()
    {
        var (ctrl, _, first, _) = CreateCtrl();

        await ctrl.LoadAsync();

        Assert.AreEqual(first.Ref, ctrl.ServiceRef);
        Assert.AreSame(first.Profile, ctrl.Profile);
        Assert.AreSame(first.Glossary, ctrl.Glossary);
        Assert.AreSame(first.Tasks, ctrl.Tasks);
        Assert.AreSame(first.Composed, ctrl.Composed);
        Assert.AreEqual(AiTaskCatalog.AssistantKey, first.ComposeRequests.Single().TaskKey);
    }

    [TestMethod]
    public async Task Repositories_AreTheLinkedOnes_AndChoosingOneReadsIt()
    {
        var (ctrl, _, first, second) = CreateCtrl();
        await ctrl.LoadAsync();

        await ctrl.SelectRepositoryAsync(second.Ref);

        CollectionAssert.AreEqual(new[] { first.Ref, second.Ref }, ctrl.Repositories);
        Assert.AreEqual(second.Ref, ctrl.ServiceRef);
        Assert.AreSame(second.Profile, ctrl.Profile);
    }

    [TestMethod]
    public async Task ARepositoryChosenWhileReading_WinsOverTheLateAnswer()
    {
        var (ctrl, _, first, second) = CreateCtrl();
        var answer = new TaskCompletionSource<Result<AtlasProfileInfoDto>>();
        first.Atlas.GetProfileInfoAsyncImpl = () => answer.Task;

        var reading = ctrl.LoadAsync();
        await ctrl.SelectRepositoryAsync(second.Ref);
        answer.SetResult(new Result<AtlasProfileInfoDto>(first.Profile));
        await reading;

        Assert.AreSame(second.Profile, ctrl.Profile);
    }

    [TestMethod]
    public async Task AGuest_ReadsTheNotes_ButNeitherSeesWhatTheAiReceivesNorCreatesThem()
    {
        var (ctrl, view, first, _) = CreateCtrl(EnumRoles.Guest);

        await ctrl.LoadAsync();

        Assert.AreSame(first.Profile, ctrl.Profile);
        Assert.IsNull(ctrl.Composed);
        Assert.AreEqual(0, first.ComposeRequests.Count);
        Assert.IsNull(view.LastShownInfo, "Not being able to see it is not an error.");
        Assert.IsFalse(ctrl.CanCompose || ctrl.CanCreateProfile || ctrl.CanFillProfile || ctrl.CanCreateGlossary || ctrl.CanCustomizeTask);
    }

    [TestMethod]
    public void TheButtons_FollowTheRoleOfTheirCommands()
    {
        var (staff, _, _, _) = CreateCtrl(EnumRoles.Staff);
        var (manager, _, _, _) = CreateCtrl(EnumRoles.ProjectManager);

        Assert.IsTrue(staff.CanCompose);
        Assert.IsFalse(staff.CanCreateProfile || staff.CanFillProfile || staff.CanCreateGlossary || staff.CanCustomizeTask);
        Assert.IsTrue(manager.CanCreateProfile && manager.CanFillProfile && manager.CanCreateGlossary && manager.CanCustomizeTask);
    }

    [TestMethod]
    public async Task TheTestText_GoesIntoWhatTheAiReceives_AndAnEmptyOneDoesNot()
    {
        var (ctrl, _, first, _) = CreateCtrl();

        await ctrl.ComposeAsync();
        ctrl.TestText = "My CPC464";
        await ctrl.ComposeAsync();

        Assert.AreEqual(0, first.ComposeRequests[0].Texts.Count);
        CollectionAssert.AreEqual(new[] { "My CPC464" }, first.ComposeRequests[1].Texts);
    }

    [TestMethod]
    public async Task AFailedRead_IsTold_AndShowsNothingOfTheRepositoryBefore()
    {
        var (ctrl, view, _, second) = CreateCtrl();
        await ctrl.LoadAsync();
        var failed = new Result<AtlasProfileInfoDto>();
        failed.AddErrorMessage("The database is not there.");
        second.Atlas.GetProfileInfoAsyncImpl = () => Task.FromResult(failed);

        await ctrl.SelectRepositoryAsync(second.Ref);

        Assert.IsNull(ctrl.Profile);
        StringAssert.Contains(view.LastShownInfo, "The database is not there.");
    }

    [TestMethod]
    public async Task CreatingANote_ReadsAgain_AndARefusalIsTold()
    {
        var (ctrl, view, first, _) = CreateCtrl();
        first.Atlas.CreateProfileAsyncImpl = () => Task.FromResult(new Result<NoteDto>((NoteDto)null!));

        await ctrl.CreateProfileAsync();

        Assert.AreEqual(1, first.Reads);

        var refused = new Result<NoteDto>();
        refused.AddErrorMessage("Refused.");
        first.Atlas.CreateProfileAsyncImpl = () => Task.FromResult(refused);

        await ctrl.CreateProfileAsync();

        Assert.AreEqual(1, first.Reads);
        StringAssert.Contains(view.LastShownInfo, "Refused.");
    }

    [TestMethod]
    public async Task ANoteSavedAfterClosingTheWindow_ReadsNothing()
    {
        var (ctrl, _, first, _) = CreateCtrl();
        ctrl.Finalize();

        await ctrl.LoadAsync();

        Assert.AreEqual(0, first.Reads);
    }

    [TestMethod]
    public void TheKnowledgeBase_OnceTheWindowIsClosed_ListensToNothing()
    {
        var (ctrl, _, _, _) = CreateCtrl();
        var events = ctrl.Store.Events;
        int Listening() => events.SubscriberCount<EntitySaved<NoteDto>>() + events.SubscriberCount<EntityDeleted<NoteDto>>()
            + events.SubscriberCount<JobChanged>() + events.SubscriberCount<DocumentProcessingProgressChanged>();
        var before = Listening();
        Assert.IsNotNull(ctrl.KnowledgeCtrl);
        Assert.IsTrue(Listening() > before, "open, it listens");

        ctrl.Finalize();

        Assert.IsTrue(Listening() <= before, $"{Listening()} and not {before} at most");
    }

    [TestMethod]
    [DataRow(EnumRoles.Guest)]
    [DataRow(EnumRoles.Staff)]
    [DataRow(EnumRoles.ProjectManager)]
    public async Task TheSectionsOfTheAdmin_AreNotForOtherRoles_NorRead(EnumRoles role)
    {
        var (ctrl, _, first, _) = CreateCtrl(role);
        ctrl.Section = EnumAtlasSection.SemanticIndex;

        await ctrl.LoadAsync();

        Assert.IsTrue(ctrl.IsAvailable(EnumAtlasSection.Personalization));
        Assert.IsFalse(ctrl.IsAvailable(EnumAtlasSection.Models) || ctrl.IsAvailable(EnumAtlasSection.SemanticIndex)
            || ctrl.IsAvailable(EnumAtlasSection.Resources));
        Assert.AreEqual(EnumAtlasSection.Personalization, ctrl.Section, "a section that can't be used is not shown");
        Assert.AreEqual(0, first.ModelReads + first.ResourceReads);
        // Only the period summary (Staff) reads the status of the index: whether «Talks about…» can be offered.
        Assert.AreEqual(first.SelectionReads, first.IndexReads);
        StringAssert.Contains(AtlasCtrl.WhoCanUse(EnumAtlasSection.SemanticIndex), "Admin");
    }

    [TestMethod]
    public async Task AnAdmin_HasEverySection_AndEachOneReadsItsRepository()
    {
        var (ctrl, _, first, second) = CreateCtrl(EnumRoles.Admin);

        await ctrl.LoadAsync();
        await ReadEverySectionAsync(ctrl);
        await ctrl.SelectRepositoryAsync(second.Ref);
        await ReadEverySectionAsync(ctrl);

        Assert.IsTrue(AtlasCtrl.Sections.All(ctrl.IsAvailable));
        // The status of the index: the semantic index and, for «Talks about…», the period summary and the scheduled summaries.
        Assert.AreEqual((1, 3, 1), (first.ModelReads, first.IndexReads, first.ResourceReads));
        Assert.AreEqual((1, 3, 1), (second.ModelReads, second.IndexReads, second.ResourceReads));
        Assert.AreEqual((1, 1), (first.ScheduleReads, second.ScheduleReads));
        Assert.AreSame(second.Ref.Service, ctrl.SemanticIndexCtrl.Service);
        Assert.AreSame(second.Ref.Service, ctrl.ResourcesCtrl.Service);
    }

    private static async Task ReadEverySectionAsync(AtlasCtrl ctrl)
    {
        foreach (var section in AtlasCtrl.Sections)
            await ctrl.SelectSectionAsync(section);
    }

    // T.0: the window is shown at once, so it only reads the section shown; the others, the first time they are shown.
    [TestMethod]
    public async Task OpeningTheWindow_ReadsOnlyTheSectionShown_AndASectionIsReadTheFirstTimeItIsShown()
    {
        var (ctrl, _, first, _) = CreateCtrl(EnumRoles.Admin);

        await ctrl.LoadAsync();

        Assert.AreEqual(EnumAtlasSection.Personalization, ctrl.Section, "it starts in the one everybody can use");
        Assert.AreEqual(1, first.Reads);
        Assert.AreEqual((0, 0, 0, 0, 0), (first.ModelReads, first.IndexReads, first.ResourceReads, first.NoiseReads, first.SelectionReads));

        await ctrl.SelectSectionAsync(EnumAtlasSection.SemanticIndex);
        await ctrl.SelectSectionAsync(EnumAtlasSection.Personalization);
        await ctrl.SelectSectionAsync(EnumAtlasSection.SemanticIndex);

        Assert.AreEqual(EnumAtlasSection.SemanticIndex, ctrl.Section);
        Assert.AreEqual((1, 1), (first.Reads, first.IndexReads), "a section already read is not read again");
        Assert.IsFalse(ctrl.IsReading);
    }

    [TestMethod]
    public async Task AnotherRepository_OrANoteSaved_ReadsOnlyTheSectionShown_AndTheOthersAgainWhenShown()
    {
        var (ctrl, _, first, second) = CreateCtrl(EnumRoles.Admin);
        await ctrl.LoadAsync();
        await ctrl.SelectSectionAsync(EnumAtlasSection.SemanticIndex);

        await ctrl.SelectRepositoryAsync(second.Ref);

        Assert.AreEqual(EnumAtlasSection.SemanticIndex, ctrl.Section);
        Assert.AreEqual((1, 0), (second.IndexReads, second.Reads));

        // A note saved in the editor reads the repository again: the section shown now, the others when they are shown.
        await ctrl.LoadAsync();
        Assert.AreEqual((2, 0), (second.IndexReads, second.Reads));
        await ctrl.SelectSectionAsync(EnumAtlasSection.Personalization);
        Assert.AreEqual(1, second.Reads);
        Assert.AreEqual(1, first.IndexReads);
    }

    // T.0: the period summary opened with a «Talks about…» kept does not bring the index up to date; a change of a field does.
    [TestMethod]
    public async Task ThePeriodSummary_WhenItsSectionIsRead_DoesNotBringTheIndexUpToDate()
    {
        var (ctrl, _, first, _) = CreateCtrl(EnumRoles.Staff);
        await ctrl.LoadAsync();

        await ctrl.SelectSectionAsync(EnumAtlasSection.PeriodSummary);
        await ctrl.PeriodSummaryCtrl.SetKeywordsAsync("KNote");

        Assert.AreEqual(2, first.SelectionRequests.Count);
        Assert.IsFalse(first.SelectionRequests[0].BringIndexUpToDate, "opening the section");
        Assert.IsTrue(first.SelectionRequests[1].BringIndexUpToDate, "a field changed");
    }

    [TestMethod]
    [DataRow(DialogResult.Cancel, false)]
    [DataRow(DialogResult.No, true)]
    public async Task AiModelsNotSaved_AreAskedAbout_BeforeChoosingAnotherRepository(DialogResult answer, bool changes)
    {
        var (ctrl, _, first, second) = CreateCtrl(EnumRoles.Admin);
        await ctrl.LoadAsync();
        await ctrl.SelectSectionAsync(EnumAtlasSection.Models);
        modelsView.RefreshModelImpl = () => ctrl.ModelsCtrl.Model.LlmModel = "qwen3.5:9b";
        modelsView.ShowInfoImpl = (_, buttons) => buttons == MessageBoxButtons.YesNoCancel ? answer : DialogResult.OK;
        Assert.IsTrue(ctrl.HasPendingChanges);

        var changed = await ctrl.SelectRepositoryAsync(second.Ref);

        StringAssert.Contains(modelsView.ShownInfo.Single(), "not saved");
        Assert.AreEqual(changes, changed);
        Assert.AreEqual(changes ? second.Ref : first.Ref, ctrl.ServiceRef);
    }

    [TestMethod]
    public async Task TheNoisePolicy_IsForEveryone_AndItsChangesAreAskedAbout_BeforeChoosingAnotherRepository()
    {
        var (ctrl, _, first, second) = CreateCtrl(EnumRoles.ProjectManager);
        await ctrl.LoadAsync();
        Assert.IsTrue(ctrl.IsAvailable(EnumAtlasSection.NoisePolicy));
        await ctrl.SelectSectionAsync(EnumAtlasSection.NoisePolicy);
        Assert.AreEqual(1, first.NoiseReads);
        await ctrl.NoisePolicyCtrl.SetNoteTypeExcludedAsync(MeetingId, true);
        Assert.IsTrue(ctrl.HasPendingChanges);

        // A note saved in the editor reads everything again: the policy being edited stays.
        await ctrl.LoadAsync();
        Assert.AreEqual(1, first.NoiseReads);
        Assert.IsTrue(ctrl.NoisePolicyCtrl.IsExcluded(MeetingId));

        noiseView.ShowInfoImpl = (_, buttons) => buttons == MessageBoxButtons.YesNoCancel ? DialogResult.Cancel : DialogResult.OK;
        Assert.IsFalse(await ctrl.SelectRepositoryAsync(second.Ref));
        noiseView.ShowInfoImpl = (_, buttons) => buttons == MessageBoxButtons.YesNoCancel ? DialogResult.No : DialogResult.OK;
        Assert.IsTrue(await ctrl.SelectRepositoryAsync(second.Ref));

        Assert.AreEqual(1, second.NoiseReads);
        Assert.AreSame(second.Ref.Service, ctrl.NoisePolicyCtrl.Service);
        Assert.IsFalse(ctrl.HasPendingChanges);
    }

    [TestMethod]
    [DataRow(EnumRoles.Guest, false)]
    [DataRow(EnumRoles.Staff, true)]
    public async Task ThePeriodSummary_IsForAStaff_AndReadsItsRepository(EnumRoles role, bool available)
    {
        var (ctrl, _, first, second) = CreateCtrl(role);

        await ctrl.LoadAsync();
        await ctrl.SelectSectionAsync(EnumAtlasSection.PeriodSummary);
        await ctrl.SelectRepositoryAsync(second.Ref);

        Assert.AreEqual(available, ctrl.IsAvailable(EnumAtlasSection.PeriodSummary));
        Assert.AreEqual(available ? EnumAtlasSection.PeriodSummary : EnumAtlasSection.Personalization, ctrl.Section,
            "a section that can't be used is not shown");
        Assert.AreEqual(available ? (1, 1) : (0, 0), (first.SelectionReads, second.SelectionReads));
        Assert.AreEqual("Staff", AtlasCtrl.RoleText(EnumAtlasSection.PeriodSummary));
        StringAssert.Contains(AtlasCtrl.WhoCanUse(EnumAtlasSection.PeriodSummary), "Staff");
    }

    [TestMethod]
    [DataRow(EnumRoles.Staff, false)]
    [DataRow(EnumRoles.ProjectManager, true)]
    public async Task TheScheduledSummaries_AreForAProjectManager_AndReadItsRepository(EnumRoles role, bool available)
    {
        var (ctrl, _, first, second) = CreateCtrl(role);

        await ctrl.LoadAsync();
        await ctrl.SelectSectionAsync(EnumAtlasSection.ScheduledSummaries);
        await ctrl.SelectRepositoryAsync(second.Ref);

        Assert.AreEqual(available, ctrl.IsAvailable(EnumAtlasSection.ScheduledSummaries));
        Assert.AreEqual(available ? EnumAtlasSection.ScheduledSummaries : EnumAtlasSection.Personalization, ctrl.Section,
            "a section that can't be used is not shown");
        Assert.AreEqual(available ? (1, 1) : (0, 0), (first.ScheduleReads, second.ScheduleReads));
        if (available)
            Assert.AreSame(second.Ref.Service, ctrl.ScheduledSummariesCtrl.Service);
        Assert.AreEqual("ProjectManager", AtlasCtrl.RoleText(EnumAtlasSection.ScheduledSummaries));
        StringAssert.Contains(AtlasCtrl.WhoCanUse(EnumAtlasSection.ScheduledSummaries), "ProjectManager");
    }

    [TestMethod]
    public void KNoteInstructions_AreTheFixedRulesAndTheDefaultOnes()
    {
        var text = AtlasCtrl.KNoteInstructions(AiTaskCatalog.AssistantKey);

        StringAssert.Contains(text, AiTaskCatalog.Assistant.FixedRules);
        StringAssert.Contains(text, AiTaskCatalog.Assistant.DefaultInstructions);
        Assert.AreEqual("", AtlasCtrl.KNoteInstructions("Unknown"));
    }

    // «Proposed terms» of the glossary (5.6b).
    [TestMethod]
    public async Task AcceptProposal_AsProposed_TheNextOneIsSelected_AndEverythingIsReadAgain()
    {
        var (ctrl, _, first, _) = CreateCtrl(EnumRoles.ProjectManager);
        first.Proposals.AddRange([Proposal("QLAN"), Proposal("QLUB"), Proposal("SERNET")]);
        await ctrl.LoadAsync();
        Assert.IsFalse(ctrl.CanDecideProposal || await ctrl.AcceptProposalAsync(), "nothing selected");
        ctrl.ProposalSelected = ctrl.Proposals[1];
        var reads = first.Reads;

        Assert.IsTrue(await ctrl.AcceptProposalAsync());

        Assert.AreEqual(("qlub", null, null), (first.Accepted.Single().Key, first.Accepted.Single().Term, first.Accepted.Single().Meaning));
        CollectionAssert.AreEqual(new[] { "QLAN", "SERNET" }, ctrl.Proposals.Select(p => p.Term).ToList());
        Assert.AreEqual("SERNET", ctrl.ProposalSelected?.Term);
        Assert.AreEqual("«QLUB» is in the glossary now.", ctrl.ProposalNotice);
        Assert.AreEqual(reads + 1, first.Reads);

        Assert.IsTrue(await ctrl.DismissProposalAsync());
        Assert.AreEqual("sernet", first.Dismissed.Single());
        Assert.AreEqual("QLAN", ctrl.ProposalSelected?.Term);
        StringAssert.StartsWith(ctrl.ProposalNotice, "«SERNET» dismissed");
    }

    [TestMethod]
    public async Task EditProposal_AskedAgainUntilItIsRight_WithWhatWasWritten()
    {
        var (ctrl, view, first, _) = CreateCtrl(EnumRoles.ProjectManager);
        first.Proposals.Add(Proposal("QL-SD"));
        await ctrl.LoadAsync();
        ctrl.ProposalSelected = ctrl.Proposals[0];
        Assert.IsFalse(await ctrl.EditProposalAsync(), "cancelled");
        Assert.AreEqual(new GlossaryTermInput("QL-SD", "What QL-SD is", ""), view.TermsAsked.Single().Previous);

        var empty = new GlossaryTermInput("QL-SD", " ", "QLSD");
        var right = new GlossaryTermInput("QL-SD", "SD card interface of the QL", "QLSD, QL SD");
        view.Terms.Enqueue(empty);
        view.Terms.Enqueue(right);
        view.Terms.Enqueue(right);
        first.DecideErrors.Enqueue("Try again.");

        Assert.IsTrue(await ctrl.EditProposalAsync());

        Assert.AreEqual(empty, view.TermsAsked[2].Previous);
        Assert.AreEqual(right, view.TermsAsked[3].Previous);
        var accepted = first.Accepted.Last();
        Assert.AreEqual(("ql-sd", "QL-SD", "SD card interface of the QL", "QLSD|QL SD"),
            (accepted.Key, accepted.Term, accepted.Meaning, string.Join("|", accepted.AlsoWrittenAs)));
        Assert.AreEqual(0, ctrl.Proposals.Count);
        Assert.IsNull(ctrl.ProposalSelected);
    }

    [TestMethod]
    public async Task EditProposal_DecidedBySomebodyElse_IsSaid_AndNotAskedAgain()
    {
        var (ctrl, view, first, _) = CreateCtrl(EnumRoles.ProjectManager);
        first.Proposals.AddRange([Proposal("QLAN"), Proposal("QLUB")]);
        await ctrl.LoadAsync();
        ctrl.ProposalSelected = ctrl.Proposals[0];
        view.Terms.Enqueue(new GlossaryTermInput("QLAN", "The network", ""));
        first.Proposals.RemoveAt(0);
        first.DecideErrors.Enqueue(KntGlossaryTexts.NotThere);

        Assert.IsFalse(await ctrl.EditProposalAsync());

        Assert.AreEqual(KntGlossaryTexts.NotThere, view.LastShownInfo);
        Assert.AreEqual(1, view.TermsAsked.Count);
        Assert.AreEqual("QLUB", ctrl.Proposals.Single().Term);
    }

    [TestMethod]
    public async Task AcceptProposal_OfANameWhoseTermIsNotInTheGlossary_AsksForItsMeaning()
    {
        var (ctrl, view, first, _) = CreateCtrl(EnumRoles.ProjectManager);
        first.Proposals.AddRange([Proposal("Motorola 68008", "Motorola", needsMeaning: true), Proposal("QL", "Sinclair QL")]);
        await ctrl.LoadAsync();
        ctrl.ProposalSelected = ctrl.Proposals[0];
        view.Terms.Enqueue(new GlossaryTermInput("Motorola 68008", "Maker of processors", ""));

        Assert.IsTrue(await ctrl.AcceptProposalAsync());
        Assert.AreEqual("Maker of processors", first.Accepted.Single().Meaning);
        Assert.AreEqual("«Motorola 68008» is in the glossary now, as another way of writing «Motorola».", ctrl.ProposalNotice);

        Assert.IsTrue(await ctrl.AcceptProposalAsync());
        Assert.AreEqual(1, view.TermsAsked.Count, "its term is there: nothing to ask");
    }

    [TestMethod]
    public async Task Proposals_AStaffSeesThem_WithoutDeciding()
    {
        var (ctrl, _, first, _) = CreateCtrl(EnumRoles.Staff);
        first.Proposals.Add(Proposal("QLAN"));
        await ctrl.LoadAsync();
        ctrl.ProposalSelected = ctrl.Proposals.Single();

        Assert.IsFalse(ctrl.CanDecideProposal);
        Assert.IsFalse(await ctrl.AcceptProposalAsync() || await ctrl.EditProposalAsync() || await ctrl.DismissProposalAsync());
        Assert.AreEqual(0, first.Accepted.Count + first.Dismissed.Count);
    }
}
