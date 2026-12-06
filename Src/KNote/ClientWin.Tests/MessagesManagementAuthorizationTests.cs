using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Tests.Helpers;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.ServicesCommands;

namespace KNote.ClientWin.Tests;

/// <summary>
/// MessagesManagementCtrl runs on timers (reopening PostIts, processing alarms): it only processes the
/// repositories where the user's role allows it, and skips the rest without a word.
/// </summary>
[TestClass]
public class MessagesManagementAuthorizationTests
{
    [TestMethod]
    public void RepositoriesAuthorizedFor_KeepsOnlyTheRepositoriesWhereTheRoleAllowsIt()
    {
        var store = new Store(new TestFactoryViews());
        var staffService = new FakeKntService();
        var guestService = new FakeKntService();
        var staffRepository = TestServiceRefFactory.CreateWithFakeService(staffService);
        var guestRepository = TestServiceRefFactory.CreateWithFakeService(guestService);
        store.AddServiceRef(staffRepository);
        store.AddServiceRef(guestRepository);
        store.Security.SetRepositoryRole(staffService, EnumRoles.Staff);
        store.Security.SetRepositoryRole(guestService, EnumRoles.Guest);

        var ctrl = new MessagesManagementCtrl(store);

        CollectionAssert.AreEqual(new[] { staffRepository }, ctrl.RepositoriesAuthorizedFor(typeof(PostItEditorCtrl)));
        CollectionAssert.AreEqual(new[] { staffRepository }, ctrl.RepositoriesAuthorizedFor(typeof(KntNotesGetAlarmNotesIdAsyncCommand)));
        Assert.AreEqual(2, ctrl.RepositoriesAuthorizedFor(typeof(NoteEditorCtrl)).Count, "Reading notes is open to a Guest.");
    }

    // T51: the Application info alarms are consumed as the web app does (each one to a single consumer, noted by the Service); the others, as always.
    [TestMethod]
    public async Task DueNoteIds_TheAppInfoOnesAreConsumed_TheOthersAsAlways()
    {
        var store = new Store(new TestFactoryViews());
        var service = new FakeKntService();
        var serviceRef = TestServiceRefFactory.CreateWithFakeService(service);
        var (one, two, postIt) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var consumed = new List<EnumNotificationType>();
        service.NotesFake.ConsumeDueAlarmsAsyncImpl = type =>
        {
            consumed.Add(type);
            return Task.FromResult(new Result<List<KMessageDto>>(new List<KMessageDto>
            {
                new() { KMessageId = Guid.NewGuid(), NoteId = one }, new() { KMessageId = Guid.NewGuid(), NoteId = two },
                new() { KMessageId = Guid.NewGuid(), NoteId = null }
            }));
        };
        service.NotesFake.GetAlarmNotesIdAsyncImpl = (user, type) => Task.FromResult(new Result<List<Guid>>(new List<Guid> { postIt }));
        var ctrl = new MessagesManagementCtrl(store);

        CollectionAssert.AreEqual(new[] { one, two }, await ctrl.DueNoteIdsAsync(service, serviceRef, "armando", EnumNotificationType.AppInfo));
        CollectionAssert.AreEqual(new[] { postIt }, await ctrl.DueNoteIdsAsync(service, serviceRef, "armando", EnumNotificationType.PostIt));
        CollectionAssert.AreEqual(new[] { EnumNotificationType.AppInfo }, consumed);
    }

    [TestMethod]
    public async Task DueNoteIds_ARepositoryError_GivesNoNotes()
    {
        var store = new Store(new TestFactoryViews());
        var service = new FakeKntService();
        var serviceRef = TestServiceRefFactory.CreateWithFakeService(service);
        var failed = new Result<List<KMessageDto>>(null!);
        failed.AddErrorMessage("database is locked");
        service.NotesFake.ConsumeDueAlarmsAsyncImpl = _ => Task.FromResult(failed);

        Assert.IsEmpty(await new MessagesManagementCtrl(store).DueNoteIdsAsync(service, serviceRef, "armando", EnumNotificationType.AppInfo));
    }
}
