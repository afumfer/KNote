using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.ClientWin.Tests;

/// <summary>
/// NoteEditorCtrl and the group «Suggested by KNote» of the Trace notes tab (KNote Atlas, stage 3b, B9-B12): nothing asked for a new
/// note; the notes of the relations added in the editor and not saved yet are left out; «Confirm ...» saves at once, through the editor
/// of relations with the other note fixed, and adds the relation as saved; «Dismiss» asks the service. The list itself is
/// NoteEditorForm's (not covered here).
/// </summary>
[TestClass]
public class NoteEditorCtrlSuggestedRelationsTests
{
    private static readonly Guid Cited = Guid.NewGuid();
    private static readonly Guid Similar = Guid.NewGuid();

    private static (NoteEditorCtrl Ctrl, FakeKntService Service, List<Guid> Asked) CreateCtrl(Action<TraceNoteEditorCtrl, FakeEditorView<TraceNoteDto>>? dialog = null)
    {
        var factoryViews = new TestFactoryViews();
        factoryViews.Registry.Register<NoteEditorCtrl, IViewNoteEditorEmbeddable<NoteExtendedDto>>(c => new FakeNoteEditorView());
        factoryViews.Registry.Register<TraceNoteEditorCtrl, IViewEditor<TraceNoteDto>>(c =>
        {
            var view = new FakeEditorView<TraceNoteDto>();
            if (dialog != null)
                view.ShowModalViewImpl = () =>
                {
                    dialog(c, view);
                    return new Result<EControllerResult>(c.ControllerState == EControllerState.Finalized ? EControllerResult.Executed : EControllerResult.Canceled);
                };
            return view;
        });
        var service = new FakeKntService { RepositoryRef = new RepositoryRef { Name = "Shared" } };
        var store = new Store(factoryViews);
        store.GrantAdmin(service);

        service.NotesFake.GetExtendedAsyncImpl = id => Task.FromResult(new Result<NoteExtendedDto>(new NoteExtendedDto
        {
            NoteId = id, Topic = "A note", FolderId = Guid.NewGuid(), Description = "", Tags = ""
        }));
        service.NotesFake.GetByIdAsyncImpl = id => Task.FromResult(new Result<NoteDto>(new NoteDto { NoteId = id, NoteNumber = 2, Topic = "Cited" }));
        service.TraceNoteTypesFake.GetAllAsyncImpl = () => Task.FromResult(new Result<List<TraceNoteTypeDto>>(new List<TraceNoteTypeDto>()));
        var asked = new List<Guid>();
        service.RelationsFake.GetSuggestedAsyncImpl = noteId =>
        {
            asked.Add(noteId);
            return Task.FromResult(new Result<NoteSuggestionsDto>(new NoteSuggestionsDto
            {
                Available = true, JobOn = true,
                Relations =
                {
                    new SuggestedRelationDto { NoteId = Cited, NoteNumber = 2, Topic = "Cited", Cites = true, Times = 1 },
                    new SuggestedRelationDto { NoteId = Similar, NoteNumber = 3, Topic = "Similar", Similarity = 0.8 }
                }
            }));
        };
        return (new NoteEditorCtrl(store), service, asked);
    }

    [TestMethod]
    public async Task ASavedNote_GetsItsSuggestions()
    {
        var (ctrl, service, asked) = CreateCtrl();
        var noteId = Guid.NewGuid();
        await ctrl.LoadModelById(service, noteId, refreshView: false);

        var result = await ctrl.GetSuggestedRelationsAsync();

        Assert.AreEqual(noteId, asked.Single());
        CollectionAssert.AreEqual(new[] { Cited, Similar }, result.Entity.Relations.Select(n => n.NoteId).ToList());
    }

    // A note created in the editor (NewExtendedAsync) comes with NoteId empty but IsNew() not set: nothing is asked for it (before, its
    // similar notes and its history gave «The note is required»).
    [TestMethod]
    public async Task ANoteCreatedInTheEditor_HasNoSuggestionsNorHistory_UntilItIsSaved()
    {
        var (ctrl, service, asked) = CreateCtrl();
        service.NotesFake.NewExtendedAsyncImpl = _ => Task.FromResult(new Result<NoteExtendedDto>(new NoteExtendedDto()));
        service.FoldersFake.GetByNumberAsyncImpl = _ => Task.FromResult(new Result<FolderDto>(new FolderDto { FolderId = Guid.NewGuid(), Name = "Home" }));
        Assert.IsTrue(await ctrl.NewModel(service));
        Assert.AreEqual(Guid.Empty, ctrl.Model.NoteId);
        Assert.IsFalse(ctrl.Model.IsNew(), "the case of the editor: only its id says it is new");

        Assert.IsNull(await ctrl.GetSuggestedRelationsAsync());
        Assert.IsNull(await ctrl.GetHistoryAsync());
        Assert.IsNull(await ctrl.ConfirmSuggestionAsync(new SuggestedRelationDto { NoteId = Cited }));
        Assert.IsFalse(await ctrl.DismissSuggestionAsync(new SuggestedRelationDto { NoteId = Cited }));
        Assert.AreEqual(0, asked.Count);
    }

    [TestMethod]
    public async Task TheRelationsNotSavedYet_LeaveTheirNotesOut()
    {
        var (ctrl, service, _) = CreateCtrl();
        await ctrl.LoadModelById(service, Guid.NewGuid(), refreshView: false);
        ctrl.Model.TraceNotesFrom.Add(new TraceNoteDto { TraceNoteId = Guid.NewGuid(), FromId = Similar, ToId = ctrl.Model.NoteId });

        var result = await ctrl.GetSuggestedRelationsAsync();

        CollectionAssert.AreEqual(new[] { Cited }, result.Entity.Relations.Select(n => n.NoteId).ToList());
    }

