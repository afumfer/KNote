using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Jobs;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The maintenance of the semantic index in the app (KNote Atlas, stage 3a; and, 3a.2, of the photos and the documents; and, 3b, the suggested relations): the app's engine
/// has it (A1), it runs only with Staff or higher in its repository (A5, DesktopJobHost.CannotRun) and the search shows who brings the
/// pending notes up to date instead of asking for the update (A8).
/// </summary>
[TestClass]
public class IndexMaintenanceDesktopTests
{
    [TestMethod]
    [DataRow(EnumRoles.Guest, false)]
    [DataRow(EnumRoles.Staff, true)]
    [DataRow(EnumRoles.Admin, true)]
    public void TheMaintenance_RunsInTheApp_OnlyWithStaffOrHigherInItsRepository(EnumRoles role, bool runs)
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "armando" };
        var service = new FakeKntService();
        var serviceRef = TestServiceRefFactory.CreateWithFakeService(service);
        service.RepositoryRef = serviceRef.RepositoryRef;
        store.AddServiceRef(serviceRef);
        store.Security.SetRepositoryRole(service, role);
        var maintenance = store.Jobs.Engine.Kinds.Single(k => k.Kind == JobKinds.IndexMaintenance);
        var repositoryId = service.RepositoryRef.RepositoryId;

        Assert.AreEqual(runs ? null : JobTexts.NeedsStaff, store.Jobs.Host.CannotRun(repositoryId, maintenance));
        // 3a.2: the maintenance of the photos and the documents, the same.
        var resources = store.Jobs.Engine.Kinds.Single(k => k.Kind == JobKinds.ResourcesMaintenance);
        Assert.AreEqual(runs ? null : JobTexts.NeedsStaff, store.Jobs.Host.CannotRun(repositoryId, resources));
        // Stage 3b (B6): the suggested relations, the same.
        var relations = store.Jobs.Engine.Kinds.Single(k => k.Kind == JobKinds.RelationsMaintenance);
        Assert.AreEqual(runs ? null : JobTexts.NeedsStaff, store.Jobs.Host.CannotRun(repositoryId, relations));
        // And the scheduled summaries (B18).
        var summaries = store.Jobs.Engine.Kinds.Single(k => k.Kind == JobKinds.ScheduledSummaries);
        Assert.AreEqual(runs ? null : JobTexts.NeedsStaff, store.Jobs.Host.CannotRun(repositoryId, summaries));
        Assert.IsNull(store.Jobs.Host.CannotRun(repositoryId, store.Jobs.Engine.Kinds.Single(k => k.Kind == JobKinds.IndexRefresh)),
            "the other jobs do not need it");
        Assert.AreEqual(JobTexts.NeedsStaff, store.Jobs.Host.CannotRun(Guid.NewGuid(), maintenance), "a repository that is not linked");
        service.IndexRefresher!.Nudge(service);
    }

    [TestMethod]
    public async Task WithTheMaintenance_TheSearchSaysWhoBringsTheNotesUpToDate_AndAsksForNothing()
    {
        var store = new Store(new TestFactoryViews()) { AppUserName = "jdoe" };
        var ctrl = new NotesSelectorCtrl(store);
        var service = new FakeKntService();
        service.SemanticSearchFake.SearchAsyncImpl = _ => Task.FromResult(new Result<SemanticSearchResultDto>(new SemanticSearchResultDto
        {
            PendingNotes = 3, IndexMaintainedBy = "the Server"
        }));

        await ctrl.LoadSearchEntities(service, new NotesSearchDto { TextSearch = "keyboard", Mode = EnumNotesSearchMode.Meaning }, refreshView: false);

        Assert.AreEqual(("the Server", false, 3), (ctrl.IndexMaintainedBy, ctrl.IndexBeingUpdated, ctrl.PendingNotes));
        StringAssert.Contains(SemanticIndexTexts.PendingInSearch(ctrl.PendingNotes, ctrl.NotesForFullRun, ctrl.NotesWithoutFiles, ctrl.CanRunIndex,
            ctrl.IndexBeingUpdated, ctrl.IndexMaintainedBy), "The index maintenance (the Server) brings them up to date");
    }
}
