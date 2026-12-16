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
/// The section «Knowledge base» (RepositoryKnowledgeCtrl, KNote Atlas 5.4a): the cards as the catalog with the job line and the settings;
/// «Write now», «Update now» and «Rewrite» search the notes first (nothing queued if nothing changed), ask with what it takes and queue the
/// card; a card edited by hand is only rewritten; «New card…» asked again until it is right; «Archive» asked first.
/// </summary>
[TestClass]
public class RepositoryKnowledgeCtrlTests
{
    private static readonly AiProviderRef Recommended = new() { Alias = "Paid", Provider = EnumAiProvider.OpenAI, Model = "gpt-6-luna", ApiKey = "k" };

    private sealed class Fixture
    {
        public required RepositoryKnowledgeCtrl Ctrl { get; init; }
        public required FakeKntService Service { get; init; }
        public required Store Store { get; init; }
        public required FakeKnowledgeView View { get; init; }
        public List<KnowledgeCardInfoDto> Cards { get; } = new();
        public List<KnowledgeCardRequestDto> Prepared { get; } = new();
        public List<KnowledgeCardNewDto> Created { get; } = new();
        public List<Guid> Archived { get; } = new();
        public List<KnowledgeReviewItemDto> Review { get; } = new();
        public List<KnowledgeContradictionDto> Reviewed { get; } = new();
        public List<Guid> KeptEdited { get; } = new();
        public List<Guid> Kept { get; } = new();
        public KnowledgeCandidatesDto Candidates { get; } = new() { DetectedDate = new DateTime(2026, 12, 15, 9, 30, 0), NotesRead = 683 };
        public List<KnowledgeCandidateAcceptDto> Accepted { get; } = new();
        public List<string> Dismissed { get; } = new();
        public string? PrepareError { get; set; }
        public DocumentProcessRequestDto? Started { get; set; }
        public JobScheduledDto? JobRow { get; set; }
    }

    private static KnowledgeCardInfoDto Card(string name, int number, bool written = false, bool edited = false, bool archived = false) => new()
    {
        NoteId = Guid.NewGuid(),
        NoteNumber = number,
        Name = name,
        Classes = { "Computers" },
        State = archived ? KntConst.KnowledgeArchived : KntConst.KnowledgeActive,
        EditedByHand = edited,
        Header = new KnowledgeCardHeaderDto { Name = name, Date = written ? new DateTime(2026, 12, 14, 16, 45, 0) : null, Model = written ? "m" : null }
    };

