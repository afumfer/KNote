using System.Runtime.CompilerServices;
using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using Microsoft.Extensions.AI;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The section «Extract knowledge» (RepositoryExtractionCtrl, KNote Atlas 5.2): the request with its fields; «Estimate» asks the model for
/// the concepts and searches the notes; «Review sources…» gives the notes chosen (ReviewSourcesCtrl), and «Extract» queues it with the
/// concepts and the choice of the estimate; a change of a field discards them; the fields kept for the user and the repository (not the
/// request nor the period), the ones that no longer exist left out.
/// </summary>
[TestClass]
public class RepositoryExtractionCtrlTests
{
    private static readonly AiProviderRef Recommended = new() { Alias = "Paid", Provider = EnumAiProvider.OpenAI, Model = "gpt-6-luna", ApiKey = "k" };
    private static readonly AiProviderRef Other = new() { Alias = "Local", Provider = EnumAiProvider.Ollama, Model = "qwen" };

    private static readonly ExtractionSourceDto Read1 = new() { NoteId = Guid.NewGuid(), NoteNumber = 12, Topic = "Backups", Concept = "Backups",
        Reason = EnumExtractionReason.Keywords, Keyword = "backup", IsDirect = true, Included = true, Hash = "h12" };
    private static readonly ExtractionSourceDto Read2 = new() { NoteId = Guid.NewGuid(), NoteNumber = 15, Topic = "NAS", Concept = "Backups",
        Reason = EnumExtractionReason.Cited, FromNoteNumber = 12, Included = true, Hash = "h15" };
    private static readonly ExtractionSourceDto Out = new() { NoteId = Guid.NewGuid(), NoteNumber = 20, Topic = "Old", Concept = "Backups",
        Reason = EnumExtractionReason.Keywords, Keyword = "backup", IsDirect = true, Decision = EnumSelectionDecision.Out, SelectionReason = "Trash" };

    private sealed class Fixture
    {
        public required RepositoryExtractionCtrl Ctrl { get; init; }
        public required FakeKntService Service { get; init; }
        public required Store Store { get; init; }
        public required FakeExtractionView View { get; init; }
        public List<ExtractionRequestDto> Prepared { get; } = new();
        public List<SavedExtractionDto> Saved { get; set; } = new();
        public int SavedReads { get; set; }
        public int ModelCalls { get; set; }
    }

    private static async Task<Fixture> CreateAsync(Guid? repositoryId = null, Store? store = null)
    {
        var view = new FakeExtractionView();
        if (store == null)
        {
            var factoryViews = new TestFactoryViews();
            factoryViews.Registry.Register<RepositoryExtractionCtrl, IViewExtraction>(_ => view);
            factoryViews.Registry.Register<ReviewSourcesCtrl, IViewReviewSources>(_ => new FakeReviewSourcesView());
            store = new Store(factoryViews);
            store.Settings.Ai.Providers.Add(Recommended);
            store.Settings.Ai.Providers.Add(Other);
        }
        var service = new FakeKntService { RepositoryRef = new RepositoryRef { Name = "Notes", RepositoryId = repositoryId ?? Guid.NewGuid() } };
        store.AddServiceRef(TestServiceRefFactory.CreateWithFakeService(service));
        store.Security.SetRepositoryRole(service, EnumRoles.Staff);
        service.SemanticSearchFake.GetIndexStatusAsyncImpl = () => Task.FromResult(new Result<SemanticIndexStatusDto>(new SemanticIndexStatusDto()));
        service.SummariesFake.GetStateAsyncImpl = () => Task.FromResult(new Result<SummaryStateDto>(new SummaryStateDto()));
        service.AtlasContextFake.FindGlossaryTermsAsyncImpl = _ => Task.FromResult(new Result<List<GlossaryTermDto>>(new List<GlossaryTermDto>()));
        service.AtlasContextFake.ComposeAsyncImpl = _ => Task.FromResult(new Result<AiComposedPromptDto>(new AiComposedPromptDto { Text = "" }));

        var ctrl = new RepositoryExtractionCtrl(store) { SaveSettings = () => { } };
        var fixture = new Fixture { Ctrl = ctrl, Service = service, Store = store, View = view };
        service.SummariesFake.GetSavedExtractionsAsyncImpl = () =>
        {
            fixture.SavedReads++;
            return Task.FromResult(new Result<List<SavedExtractionDto>>(fixture.Saved.ToList()));
        };
        service.SummariesFake.PrepareExtractionAsyncImpl = (request, _) =>
        {
            fixture.Prepared.Add(request);
            var prepared = new ExtractionPreparedDto
            {
                Concepts = request.Concepts,
                Sources = { Clone(Read1), Clone(Read2), Clone(Out) },
                Notes = { new PeriodNoteDto { NoteId = Read1.NoteId, NoteNumber = 12, Topic = "Backups", Text = "Every night to the NAS." } },
                KNoteNotes = 2
            };
            return Task.FromResult(new Result<ExtractionPreparedDto>(prepared));
        };
        ctrl.ChooseModel = _ => Task.FromResult((Recommended, new ResourceDescriberDto { Model = Recommended.Model, Provider = Recommended.Provider }));
        ctrl.CreateChatClient = _ => new FakeModel(() => fixture.ModelCalls++);
        await ctrl.LoadAsync(service);
        return fixture;
    }

