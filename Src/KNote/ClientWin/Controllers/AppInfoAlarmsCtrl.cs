using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

// Owns the single, persistent "Application info" alarms panel: an alternative to PostIt notes for
// users who prefer a list of pending reminders over PostIts scattered on screen. Unlike the
// selector/editor Ctrl families, it isn't loaded once and torn down - KNoteManagementCtrl keeps one
// instance alive for the whole session and keeps feeding it rows as AppInfo alarms fire.
//
// Deliberately NOT a CtrlSelectorBase/CtrlSyncableSelectorBase: those families model "pick one entity
// and hand it back to the caller" (Accept/Cancel, a single IKntService), which isn't what happens
// here - rows arrive pushed from the alarms timer (not loaded from one repository on demand), the
// list aggregates across every configured repository at once (each row carries its own
// RepositoryId), and double-click/"Remove from list" act immediately instead of closing the
// controller with a selection. See CtrlViewEmbeddableBase's own doc comment for this same call on
// NotesSearchParamCtrl/NotesFilterParamCtrl.
[KntAuthorize(EnumRoles.Staff, AuthorizationScope.Application)]
public class AppInfoAlarmsCtrl : CtrlViewEmbeddableBase<IViewAppInfoAlarms>
{
    #region Constructor

    public AppInfoAlarmsCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.AppInfoAlarmsForm_Text;

        // A row must disappear if its note is deleted from anywhere else (full editor or PostIt),
        // same as PostIt windows already do for themselves (see PostItEditorCtrl.OnNoteDeletedElsewhere).
        Store.Events.Subscribe<EntityDeleted<NoteDto>>(OnNoteDeletedElsewhere);
        Store.Events.Subscribe<EntityDeleted<NoteExtendedDto>>(OnNoteDeletedElsewhereExtended);