    private static async Task<Fixture> CreateAsync(params KnowledgeCardInfoDto[] cards)
    {
        var view = new FakeKnowledgeView();
        var factoryViews = new TestFactoryViews();
        factoryViews.Registry.Register<RepositoryKnowledgeCtrl, IViewKnowledge>(_ => view);
        var store = new Store(factoryViews);
        store.Settings.Ai.Providers.Add(Recommended);
        var service = new FakeKntService { RepositoryRef = new RepositoryRef { Name = "Notes", RepositoryId = Guid.NewGuid() } };
        store.AddServiceRef(TestServiceRefFactory.CreateWithFakeService(service));
        store.Security.SetRepositoryRole(service, EnumRoles.ProjectManager);
        service.SemanticSearchFake.GetIndexStatusAsyncImpl = () => Task.FromResult(new Result<SemanticIndexStatusDto>(new SemanticIndexStatusDto()));
        service.SummariesFake.GetStateAsyncImpl = () => Task.FromResult(new Result<SummaryStateDto>(new SummaryStateDto()));
        service.AtlasContextFake.FindGlossaryTermsAsyncImpl = _ => Task.FromResult(new Result<List<GlossaryTermDto>>(new List<GlossaryTermDto>()));
        service.AtlasContextFake.ComposeAsyncImpl = _ => Task.FromResult(new Result<AiComposedPromptDto>(new AiComposedPromptDto { Text = "" }));

        var ctrl = new RepositoryKnowledgeCtrl(store);
        var f = new Fixture { Ctrl = ctrl, Service = service, Store = store, View = view };
        f.Cards.AddRange(cards);
        service.KnowledgeFake.GetBaseAsyncImpl = () => Task.FromResult(new Result<KnowledgeBaseDto>(new KnowledgeBaseDto
        {
            Cards = f.Cards.ToList(), ProfileClasses = { "Computers" }, Settings = new KnowledgeSettingsDto { Language = "Spanish" },
            CatalogNoteId = Guid.NewGuid(), CatalogNoteNumber = 900
        }));
        service.KnowledgeFake.PrepareCardAsyncImpl = (request, _) =>
        {
            f.Prepared.Add(request);
            var result = new Result<KnowledgeCardPreparedDto>();
            if (f.PrepareError != null)
            {
                result.AddErrorMessage(f.PrepareError);
                return Task.FromResult(result);
            }
            result.Entity = new KnowledgeCardPreparedDto
            {
                Card = f.Cards.Single(c => c.NoteId == request.NoteId),
                Settings = new KnowledgeSettingsDto(),
                Sources = new ExtractionPreparedDto
                {
                    Notes = { new PeriodNoteDto { NoteId = Guid.NewGuid(), NoteNumber = 12, Topic = "QL", Text = "The Sinclair QL was a computer." } }
                }
            };
            return Task.FromResult(result);
        };
        service.KnowledgeFake.CreateCardAsyncImpl = card =>
        {
            f.Created.Add(card);
            var created = Card(card.Name, 50);
            f.Cards.Add(created);
            return Task.FromResult(new Result<NoteDto>(new NoteDto { NoteId = created.NoteId, NoteNumber = 50, Topic = card.Name }));
        };
        service.KnowledgeFake.ArchiveCardAsyncImpl = id =>
        {
            f.Archived.Add(id);
            return Task.FromResult(new Result<KnowledgeCardInfoDto>(f.Cards.Single(c => c.NoteId == id)));
        };
        service.KnowledgeFake.GetCardsToReviewAsyncImpl = () => Task.FromResult(new Result<List<KnowledgeReviewItemDto>>(f.Review.ToList()));
        service.KnowledgeFake.MarkContradictionReviewedAsyncImpl = contradiction =>
        {
            f.Reviewed.Add(contradiction);
            f.Review.RemoveAll(i => i.Hash == contradiction.Hash);
            return Task.FromResult(new Result<KnowledgeCardInfoDto>(f.Cards.Single(c => c.NoteId == contradiction.NoteId)));
        };
        service.KnowledgeFake.KeepEditedCardAsyncImpl = id =>
        {
            f.KeptEdited.Add(id);
            return Task.FromResult(new Result<KnowledgeCardInfoDto>(f.Cards.Single(c => c.NoteId == id)));
        };
        service.KnowledgeFake.KeepCardAsyncImpl = id =>
        {
            f.Kept.Add(id);
            return Task.FromResult(new Result<KnowledgeCardInfoDto>(f.Cards.Single(c => c.NoteId == id)));
        };
        Result<KnowledgeCandidatesDto> CandidatesLeft() => new(new KnowledgeCandidatesDto
        {
            DetectedDate = f.Candidates.DetectedDate, NotesRead = f.Candidates.NotesRead, Candidates = f.Candidates.Candidates.ToList()
        });
        Result<T> NotThere<T>()
        {
            var result = new Result<T>();
            result.AddErrorMessage(KntKnowledgeCandidateTexts.NotThere);
            return result;
        }
        service.KnowledgeFake.GetCandidatesAsyncImpl = () => Task.FromResult(CandidatesLeft());
        service.KnowledgeFake.AcceptCandidateAsyncImpl = accept =>
        {
            f.Accepted.Add(accept);
            if (f.Candidates.Candidates.RemoveAll(c => c.Key == accept.Key) == 0)
                return Task.FromResult(NotThere<NoteDto>());
            var created = Card(accept.Name, 51);
            f.Cards.Add(created);
            return Task.FromResult(new Result<NoteDto>(new NoteDto { NoteId = created.NoteId, NoteNumber = 51, Topic = accept.Name }));
        };
        service.KnowledgeFake.DismissCandidateAsyncImpl = key =>
        {
            f.Dismissed.Add(key);
            return Task.FromResult(f.Candidates.Candidates.RemoveAll(c => c.Key == key) == 0 ? NotThere<KnowledgeCandidatesDto>() : CandidatesLeft());
        };
        store.DocumentProcessing.Runner = (_, _, request, _, _) =>
        {
            f.Started = request;
            return Task.FromResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto
            {
                Kind = EnumDocumentProcessKind.KnowledgeCard, Phase = EnumDocumentProcessPhase.Completed, NoteId = request.KnowledgeCard.NoteId
            }));
        };
        ctrl.ChooseModel = _ => Task.FromResult((Recommended, new ResourceDescriberDto { Model = Recommended.Model, Provider = Recommended.Provider }));
        ctrl.ReadJobRow = _ => Task.FromResult(f.JobRow!);
        await ctrl.LoadAsync(service);
        return f;
    }

    [TestMethod]
    public async Task Load_TheCardsAsTheCatalog_TheJobLine_AndTheSettings()
    {
        var f = await CreateAsync(Card("Sinclair QL", 1, written: true), Card("Old", 2, archived: true));

        CollectionAssert.AreEqual(new[] { "Computers:Sinclair QL", "Archived:Old" }, f.Ctrl.Rows.Select(r => $"{r.Group}:{r.Card.Name}").ToArray());
        Assert.AreEqual("2 cards · 1 archived", f.Ctrl.Summary);
        StringAssert.Contains(f.Ctrl.JobLine, "is off");
        Assert.AreEqual("Spanish", f.Ctrl.Settings!.Language);
        Assert.IsTrue(f.Ctrl.CanOpenCatalog);
        Assert.IsNull(f.Ctrl.LoadError);
    }

    [TestMethod]
    public async Task WriteNow_SearchesFirst_AsksWithWhatItTakes_ThenQueuesTheCard()
    {
        var card = Card("Sinclair QL", 1);
        var f = await CreateAsync(card);
        f.Ctrl.Selected = f.Ctrl.Rows.Single().Card;
        Assert.AreEqual(KnowledgeSectionRules.WriteNow, f.Ctrl.WriteLabel);

        var queued = await f.Ctrl.WriteAsync(rewrite: false);

        Assert.IsTrue(queued);
        Assert.AreEqual(card.NoteId, f.Prepared.Single().NoteId, "searched first, without the AI");
        var asked = f.View.Asked.Single();
        StringAssert.StartsWith(asked.Question, "Write now: «Sinclair QL»?");
        StringAssert.Contains(asked.Question, "1 note to read");
        Assert.IsFalse(asked.CancelByDefault);
        for (var i = 0; i < 100 && f.Started == null; i++)
            await Task.Delay(10);
        Assert.AreEqual(EnumDocumentProcessKind.KnowledgeCard, f.Started!.Kind);
        Assert.AreEqual(card.NoteId, f.Started.KnowledgeCard.NoteId);
        Assert.IsFalse(f.Started.KnowledgeCard.Rewrite);
    }

    [TestMethod]
    public async Task UpdateNow_NothingChanged_SaysIt_AndQueuesNothing()
    {
        var f = await CreateAsync(Card("Sinclair QL", 1, written: true));
        f.Ctrl.Selected = f.Ctrl.Rows.Single().Card;
        f.PrepareError = "Nothing changed since 2026-12-14 16:45: «Sinclair QL» is up to date. «Rewrite» writes it again from all its notes.";
        Assert.AreEqual(KnowledgeSectionRules.UpdateNow, f.Ctrl.WriteLabel);

        var queued = await f.Ctrl.WriteAsync(rewrite: false);

        Assert.IsFalse(queued);
        StringAssert.Contains(f.Ctrl.Notice, "is up to date");
        Assert.AreEqual(0, f.View.Asked.Count);
        Assert.IsNull(f.Started);
    }

    [TestMethod]
    public async Task ACardEditedByHand_OnlyRewrite_AskedWithCancelByDefault()
    {
        var f = await CreateAsync(Card("Sinclair QL", 1, written: true, edited: true));
        f.Ctrl.Selected = f.Ctrl.Rows.Single().Card;

        var updated = await f.Ctrl.WriteAsync(rewrite: false);
        var notice = f.Ctrl.Notice;
        f.View.Answer = false;
        var rewritten = await f.Ctrl.WriteAsync(rewrite: true);

        Assert.IsFalse(updated);
        StringAssert.Contains(notice, "edited by hand");
        Assert.IsTrue(f.Prepared.Single().Rewrite, "only «Rewrite» searched");
        Assert.IsFalse(rewritten, "Cancel");
        var asked = f.View.Asked.Single();
        Assert.AreEqual(KnowledgeSectionRules.Rewrite, asked.Caption);
        StringAssert.Contains(asked.Question, "The changes made by hand");
        Assert.IsTrue(asked.CancelByDefault);
        Assert.IsNull(f.Started);
    }

    [TestMethod]
    public async Task NewCard_AskedAgainUntilItIsRight_ThenCreatedAndSelected()
    {
        var f = await CreateAsync(Card("Sinclair QL", 1));
        var wrong = new KnowledgeNewCardInput("sinclair ql", new List<string> { "Computers" }, "", "");
        var right = new KnowledgeNewCardInput("Minerva", new List<string> { "Computers" }, "Operating systems", "#12, #34");
        f.View.NewCards.Enqueue(wrong);
        f.View.NewCards.Enqueue(right);

        var created = await f.Ctrl.NewCardAsync();

        Assert.IsTrue(created);
        StringAssert.Contains(f.View.ShownInfo.Single(), "There is a card «Sinclair QL» already");
        Assert.AreSame(wrong, f.View.NewCardPrevious[1], "asked again with what was written");
        var card = f.Created.Single();
        Assert.AreEqual("Minerva", card.Name);
        CollectionAssert.AreEqual(new[] { "Computers", "Operating systems" }, card.Classes);
        CollectionAssert.AreEqual(new[] { 12, 34 }, card.StartNoteNumbers);
        Assert.AreEqual("Minerva", f.Ctrl.Selected?.Name);
        StringAssert.Contains(f.Ctrl.Notice, "«Minerva» created");
    }

    [TestMethod]
    public async Task Archive_AskedFirst()
    {
        var card = Card("Sinclair QL", 1, written: true);
        var f = await CreateAsync(card);
        f.Ctrl.Selected = f.Ctrl.Rows.Single().Card;
        f.View.Answer = false;

        var refused = await f.Ctrl.ArchiveOrReactivateAsync();
        f.View.Answer = true;
        var archived = await f.Ctrl.ArchiveOrReactivateAsync();

        Assert.IsFalse(refused);
        Assert.IsTrue(archived);
        Assert.AreEqual(2, f.View.Asked.Count);
        StringAssert.StartsWith(f.View.Asked[0].Question, "Archive «Sinclair QL»?");
        CollectionAssert.AreEqual(new[] { card.NoteId }, f.Archived);
    }

    [TestMethod]
    public async Task TheJobOn_ItsLastRun()
    {
        var f = await CreateAsync();
        f.JobRow = new JobScheduledDto
        {
            Kind = JobKinds.KnowledgeMaintenance, RunsHere = true, Settings = new JobSettingsDto { Kind = JobKinds.KnowledgeMaintenance, Enabled = true },
            LastRun = new JobRunDto { Started = DateTime.UtcNow, Result = EnumJobRunResult.Done, Message = "1 card updated" }
        };

        await f.Ctrl.RefreshAsync();

        StringAssert.Contains(f.Ctrl.JobLine, "is on · last run: ");
        StringAssert.Contains(f.Ctrl.JobLine, "Done: 1 card updated");
        Assert.AreEqual(KnowledgeSectionRules.NoCards, f.Ctrl.Summary);
    }

    [TestMethod]
    public async Task ACardSavedInAnEditor_TheListReadAgain_AnotherNoteDoesNothing()
    {
        var card = Card("Minerva", 1, written: true);
        var f = await CreateAsync(card);
        card.Classes = new List<string> { "Operating systems" };

        f.Store.Events.Publish(new EntitySaved<NoteExtendedDto>(new NoteExtendedDto { NoteId = Guid.NewGuid() }));
        await Task.Delay(200);
        Assert.AreEqual("Computers:Minerva", Rows(f), "another note: the list is not read again");

        f.Store.Events.Publish(new EntitySaved<NoteExtendedDto>(new NoteExtendedDto { NoteId = card.NoteId }));
        for (var i = 0; i < 100 && Rows(f) != "Operating systems:Minerva"; i++)
            await Task.Delay(20);

        Assert.AreEqual("Operating systems:Minerva", Rows(f));
    }

    private static KnowledgeReviewItemDto ReviewItem(KnowledgeCardInfoDto card, EnumKnowledgeReviewKind kind, string text = null, params int[] notes) => new()
    {
        NoteId = card.NoteId, NoteNumber = card.NoteNumber, Name = card.Name, Kind = kind, Text = text, Hash = text == null ? null : $"h{text.Length}",
        Notes = notes.ToList(), Since = kind == EnumKnowledgeReviewKind.ArchiveProposal ? new DateTime(2025, 11, 2) : null
    };

    [TestMethod]
    public async Task ToReview_ReadWithTheList_AContradictionMarkedAsReviewed_LeavesIt()
    {
        var card = Card("Minerva", 874, written: true);
        var f = await CreateAsync(card);
        f.Review.Add(ReviewItem(card, EnumKnowledgeReviewKind.Contradiction, "25 £ (#590) or 40 £ (#612).", 590, 612));
        f.Review.Add(ReviewItem(card, EnumKnowledgeReviewKind.ArchiveProposal));
        await f.Ctrl.RefreshAsync();
        Assert.AreEqual("1 contradiction · 1 proposal to archive", f.Ctrl.ReviewSummary);

        f.Ctrl.ReviewSelected = f.Ctrl.ReviewItems[0];
        var hash = f.Ctrl.ReviewSelected.Hash;
        Assert.IsTrue(f.Ctrl.CanMarkReviewed);
        Assert.IsFalse(f.Ctrl.CanKeepEdited);
        Assert.IsFalse(f.Ctrl.CanArchiveOrKeep);
        CollectionAssert.AreEqual(new[] { 590, 612 }, f.Ctrl.ReviewNotes);
        f.View.ReviewComment = null;
        Assert.IsFalse(await f.Ctrl.MarkReviewedAsync(), "cancelled");
        Assert.AreEqual(0, f.Reviewed.Count);

        f.View.ReviewComment = "Two prices at two dates.";
        var marked = await f.Ctrl.MarkReviewedAsync();

        Assert.IsTrue(marked);
        Assert.AreEqual(2, f.View.ReviewCommentAsked.Count);
        Assert.AreEqual(hash, f.Reviewed.Single().Hash);
        Assert.AreEqual("Two prices at two dates.", f.Reviewed.Single().Comment);
        Assert.AreEqual(card.NoteId, f.Reviewed.Single().NoteId);
        Assert.AreEqual(EnumKnowledgeReviewKind.ArchiveProposal, f.Ctrl.ReviewItems.Single().Kind, "read again");
        Assert.IsNull(f.Ctrl.ReviewSelected, "the item is gone");
    }

    [TestMethod]
    public async Task ACardEditedByHand_KeepAsEdited_Asked_OrRewrite_AsTheList()
    {
        var card = Card("QLNET", 875, written: true, edited: true);
        var f = await CreateAsync(card);
        f.Review.Add(ReviewItem(card, EnumKnowledgeReviewKind.EditedByHand));
        await f.Ctrl.RefreshAsync();
        f.Ctrl.ReviewSelected = f.Ctrl.ReviewItems.Single();
        Assert.IsTrue(f.Ctrl.CanKeepEdited);
        Assert.AreEqual(0, f.Ctrl.ReviewNotes.Count);

        f.View.Answer = false;
        Assert.IsFalse(await f.Ctrl.KeepEditedAsync());
        f.View.Answer = true;
        Assert.IsTrue(await f.Ctrl.KeepEditedAsync());
        CollectionAssert.AreEqual(new[] { card.NoteId }, f.KeptEdited);
        StringAssert.StartsWith(f.View.Asked[0].Question, "Keep «QLNET» as it was edited?");

        f.Ctrl.ReviewSelected = f.Ctrl.ReviewItems.Single();
        f.View.Answer = false;
        await f.Ctrl.RewriteReviewedAsync();
        Assert.AreEqual(card.NoteId, f.Ctrl.Selected?.NoteId, "its card selected in the list");
        Assert.IsTrue(f.Prepared.Single().Rewrite);
        Assert.AreEqual(KnowledgeSectionRules.Rewrite, f.View.Asked.Last().Caption);
    }

    [TestMethod]
    public async Task AProposalToArchive_Archive_OrKeep_BothAsked()
    {
        var card = Card("Minerva", 874, written: true);
        var f = await CreateAsync(card);
        f.Review.Add(ReviewItem(card, EnumKnowledgeReviewKind.ArchiveProposal));
        await f.Ctrl.RefreshAsync();
        f.Ctrl.ReviewSelected = f.Ctrl.ReviewItems.Single();
        Assert.IsTrue(f.Ctrl.CanArchiveOrKeep);

        Assert.IsTrue(await f.Ctrl.KeepAsync());
        f.Ctrl.ReviewSelected = f.Ctrl.ReviewItems.Single();
        Assert.IsTrue(await f.Ctrl.ArchiveReviewedAsync());

        CollectionAssert.AreEqual(new[] { card.NoteId }, f.Kept);
        CollectionAssert.AreEqual(new[] { card.NoteId }, f.Archived);
        StringAssert.StartsWith(f.View.Asked[0].Question, "Keep «Minerva» active?");
        StringAssert.StartsWith(f.View.Asked[1].Question, "Archive «Minerva»?");
    }

    private static KnowledgeCandidateDto Candidate(string name) => new()
    {
        Key = name.ToLowerInvariant(), Name = name, Source = EnumKnowledgeCandidateSource.Name, Notes = 9, Folders = 3, NoteIds = { Guid.NewGuid() },
        Samples = { new AtlasNoteRefDto { NoteId = Guid.NewGuid(), NoteNumber = 12, Topic = name } }
    };

    [TestMethod]
    public async Task ACandidateAccepted_AskedUntilItIsRight_ItsCardIsSelected_AndItLeavesTheList()
    {
        var f = await CreateAsync(Card("Intel", 5));
        f.Candidates.Candidates.AddRange([Candidate("Motorola"), Candidate("Minerva")]);
        await f.Ctrl.RefreshAsync();
        Assert.AreEqual("2 candidates · last search 2026-12-15 09:30, 683 notes read", f.Ctrl.CandidatesSummary);
        Assert.IsFalse(f.Ctrl.CanAcceptCandidate, "nothing selected");
        Assert.IsFalse(await f.Ctrl.AcceptCandidateAsync());
        f.Ctrl.CandidateSelected = f.Ctrl.Candidates.Candidates[0];
        CollectionAssert.AreEqual(new[] { 12 }, f.Ctrl.CandidateNotes.Select(n => n.NoteNumber).ToArray());

        Assert.IsFalse(await f.Ctrl.AcceptCandidateAsync(), "cancelled");
        Assert.AreEqual(0, f.Accepted.Count);

        var wrong = new KnowledgeNewCardInput("intel", new(), "", "");
        f.View.NewCards.Enqueue(wrong);
        f.View.NewCards.Enqueue(new KnowledgeNewCardInput("Motorola Inc", new() { "Computers" }, "Company", ""));
        Assert.IsTrue(await f.Ctrl.AcceptCandidateAsync());

        StringAssert.Contains(f.View.ShownInfo.Single(), "Intel");
        Assert.AreSame(wrong, f.View.NewCardPrevious.Last(), "asked again with what was written");
        var accepted = f.Accepted.Single();
        Assert.AreEqual(("motorola", "Motorola Inc", "Computers,Company"), (accepted.Key, accepted.Name, string.Join(",", accepted.Classes)));
        Assert.AreEqual(0, f.Created.Count, "not as a new card: the candidate gives its notes");
        Assert.AreEqual("Motorola Inc", f.Ctrl.Selected?.Name);
        StringAssert.Contains(f.Ctrl.Notice, KnowledgeSectionRules.WriteNow);
        Assert.AreEqual("Minerva", f.Ctrl.Candidates.Candidates.Single().Name);
        Assert.IsNull(f.Ctrl.CandidateSelected);
    }

    [TestMethod]
    public async Task ACandidateDecidedBySomebodyElse_IsSaid_AndTheListIsReadAgain()
    {
        var f = await CreateAsync();
        f.Candidates.Candidates.Add(Candidate("Motorola"));
        await f.Ctrl.RefreshAsync();
        f.Ctrl.CandidateSelected = f.Ctrl.Candidates.Candidates.Single();
        f.Candidates.Candidates.Clear();
        f.View.NewCards.Enqueue(new KnowledgeNewCardInput("Motorola", new(), "", ""));

        Assert.IsFalse(await f.Ctrl.AcceptCandidateAsync());

        Assert.AreEqual(KntKnowledgeCandidateTexts.NotThere, f.View.ShownInfo.Single());
        Assert.AreEqual(1, f.View.AcceptAsked.Count, "not asked again");
        Assert.AreEqual(0, f.Ctrl.Candidates.Candidates.Count);
    }

    // 5.5c: «Add to a card…».
    [TestMethod]
    public async Task ACandidateAddedToACard_TheCardChosenIsSelected_AndItLeavesTheList()
    {
        var card = Card("Motorola", 5, written: true);
        var f = await CreateAsync(card, Card("Intel", 6));
        f.Candidates.Candidates.AddRange([Candidate("Motorola 68008"), Candidate("Minerva")]);
        await f.Ctrl.RefreshAsync();
        Assert.IsFalse(await f.Ctrl.AddCandidateToCardAsync(), "nothing selected");
        var candidate = f.Ctrl.Candidates.Candidates[0];
        f.Ctrl.CandidateSelected = candidate;
        var asked = new List<KnowledgeAddNotesDto>();
        f.Service.KnowledgeFake.AddNotesToCardAsyncImpl = add =>
        {
            asked.Add(add);
            f.Candidates.Candidates.RemoveAll(c => c.Key == add.CandidateKey);
            return Task.FromResult(new Result<KnowledgeAddedNotesDto>(new KnowledgeAddedNotesDto { Card = card, Added = 1 }));
        };

        Assert.IsFalse(await f.Ctrl.AddCandidateToCardAsync(), "cancelled");
        Assert.AreEqual(0, asked.Count);

        f.View.CardToAdd = card.NoteId;
        Assert.IsTrue(await f.Ctrl.AddCandidateToCardAsync());

        Assert.AreEqual((card.NoteId, candidate.Key, (Guid?)null), (asked.Single().CardNoteId, asked.Single().CandidateKey, asked.Single().ExtractionNoteId));
        var input = f.View.CardToAddAsked.Last();
        CollectionAssert.AreEqual(candidate.NoteIds, input.NoteIds);
        Assert.AreEqual("Motorola", KnowledgeAddRules.ProposedCard(input.Name, input.NoteIds, input.Cards)?.Name);
        Assert.AreEqual("Motorola", f.Ctrl.Selected?.Name);
        StringAssert.StartsWith(f.Ctrl.Notice, "«Motorola»: 1 note added.");
        Assert.IsTrue(input.OffersVariant);
        Assert.IsFalse(asked.Single().ProposeVariant, "only if it is checked");
        Assert.AreEqual("Minerva", f.Ctrl.Candidates.Candidates.Single().Name);
    }

    // 5.6b: the box of the name.
    [TestMethod]
    public async Task ACandidateAddedToACard_WithItsNameProposedForTheGlossary_ItIsSaid()
    {
        var card = Card("Motorola", 5, written: true);
        var f = await CreateAsync(card);
        f.Candidates.Candidates.Add(Candidate("Motorola 68008"));
        await f.Ctrl.RefreshAsync();
        f.Ctrl.CandidateSelected = f.Ctrl.Candidates.Candidates.Single();
        var asked = new List<KnowledgeAddNotesDto>();
        f.Service.KnowledgeFake.AddNotesToCardAsyncImpl = add =>
        {
            asked.Add(add);
            return Task.FromResult(new Result<KnowledgeAddedNotesDto>(new KnowledgeAddedNotesDto { Card = card, Added = 1, VariantProposed = true }));
        };
        f.View.CardToAdd = card.NoteId;
        f.View.ProposeVariant = true;

        Assert.IsTrue(await f.Ctrl.AddCandidateToCardAsync());

        Assert.IsTrue(asked.Single().ProposeVariant);
        StringAssert.EndsWith(f.Ctrl.Notice, "«Motorola 68008» waits in «Proposed terms» of the glossary.");
    }

    [TestMethod]
    public async Task AddToACard_WithoutActiveCards_IsSaid_AndAnErrorReadsTheListAgain()
    {
        var archived = Card("Motorola", 5, written: true, archived: true);
        var f = await CreateAsync(archived);
        f.Candidates.Candidates.Add(Candidate("Motorola 68008"));
        await f.Ctrl.RefreshAsync();
        f.Ctrl.CandidateSelected = f.Ctrl.Candidates.Candidates.Single();

        Assert.IsFalse(await f.Ctrl.AddCandidateToCardAsync());
        Assert.AreEqual(KnowledgeAddRules.NoCards, f.View.ShownInfo.Single());
        Assert.AreEqual(0, f.View.CardToAddAsked.Count);

        var intel = Card("Intel", 6);
        f.Cards.Add(intel);
        await f.Ctrl.RefreshAsync();
        f.View.CardToAdd = intel.NoteId;
        f.Candidates.Candidates.Clear();
        f.Service.KnowledgeFake.AddNotesToCardAsyncImpl = _ =>
        {
            var result = new Result<KnowledgeAddedNotesDto>();
            result.AddErrorMessage(KntKnowledgeCandidateTexts.NotThere);
            return Task.FromResult(result);
        };
        Assert.IsFalse(await f.Ctrl.AddCandidateToCardAsync());
        Assert.AreEqual(KntKnowledgeCandidateTexts.NotThere, f.View.ShownInfo.Last());
        Assert.AreEqual(0, f.Ctrl.Candidates.Candidates.Count);
    }

    [TestMethod]
    public async Task ACandidateDismissed_AskedWithCancelByDefault()
    {
        var f = await CreateAsync();
        f.Candidates.Candidates.AddRange([Candidate("Motorola"), Candidate("Minerva")]);
        await f.Ctrl.RefreshAsync();
        f.Ctrl.CandidateSelected = f.Ctrl.Candidates.Candidates[0];

        f.View.Answer = false;
        Assert.IsFalse(await f.Ctrl.DismissCandidateAsync());
        Assert.AreEqual(0, f.Dismissed.Count);
        Assert.IsTrue(f.View.Asked.Single().CancelByDefault);
        StringAssert.StartsWith(f.View.Asked.Single().Question, "Dismiss «Motorola»?");

        f.View.Answer = true;
        Assert.IsTrue(await f.Ctrl.DismissCandidateAsync());
        CollectionAssert.AreEqual(new[] { "motorola" }, f.Dismissed);
        Assert.AreEqual("Minerva", f.Ctrl.Candidates.Candidates.Single().Name);
        Assert.IsNull(f.Ctrl.CandidateSelected);
    }

    [TestMethod]
    public async Task ACandidateOfAnExtraction_OpensIt_AndTheOnesThatCantBeRead_LeaveTheCards()
    {
        var f = await CreateAsync(Card("Intel", 5));
        var proposed = Candidate("Networks");
        proposed.Source = EnumKnowledgeCandidateSource.Extraction;
        proposed.ExtractionNoteId = Guid.NewGuid();
        f.Candidates.Candidates.AddRange([proposed, Candidate("Motorola")]);
        await f.Ctrl.RefreshAsync();
        var opened = new List<Guid>();
        f.Ctrl.OpenNote = id => { opened.Add(id); return Task.CompletedTask; };

        f.Ctrl.CandidateSelected = f.Ctrl.Candidates.Candidates[1];
        Assert.IsFalse(f.Ctrl.CanOpenExtraction);
        f.Ctrl.CandidateSelected = f.Ctrl.Candidates.Candidates[0];
        Assert.IsTrue(f.Ctrl.CanOpenExtraction);
        await f.Ctrl.OpenExtractionAsync();
        CollectionAssert.AreEqual(new[] { proposed.ExtractionNoteId.Value }, opened);

        f.Service.KnowledgeFake.GetCandidatesAsyncImpl = () => throw new InvalidOperationException("broken");
        await f.Ctrl.RefreshAsync();
        Assert.IsNull(f.Ctrl.LoadError);
        Assert.AreEqual(1, f.Ctrl.Base.Cards.Count);
    }

    private static string Rows(Fixture f) => string.Join("|", f.Ctrl.Rows.Select(r => $"{r.Group}:{r.Card.Name}"));
}