    [TestMethod]
    public async Task Confirm_SavesAtOnceOnThePair_AndAddsTheRelationAsSaved()
    {
        RelationConfirmDto? sent = null;
        var (ctrl, service, _) = CreateCtrl(dialog: (traceEditor, view) =>
        {
            Assert.IsTrue(traceEditor.RelatedNoteFixed);
            Assert.AreEqual(Cited, traceEditor.RelatedNoteId);
            traceEditor.Model.Order = 4;
            traceEditor.Model.Weight = 2;
            Assert.IsTrue(traceEditor.SaveModel().GetAwaiter().GetResult(), view.LastShownInfo);
        });
        await ctrl.LoadModelById(service, Guid.NewGuid(), refreshView: false);
        service.RelationsFake.ConfirmAsyncImpl = request =>
        {
            sent = request;
            return Task.FromResult(new Result<TraceNoteDto>(new TraceNoteDto
            {
                TraceNoteId = Guid.NewGuid(), FromId = request.NoteId, ToId = request.OtherNoteId, Order = request.Order, Weight = request.Weight
            }));
        };
        var line = new SuggestedRelationDto { NoteId = Cited, NoteNumber = 2, Cites = true, Times = 1 };

        var confirmed = await ctrl.ConfirmSuggestionAsync(line);

        Assert.IsNotNull(sent);
        Assert.AreEqual(ctrl.Model.NoteId, sent.NoteId);
        Assert.AreEqual(Cited, sent.OtherNoteId);
        Assert.IsTrue(sent.Outgoing, "this note cites it: from this note");
        Assert.IsTrue(sent.Mentions);
        Assert.AreEqual(4, sent.Order);
        Assert.AreEqual(2, sent.Weight);
        Assert.IsNotNull(confirmed);
        Assert.AreSame(confirmed, ctrl.Model.TraceNotesTo.Single());
        Assert.IsFalse(confirmed.IsNew());
        Assert.IsFalse(confirmed.IsDirty(), "saved: the note has nothing new to save for it");
    }

    [TestMethod]
    public async Task Confirm_OfANoteThatCitesThisOne_IsIncoming()
    {
        RelationConfirmDto? sent = null;
        var (ctrl, service, _) = CreateCtrl(dialog: (traceEditor, _) => traceEditor.SaveModel().GetAwaiter().GetResult());
        await ctrl.LoadModelById(service, Guid.NewGuid(), refreshView: false);
        service.RelationsFake.ConfirmAsyncImpl = request =>
        {
            sent = request;
            return Task.FromResult(new Result<TraceNoteDto>(new TraceNoteDto
            {
                TraceNoteId = Guid.NewGuid(), FromId = request.OtherNoteId, ToId = request.NoteId, Weight = 1
            }));
        };

        var confirmed = await ctrl.ConfirmSuggestionAsync(new SuggestedRelationDto { NoteId = Cited, CitedBy = true, Times = 1 });

        Assert.IsFalse(sent!.Outgoing);
        Assert.AreSame(confirmed, ctrl.Model.TraceNotesFrom.Single());
        Assert.AreEqual(0, ctrl.Model.TraceNotesTo.Count);
    }

    [TestMethod]
    public async Task Confirm_Refused_KeepsTheDialogOpenWithTheReason_AndAddsNothing()
    {
        var (ctrl, service, _) = CreateCtrl(dialog: (traceEditor, view) =>
        {
            Assert.IsFalse(traceEditor.SaveModel().GetAwaiter().GetResult());
            Assert.AreEqual("These notes are already related.", view.LastShownInfo);
        });
        await ctrl.LoadModelById(service, Guid.NewGuid(), refreshView: false);
        service.RelationsFake.ConfirmAsyncImpl = _ =>
        {
            var refused = new Result<TraceNoteDto>();
            refused.AddErrorMessage("These notes are already related.");
            return Task.FromResult(refused);
        };

        Assert.IsNull(await ctrl.ConfirmSuggestionAsync(new SuggestedRelationDto { NoteId = Similar, Similarity = 0.8 }));
        Assert.AreEqual(0, ctrl.Model.TraceNotesTo.Count + ctrl.Model.TraceNotesFrom.Count);
    }

    [TestMethod]
    public async Task Dismiss_AsksTheServiceForThePair()
    {
        var (ctrl, service, _) = CreateCtrl();
        await ctrl.LoadModelById(service, Guid.NewGuid(), refreshView: false);
        RelationPairDto? sent = null;
        service.RelationsFake.DismissAsyncImpl = pair =>
        {
            sent = pair;
            return Task.FromResult(new Result());
        };

        Assert.IsTrue(await ctrl.DismissSuggestionAsync(new SuggestedRelationDto { NoteId = Similar }));

        Assert.AreEqual(ctrl.Model.NoteId, sent!.NoteId);
        Assert.AreEqual(Similar, sent.OtherNoteId);
    }

    [TestMethod]
    public void TheFold_IsKeptInTheStateOfTheApp()
    {
        var (ctrl, _, _) = CreateCtrl();
        Assert.IsFalse(ctrl.SuggestedRelationsCollapsed);

        ctrl.SuggestedRelationsCollapsed = true;

        Assert.IsTrue(ctrl.Store.State.Session.SuggestedRelationsCollapsed);
    }
}