        // ...and its displayed data must follow note/alarm edits made in the full editor (the PostIt
        // can't change the topic or the alarms shown here, so its EntitySaved<NoteDto> is not needed).
        Store.Events.Subscribe<EntitySaved<NoteExtendedDto>>(OnNoteSavedElsewhereExtended);
        Store.Events.Subscribe<EntitySaved<UserDto>>(OnUserSavedElsewhere);
    }

    public override void Dispose()
    {
        Store.Events.Unsubscribe<EntityDeleted<NoteDto>>(OnNoteDeletedElsewhere);
        Store.Events.Unsubscribe<EntityDeleted<NoteExtendedDto>>(OnNoteDeletedElsewhereExtended);
        Store.Events.Unsubscribe<EntitySaved<NoteExtendedDto>>(OnNoteSavedElsewhereExtended);
        Store.Events.Unsubscribe<EntitySaved<UserDto>>(OnUserSavedElsewhere);
        base.Dispose();
    }

    #endregion

    #region Controller override methods

    protected override IViewAppInfoAlarms CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<AppInfoAlarmsCtrl, IViewAppInfoAlarms>(this);
    }

    protected override Result<EControllerResult> OnInitialized()
    {
        var result = base.OnInitialized();
        LoadPersistedRows();
        return result;
    }

    #endregion

    #region Controller methods

    // Only KMessageId/RepositoryId/NotifiedAt actually come back from the state file
    // (see AppInfoAlarmRow) - the rest is looked up fresh from the owning repository so the
    // list never shows a stale note title/comment/user. A row whose message no longer exists, or no
    // longer qualifies (see AppInfoRowRefresh.IsAddressedToActiveUser - note/message deleted, alarm type
    // or recipient changed, all possible while the app was closed or from another client) quietly drops
    // instead of showing a stale or blank one.
    // Fire-and-forget from the synchronous OnInitialized(), same pattern as
    // MessagesManagementCtrl.OnInitialized() kicking off VisibleWindows().
    // A row whose repository errors out is kept (not shown, not removed): an error right now is not
    // evidence of an orphaned row - same rule as AppInfoAlarmRowMaintenance.
    private async void LoadPersistedRows()
    {
        try
        {
            var rows = Store.State.AppInfoAlarmsWindow.Rows.ToList();
            var activeUsers = await GetActiveUserIdsAsync(rows);

            foreach (var saved in rows)
            {
                var serviceRef = Store.GetServiceRefByRepositoryId(saved.RepositoryId);
                if (serviceRef == null)
                    continue;

                try
                {
                    if (!await TryHydrateRowAsync(serviceRef.Service, saved, activeUsers.GetValueOrDefault(saved.RepositoryId)))
                    {
                        Store.State.AppInfoAlarmsWindow.Rows.Remove(saved);
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    Store.Logger?.LogError(ex, "LoadPersistedRows, repository {alias}: {message}", serviceRef.Name, ex.Message);
                    continue;
                }

                saved.RepositoryName = serviceRef.Name;

                View.AddOrUpdateRow(saved);
            }
            Store.SaveConfig();
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "LoadPersistedRows: {message}", ex.Message);
        }
    }

    private static async Task<bool> TryHydrateRowAsync(IKntService service, AppInfoAlarmRow row, Guid? activeUserId)
    {
        var message = await service.Notes.GetMessageAsync(row.KMessageId);
        if (!AppInfoRowRefresh.IsAddressedToActiveUser(message.IsValid ? message.Entity : null, activeUserId) || message.Entity.NoteId == null)
            return false;

        var note = await service.Notes.GetAsync(message.Entity.NoteId.Value);
        if (!note.IsValid)
            return false;

        var user = await service.Users.GetAsync(message.Entity.UserId ?? Guid.Empty);

        row.NoteId = message.Entity.NoteId.Value;
        row.NoteTopic = note.Entity.Topic;
        row.Comment = message.Entity.Comment;
        row.UserFullName = user.Entity?.FullName;
        return true;
    }

    public void AddOrUpdateRow(AppInfoAlarmRow row)
    {
        Store.State.AppInfoAlarmsWindow.Rows.RemoveAll(r => r.KMessageId == row.KMessageId);
        Store.State.AppInfoAlarmsWindow.Rows.Add(row);
        Store.SaveConfig();

        View.AddOrUpdateRow(row);
    }

    // Called from the panel's "Remove from list" context menu action, and from OnNoteDeletedElsewhere
    // - the only two ways a row is meant to leave the list.
    public void RemoveRow(Guid kMessageId)
    {
        Store.State.AppInfoAlarmsWindow.Rows.RemoveAll(r => r.KMessageId == kMessageId);
        Store.SaveConfig();

        View.RemoveRow(kMessageId);
    }

    public void Activate()
    {
        View.ActivateView();
    }

    // The row only keeps its RepositoryId (it must stay a plain, serializable Model type to live
    // in the state file) - the live IKntService needed to actually reopen the note is resolved here, on
    // demand, instead of being cached on the row for the row's whole (persisted, cross-session)
    // lifetime, where it could go stale if the repository were removed/reconnected meanwhile.
    public void RequestOpenNote(AppInfoAlarmRow row)
    {
        var serviceRef = Store.GetServiceRefByRepositoryId(row.RepositoryId);
        if (serviceRef == null)
        {
            View.ShowInfo(string.Format(WinTexts.AppInfoAlarms_TheRepositoryIsNoLongerConfigured, row.RepositoryName));
            return;
        }

        OpenNoteRequested?.Invoke(this, new ControllerEventArgs<ServiceWithNoteId>(
            new ServiceWithNoteId { Service = serviceRef.Service, NoteId = row.NoteId }));
    }

    #endregion

    #region Store events

    private void OnNoteDeletedElsewhere(EntityDeleted<NoteDto> e) => RemoveRowsForNote(e.Entity.NoteId);

    private void OnNoteDeletedElsewhereExtended(EntityDeleted<NoteExtendedDto> e) => RemoveRowsForNote(e.Entity.NoteId);

    // Async void: Store.Events handlers are synchronous Action<T>. Everything before the first await
    // (and after it, since the event is published from the UI thread) runs on the UI thread, like the
    // other Store.Events subscribers.
    private async void OnNoteSavedElsewhereExtended(EntitySaved<NoteExtendedDto> e)
    {
        try
        {
            var rows = Store.State.AppInfoAlarmsWindow.Rows;
            var noteRows = rows.Where(r => r.NoteId == e.Entity.NoteId).ToList();
            if (noteRows.Count == 0)
                return;

            var activeUsers = await GetActiveUserIdsAsync(noteRows);
            ApplyChanges(AppInfoRowRefresh.ApplyNoteSaved(rows, e.Entity, repositoryId => activeUsers.GetValueOrDefault(repositoryId)));
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "OnNoteSavedElsewhereExtended: {message}", ex.Message);
        }
    }

    private async void OnUserSavedElsewhere(EntitySaved<UserDto> e)
    {
        try
        {
            var rows = Store.State.AppInfoAlarmsWindow.Rows;
            if (rows.Count == 0)
                return;

            var activeUsers = await GetActiveUserIdsAsync(rows);
            ApplyChanges(AppInfoRowRefresh.ApplyUserSaved(rows, e.Entity, repositoryId => activeUsers.GetValueOrDefault(repositoryId)));
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "OnUserSavedElsewhere: {message}", ex.Message);
        }
    }

    // Which user is the "active" one is per repository; resolve it once per repository involved.
    private async Task<Dictionary<Guid, Guid?>> GetActiveUserIdsAsync(IEnumerable<AppInfoAlarmRow> rows)
    {
        var activeUsers = new Dictionary<Guid, Guid?>();
        foreach (var repositoryId in rows.Select(r => r.RepositoryId).Distinct())
        {
            var serviceRef = Store.GetServiceRefByRepositoryId(repositoryId);
            activeUsers[repositoryId] = serviceRef == null ? null : await Store.GetUserId(serviceRef.Service);
        }
        return activeUsers;
    }

    // Updated rows only change [XmlIgnore] display fields, so there is nothing to persist; a removed
    // row goes through RemoveRow, which also updates the state file.
    private void ApplyChanges(IEnumerable<AppInfoRowRefresh.RowChange> changes)
    {
        foreach (var change in changes.ToList())
        {
            if (change.Kind == AppInfoRowRefresh.ChangeKind.Removed)
                RemoveRow(change.Row.KMessageId);
            else
                View.AddOrUpdateRow(change.Row);
        }
    }

    private void RemoveRowsForNote(Guid noteId)
    {
        var affected = Store.State.AppInfoAlarmsWindow.Rows.Where(r => r.NoteId == noteId).Select(r => r.KMessageId).ToList();
        foreach (var kMessageId in affected)
            RemoveRow(kMessageId);
    }

    #endregion

    #region Controller events

    // Raised by RequestOpenNote; KNoteManagementCtrl (which owns this Ctrl) subscribes to actually
    // open the note, since that's its responsibility, not this Ctrl's.
    public event EventHandler<ControllerEventArgs<ServiceWithNoteId>> OpenNoteRequested;

    #endregion
}