    private static ExtractionSourceDto Clone(ExtractionSourceDto source) => new()
    {
        NoteId = source.NoteId, NoteNumber = source.NoteNumber, Topic = source.Topic, Concept = source.Concept, Reason = source.Reason,
        Keyword = source.Keyword, FromNoteNumber = source.FromNoteNumber, IsDirect = source.IsDirect, Decision = source.Decision,
        SelectionReason = source.SelectionReason, Included = source.Included, Hash = source.Hash
    };

    // Starts a run that calls no model and gives the request it was started with.
    private static Func<DocumentProcessRequestDto?> RunWithoutModel(Store store)
    {
        DocumentProcessRequestDto? started = null;
        store.DocumentProcessing.Runner = (_, _, request, _, _) =>
        {
            started = request;
            return Task.FromResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto
            {
                Kind = EnumDocumentProcessKind.Extraction, Phase = EnumDocumentProcessPhase.Completed, NoteId = Guid.NewGuid()
            }));
        };
        return () => started;
    }

    [TestMethod]
    public async Task WithoutARequest_ItCanNeitherBeEstimatedNorExtracted()
    {
        var f = await CreateAsync();

        Assert.IsFalse(f.Ctrl.CanEstimate);
        Assert.IsFalse(f.Ctrl.CanExtract);
        Assert.AreEqual("Write what you want to extract.", f.Ctrl.FieldsError);

        f.Ctrl.Request = "How are the backups made?";
        f.Ctrl.From = new DateTime(2026, 12, 1);
        f.Ctrl.To = new DateTime(2026, 11, 1);
        Assert.AreEqual("The period ends before it starts.", f.Ctrl.FieldsError);
        Assert.IsFalse(f.Ctrl.CanExtract);

        f.Ctrl.To = null;
        Assert.IsTrue(f.Ctrl.CanEstimate);
        Assert.IsTrue(f.Ctrl.CanExtract, "without an estimate too");
    }

    [TestMethod]
    public async Task Estimate_AsksTheModelForTheConcepts_SearchesTheNotes_AndSaysThem()
    {
        var f = await CreateAsync();
        f.Ctrl.Request = "How are the backups made?";
        f.Ctrl.Format = EnumExtractionFormat.Report;
        f.Ctrl.Words = 99_999;

        await f.Ctrl.EstimateAsync();

        Assert.IsNull(f.Ctrl.EstimateError, f.Ctrl.EstimateError);
        Assert.AreEqual(1, f.ModelCalls, "the plan");
        var asked = f.Prepared.Single();
        Assert.AreEqual("How are the backups made?", asked.Request);
        Assert.AreEqual(ExtractionDocument.MaxWords, asked.Words);
        Assert.IsNull(asked.SourceNoteIds, "the estimate finds them");
        CollectionAssert.AreEqual(new[] { "Backups" }, f.Ctrl.Estimate.Extraction.Concepts.Select(c => c.Name).ToList());
        StringAssert.Contains(f.Ctrl.EstimateText, "Backups");
        Assert.IsFalse(f.Ctrl.IsEstimating);
        Assert.IsTrue(f.Ctrl.CanReview);
    }

    [TestMethod]
    public async Task Extract_AfterTheEstimate_UsesItsConceptsAndTheSourcesChosen_WithoutAskingTheModelAgain()
    {
        var f = await CreateAsync();
        f.Ctrl.Request = "How are the backups made?";
        await f.Ctrl.EstimateAsync();

        // «Review sources…»: the note cited left out, the one out taken.
        f.Ctrl.RunReview = review =>
        {
            Assert.IsTrue(review.IsChecked(review.Sources.Single(s => s.NoteId == Read1.NoteId)));
            Assert.IsFalse(review.IsChecked(review.Sources.Single(s => s.NoteId == Out.NoteId)), "out: unchecked");
            review.SetChecked(Read2.NoteId, false);
            review.SetChecked(Out.NoteId, true);
            Assert.AreEqual("2 of 3 notes found will be read; KNote's own notes found, never read: 2.", review.CountText);
            review.Accept();
        };
        Assert.IsTrue(f.Ctrl.ReviewSources());
        CollectionAssert.AreEqual(new[] { Read1.NoteId, Out.NoteId }, f.Ctrl.ChosenSourceIds);
        StringAssert.Contains(f.Ctrl.EstimateText, ExtractionSectionRules.ReviewedText(2));

        var started = RunWithoutModel(f.Store);
        Assert.IsTrue(await f.Ctrl.ExtractAsync());
        await f.Store.DocumentProcessing.Completion;

        var request = started()!;
        Assert.AreEqual(EnumDocumentProcessKind.Extraction, request.Kind);
        CollectionAssert.AreEqual(new[] { "Backups" }, request.Extraction.Concepts.Select(c => c.Name).ToList(), "the estimate's");
        CollectionAssert.AreEqual(new[] { Read1.NoteId, Out.NoteId }, request.Extraction.SourceNoteIds);
        Assert.AreEqual(1, f.ModelCalls, "only the plan of the estimate");
        Assert.AreSame(f.Ctrl.ExtractionRun, f.Store.DocumentProcessing.FindExtraction(f.Service));
        Assert.IsTrue(f.Ctrl.CanOpenNote);
    }

    [TestMethod]
    public async Task AReviewCancelled_OrWithEveryBoxAsKNoteDecides_ChoosesNothing()
    {
        var f = await CreateAsync();
        f.Ctrl.Request = "How are the backups made?";
        await f.Ctrl.EstimateAsync();

        f.Ctrl.RunReview = review => review.SetChecked(Read2.NoteId, false);
        Assert.IsFalse(f.Ctrl.ReviewSources(), "cancelled");
        Assert.IsNull(f.Ctrl.ChosenSourceIds);

        f.Ctrl.RunReview = review =>
        {
            review.SetChecked(Read2.NoteId, false);
            review.SetChecked(Read2.NoteId, true);
            review.Accept();
        };
        Assert.IsTrue(f.Ctrl.ReviewSources());
        Assert.IsNull(f.Ctrl.ChosenSourceIds, "as KNote decides: the extraction finds them again");
    }

    [TestMethod]
    public async Task AChangeOfAField_DiscardsTheEstimateAndTheChoice()
    {
        var f = await CreateAsync();
        f.Ctrl.Request = "How are the backups made?";
        await f.Ctrl.EstimateAsync();
        f.Ctrl.RunReview = review =>
        {
            review.SetChecked(Read2.NoteId, false);
            review.Accept();
        };
        f.Ctrl.ReviewSources();
        Assert.IsNotNull(f.Ctrl.ChosenSourceIds);

        f.Ctrl.Format = EnumExtractionFormat.Timeline;

        Assert.IsNull(f.Ctrl.Estimate);
        Assert.IsNull(f.Ctrl.ChosenSourceIds);
        Assert.IsFalse(f.Ctrl.CanReview);
        Assert.AreEqual("", f.Ctrl.EstimateText);
        Assert.AreEqual(ExtractionSectionRules.DiscardedText("Format"), f.Ctrl.DiscardedText, "the section says why it is gone");

        // Without an estimate, «Extract» lets the AI split the request.
        var started = RunWithoutModel(f.Store);
        Assert.IsTrue(await f.Ctrl.ExtractAsync());
        await f.Store.DocumentProcessing.Completion;
        Assert.IsNull(started()!.Extraction.Concepts);
        Assert.IsNull(started()!.Extraction.SourceNoteIds);
        Assert.AreEqual(EnumExtractionFormat.Timeline, started()!.Extraction.Format);
    }

    [TestMethod]
    public async Task CancelWhileEstimating_LeavesNothing()
    {
        var f = await CreateAsync();
        f.Ctrl.Request = "How are the backups made?";
        var release = new TaskCompletionSource();
        f.Service.SummariesFake.PrepareExtractionAsyncImpl = async (_, cancellationToken) =>
        {
            await release.Task.WaitAsync(cancellationToken);
            return new Result<ExtractionPreparedDto>(new ExtractionPreparedDto());
        };

        var estimating = f.Ctrl.EstimateAsync();
        Assert.IsTrue(f.Ctrl.IsEstimating);
        Assert.IsFalse(f.Ctrl.CanExtract, "not while estimating");

        f.Ctrl.Cancel();
        await estimating;

        Assert.IsFalse(f.Ctrl.IsEstimating);
        Assert.IsNull(f.Ctrl.Estimate);
        Assert.IsNull(f.Ctrl.EstimateError);
        Assert.IsNull(f.Ctrl.DiscardedText, "the user cancelled it: nothing to explain");
        Assert.IsTrue(f.Ctrl.CanExtract);
    }

    [TestMethod]
    public async Task TheReasonOfADiscardedEstimate_IsTheFieldThatChanged_UntilTheNextEstimate()
    {
        var f = await CreateAsync();
        f.Ctrl.Request = "How are the backups made?";
        Assert.IsNull(f.Ctrl.DiscardedText, "without an estimate there is nothing to discard");

        var release = new TaskCompletionSource();
        var prepare = f.Service.SummariesFake.PrepareExtractionAsyncImpl;
        f.Service.SummariesFake.PrepareExtractionAsyncImpl = async (request, cancellationToken) =>
        {
            await release.Task.WaitAsync(cancellationToken);
            return await prepare!(request, cancellationToken);
        };
        var estimating = f.Ctrl.EstimateAsync();
        f.Ctrl.Language = "Spanish";
        await estimating;
        Assert.AreEqual(ExtractionSectionRules.DiscardedText("Language"), f.Ctrl.DiscardedText, "while estimating, too");
        Assert.IsNull(f.Ctrl.Estimate);

        f.Service.SummariesFake.PrepareExtractionAsyncImpl = prepare;
        await f.Ctrl.EstimateAsync();
        Assert.IsNotNull(f.Ctrl.Estimate);
        Assert.IsNull(f.Ctrl.DiscardedText);

        f.Ctrl.ClearSaveFolder();   // already the default: nothing changes
        Assert.IsNotNull(f.Ctrl.Estimate);
        f.Ctrl.Provider = Other;
        Assert.AreEqual(ExtractionSectionRules.DiscardedText("Model"), f.Ctrl.DiscardedText);
    }

    [TestMethod]
    public async Task TheFieldsKept_ComeBackForTheUserAndTheRepository_ButNotTheRequestNorThePeriod()
    {
        var repositoryId = Guid.NewGuid();
        var f = await CreateAsync(repositoryId);
        var work = new FolderDto { FolderId = Guid.NewGuid(), Name = "Work" };
        var searchIn = new FolderDto { FolderId = Guid.NewGuid(), Name = "IT", ParentId = work.FolderId };
        var saveIn = new FolderDto { FolderId = Guid.NewGuid(), Name = "Knowledge" };
        var folders = new[] { work, searchIn, saveIn }.ToDictionary(x => x.FolderId);
        f.Service.FoldersFake.GetByIdAsyncImpl = id => Task.FromResult(new Result<FolderDto>(folders[id]));
        var saves = 0;
        f.Ctrl.SaveSettings = () => saves++;

        f.Ctrl.Request = "How are the backups made?";
        f.Ctrl.From = new DateTime(2026, 1, 1);
        f.Ctrl.Format = EnumExtractionFormat.StudyGuide;
        f.Ctrl.Words = 800;
        f.Ctrl.Language = "Spanish";
        f.Ctrl.Provider = Other;
        f.Ctrl.ChooseFolder = selected => selected == null && f.Ctrl.SearchFolder == null ? searchIn : saveIn;
        Assert.IsTrue(await f.Ctrl.ChooseSearchFolderAsync());
        Assert.IsTrue(await f.Ctrl.ChooseSaveFolderAsync());
        Assert.AreEqual(("Work\\IT", "Knowledge"), (f.Ctrl.SearchFolderText, f.Ctrl.SaveFolderText));

        var kept = f.Store.State.Session.Extractions.Single().Parameters;
        Assert.AreEqual((EnumExtractionFormat.StudyGuide, 800, "Spanish", "Local", searchIn.FolderId, saveIn.FolderId),
            (kept.Format, kept.Words, kept.Language, kept.ProviderAlias, kept.SearchFolderId, kept.FolderId));
        Assert.AreEqual(0, saves, "kept in memory; written when it is estimated, extracted or closed");

        var request = f.Ctrl.ExtractionRequest().Extraction;
        Assert.AreEqual((searchIn.FolderId, saveIn.FolderId, new DateTime(2026, 1, 1)), (request.SearchFolderId!.Value, request.FolderId!.Value, request.From!.Value));

        // The section again, for the same user and repository.
        var again = new RepositoryExtractionCtrl(f.Store) { SaveSettings = () => { } };
        await again.LoadAsync(f.Service);
        Assert.AreEqual((EnumExtractionFormat.StudyGuide, 800, "Spanish"), (again.Format, again.Words, again.Language));
        Assert.AreSame(Other, again.Provider);
        Assert.AreEqual(("Work\\IT", "Knowledge"), (again.SearchFolderText, again.SaveFolderText));
        Assert.AreEqual(("", null), (again.Request, again.From), "of each extraction");

        f.Ctrl.Dispose();
        Assert.AreEqual(1, saves, "closed, written");
    }

    [TestMethod]
    public async Task AFolderOrModelThatNoLongerExists_IsLeftOut()
    {
        var repositoryId = Guid.NewGuid();
        var factoryViews = new TestFactoryViews();
        factoryViews.Registry.Register<RepositoryExtractionCtrl, IViewExtraction>(_ => new FakeExtractionView());
        var store = new Store(factoryViews);
        store.Settings.Ai.Providers.Add(Recommended);
        store.State.Session.Extractions.Add(new RepositoryExtractionState
        {
            RepositoryId = repositoryId,
            Parameters = new ExtractionParametersDto { ProviderAlias = "Gone", SearchFolderId = Guid.NewGuid(), Words = 10 }
        });
        var f = await CreateAsync(repositoryId, store);

        Assert.IsNull(f.Ctrl.Provider, "the recommended one");
        Assert.IsNull(f.Ctrl.SearchFolder);
        Assert.AreEqual(ExtractionSectionRules.AllFolders, f.Ctrl.SearchFolderText);
        Assert.AreEqual(ExtractionSectionRules.DefaultSaveFolder, f.Ctrl.SaveFolderText);
        Assert.AreEqual(ExtractionDocument.MinWords, f.Ctrl.Words);
    }

    // A model that answers the plan of the concepts (it streams, as the extractions ask it).
    private sealed class FakeModel(Action called) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            called();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Plan)));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            called();
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, Plan);
        }

        private const string Plan = "{\"concepts\":[{\"name\":\"Backups\",\"phrases\":[\"how the backups are made\"],\"keywords\":[\"backup\"]}]}";

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    // 5.2b (K31, K35): «Saved extractions», «Open» and «Update».
    private static SavedExtractionDto Saved(bool asWritten = true, bool withHeader = true) => new()
    {
        NoteId = Guid.NewGuid(), NoteNumber = 864, Topic = "Sinclair QL", IsAsWritten = asWritten,
        Header = !withHeader ? null : new ExtractionHeaderDto
        {
            Request = "The history of the Sinclair QL", ExtractionFormat = EnumExtractionFormat.Timeline, Words = 1500, Language = "Spanish",
            Model = "qwen", Date = new DateTime(2026, 12, 12), Concepts = new() { new() { Name = "Sinclair QL" } },
            Sources = { new() { NoteId = Read1.NoteId, NoteNumber = 12, Hash = "h12" } }
        }
    };

    [TestMethod]
    public async Task TheSavedExtractions_AreRead_AndUpdate_AsksFirst_ThenQueuesTheExtractionsOwnRequest()
    {
        var f = await CreateAsync();
        Assert.AreEqual(1, f.SavedReads, "read when the repository is loaded");
        Assert.AreEqual(0, f.Ctrl.SavedExtractions.Count);
        var asWritten = Saved();
        var noHeader = Saved(withHeader: false);
        f.Saved = new() { asWritten, noHeader };
        await f.Ctrl.LoadSavedAsync();

        Assert.AreEqual(2, f.Ctrl.SavedExtractions.Count);
        Assert.IsFalse(f.Ctrl.CanUpdateSaved, "nothing selected");
        f.Ctrl.SelectedSaved = f.Ctrl.SavedExtractions[1];
        Assert.IsTrue(f.Ctrl.CanOpenSaved);
        Assert.IsFalse(f.Ctrl.CanUpdateSaved, "without its header");

        f.Ctrl.SelectedSaved = f.Ctrl.SavedExtractions[0];
        f.Ctrl.Request = "The fields of the section are not the update's";
        f.Ctrl.Provider = Other;
        string? asked = null;
        bool? cancelByDefault = null;
        f.Ctrl.Confirm = (question, cancel) => { asked = question; cancelByDefault = cancel; return false; };
        var started = RunWithoutModel(f.Store);
        Assert.IsFalse(await f.Ctrl.UpdateSavedAsync(), "not accepted");
        Assert.AreEqual(1, f.Prepared.Count, "its notes searched again before asking");
        StringAssert.Contains(asked, "Since 2026-12-12: 1 new source.", "#15 is new: #12 was read as it is");
        StringAssert.Contains(asked, "calls to qwen", "the model of the section");
        StringAssert.Contains(asked, "Its text is replaced in #864; the current one stays in its History.");
        StringAssert.Contains(asked, "Update it?");
        Assert.IsFalse(cancelByDefault, "something changed");
        Assert.IsFalse(f.Ctrl.IsCheckingUpdate);
        Assert.IsNull(started());

        f.Ctrl.Confirm = (_, _) => true;
        Assert.IsTrue(await f.Ctrl.UpdateSavedAsync());
        await f.Store.DocumentProcessing.Completion;

        var request = started()!;
        Assert.AreEqual(Other.Alias, request.ProviderAlias, "the model of the section");
        Assert.AreEqual("Spanish", request.Language);
        Assert.AreEqual(asWritten.NoteId, request.Extraction.UpdateNoteId);
        Assert.AreEqual("The history of the Sinclair QL", request.Extraction.Request);
        Assert.AreEqual(EnumExtractionFormat.Timeline, request.Extraction.Format);
        CollectionAssert.AreEqual(new[] { "Sinclair QL" }, request.Extraction.Concepts.Select(c => c.Name).ToList());
        Assert.AreEqual(0, f.ModelCalls, "nothing planned: the concepts of the extraction");
        Assert.AreEqual(3, f.SavedReads, "read again when the run ends");
        Assert.AreEqual(asWritten.NoteId, f.Ctrl.SelectedSaved?.NoteId, "the selection kept");
    }

    [TestMethod]
    public async Task UpdateOfAnEditedExtraction_SaysItGoesToANewNote_AndTheListError_IsShown()
    {
        var f = await CreateAsync();
        f.Saved = new() { Saved(asWritten: false) };
        await f.Ctrl.LoadSavedAsync();
        f.Ctrl.SelectedSaved = f.Ctrl.SavedExtractions.Single();
        string? asked = null;
        f.Ctrl.Confirm = (question, _) => { asked = question; return false; };

        await f.Ctrl.UpdateSavedAsync();

        StringAssert.Contains(asked, "#864 was edited after KNote wrote it: it is not changed, the update goes to a new note related to it.");
        StringAssert.Contains(asked, "calls to gpt-6-luna", "the repository's recommended model");

        var denied = new Result<List<SavedExtractionDto>>();
        denied.AddErrorMessage("Access denied");
        f.Service.SummariesFake.GetSavedExtractionsAsyncImpl = () => Task.FromResult(denied);
        await f.Ctrl.LoadSavedAsync();
        Assert.AreEqual("Access denied", f.Ctrl.SavedError);
        Assert.AreEqual(1, f.Ctrl.SavedExtractions.Count, "the last list read stays");
    }

    [TestMethod]
    public async Task UpdateWithNothingChanged_SaysIt_AndCancelIsTheDefault_WithoutTheAi()
    {
        var f = await CreateAsync();
        var saved = Saved();
        saved.Header!.Sources.Add(new() { NoteId = Read2.NoteId, NoteNumber = 15, Hash = "h15" });
        f.Saved = new() { saved };
        await f.Ctrl.LoadSavedAsync();
        f.Ctrl.SelectedSaved = f.Ctrl.SavedExtractions.Single();
        string? asked = null;
        bool? cancelByDefault = null;
        f.Ctrl.Confirm = (question, cancel) => { asked = question; cancelByDefault = cancel; return false; };
        var started = RunWithoutModel(f.Store);

        Assert.IsFalse(await f.Ctrl.UpdateSavedAsync());

        StringAssert.Contains(asked, "No source changed since 2026-12-12.");
        StringAssert.Contains(asked, "Write it again anyway?");
        Assert.IsTrue(cancelByDefault, "nothing changed: Cancel is the default");
        Assert.AreEqual(0, f.ModelCalls, "the concepts of the extraction: the search without the AI");
        Assert.IsNull(started());
    }

    // 5.5b (K13): «Propose as knowledge card…».
    [TestMethod]
    public async Task ASavedExtraction_IsProposedAsACard_WithTheNameAskedUntilItIsRight()
    {
        var f = await CreateAsync();
        var saved = Saved();
        f.Saved = new() { saved, Saved(withHeader: false) };
        await f.Ctrl.LoadSavedAsync();
        var proposals = new List<KnowledgeCardProposalDto>();
        f.Service.KnowledgeFake.GetCardsAsyncImpl = () => Task.FromResult(new Result<List<KnowledgeCardInfoDto>>(new()));
        f.Service.KnowledgeFake.ProposeCardAsyncImpl = proposal =>
        {
            proposals.Add(proposal);
            var result = new Result<KnowledgeCandidateDto>();
            if (proposal.Name == "Taken")
                result.AddErrorMessage("«Taken» is proposed already.");
            else
                result.Entity = new KnowledgeCandidateDto { Name = proposal.Name };
            return Task.FromResult(result);
        };
        Assert.IsFalse(f.Ctrl.CanProposeSaved, "nothing selected");
        f.Ctrl.SelectedSaved = f.Ctrl.SavedExtractions[1];
        Assert.IsFalse(f.Ctrl.CanProposeSaved, "without its header");
        f.Ctrl.SelectedSaved = f.Ctrl.SavedExtractions[0];

        Assert.IsFalse(await f.Ctrl.ProposeSavedAsync(), "cancelled");
        Assert.AreEqual(0, proposals.Count);

        f.View.CardNamePrevious.Clear();
        foreach (var name in new[] { " ", "Taken", "Sinclair QL" })
            f.View.CardNames.Enqueue(name);
        Assert.IsTrue(await f.Ctrl.ProposeSavedAsync());

        CollectionAssert.AreEqual(new[] { null, " ", "Taken" }, f.View.CardNamePrevious, "asked again with what was written");
        CollectionAssert.AreEqual(new[] { "Taken", "Sinclair QL" }, proposals.Select(p => p.Name).ToArray());
        Assert.IsTrue(proposals.All(p => p.ExtractionNoteId == saved.NoteId));
        Assert.AreEqual(3, f.View.ShownInfo.Count);
        StringAssert.Contains(f.View.ShownInfo.Last(), "«Sinclair QL» proposed");
    }

    // 5.5c: «Add to a card…».
    [TestMethod]
    public async Task ASavedExtraction_IsAddedToTheCardChosen()
    {
        var f = await CreateAsync();
        var saved = Saved();
        f.Saved = new() { saved, Saved(withHeader: false) };
        await f.Ctrl.LoadSavedAsync();
        var cards = new List<KnowledgeCardInfoDto>();
        var card = new KnowledgeCardInfoDto { NoteId = Guid.NewGuid(), NoteNumber = 871, Name = "Sinclair QL", State = KntConst.KnowledgeActive, Header = new() };
        f.Service.KnowledgeFake.GetCardsAsyncImpl = () => Task.FromResult(new Result<List<KnowledgeCardInfoDto>>(cards));
        var asked = new List<KnowledgeAddNotesDto>();
        var error = "«Sinclair QL» has all those notes already.";
        f.Service.KnowledgeFake.AddNotesToCardAsyncImpl = add =>
        {
            asked.Add(add);
            var result = new Result<KnowledgeAddedNotesDto>();
            if (asked.Count > 1)
                result.AddErrorMessage(error);
            else
                result.Entity = new KnowledgeAddedNotesDto { Card = card, Added = 2 };
            return Task.FromResult(result);
        };
        f.Ctrl.SelectedSaved = f.Ctrl.SavedExtractions[1];
        Assert.IsFalse(f.Ctrl.CanAddSavedToCard, "without its header");
        f.Ctrl.SelectedSaved = f.Ctrl.SavedExtractions[0];

        Assert.IsFalse(await f.Ctrl.AddSavedToCardAsync());
        Assert.AreEqual(KnowledgeAddRules.NoCards, f.View.ShownInfo.Single());
        cards.Add(card);
        Assert.IsFalse(await f.Ctrl.AddSavedToCardAsync(), "cancelled");
        Assert.AreEqual(0, asked.Count);

        f.View.CardToAdd = card.NoteId;
        Assert.IsTrue(await f.Ctrl.AddSavedToCardAsync());
        Assert.AreEqual((card.NoteId, (Guid?)saved.NoteId, (string?)null), (asked[0].CardNoteId, asked[0].ExtractionNoteId, asked[0].CandidateKey));
        CollectionAssert.AreEqual(KnowledgeAddRules.NoteIds(saved), f.View.CardToAddAsked.Last().NoteIds);
        StringAssert.StartsWith(f.View.ShownInfo.Last(), "«Sinclair QL»: 2 notes added.");
        Assert.IsFalse(await f.Ctrl.AddSavedToCardAsync());
        Assert.AreEqual(error, f.View.ShownInfo.Last());
    }
}
