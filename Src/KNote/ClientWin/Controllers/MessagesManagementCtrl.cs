using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Jobs;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;

namespace KNote.ClientWin.Controllers;

public class MessagesManagementCtrl : CtrlBase
{
    #region Fields

    private static System.Windows.Forms.Timer kntTimerAlarms;
    private static System.Windows.Forms.Timer kntTimerAutoSave;

    private static readonly object lockObject = new object();
    private static bool execAutoSave = true;

    #endregion

    #region Constructor 

    public MessagesManagementCtrl(Store store): base(store)
    {
        ControllerName = "Messages Management Controller";
    }

    #endregion

    #region Events handlers

    public event EventHandler<ControllerEventArgs<ServiceWithNoteId>> PostItVisible;
    public event EventHandler<ControllerEventArgs<ServiceWithNoteId>> PostItAlarm;
    public event EventHandler<ControllerEventArgs<ServiceWithNoteId>> EMailAlarm;
    public event EventHandler<ControllerEventArgs<ServiceWithNoteId>> AppAlarm;
    public event EventHandler<ControllerEventArgs<ServiceWithNoteId>> ExecuteKntScript;

    #endregion

    #region Controller override methods

    protected override Result<EControllerResult> OnInitialized()
    {
        try
        {
            VisibleWindows();
            //Task.Run(() => VisibleWindows());

            kntTimerAlarms = new System.Windows.Forms.Timer();
            kntTimerAlarms.Tick += kntTimerAlarms_Tick;
            kntTimerAlarms.Interval = Store.Settings.General.AlarmSeconds * 1000;
            kntTimerAlarms.Start();

            kntTimerAutoSave = new System.Windows.Forms.Timer();
            kntTimerAutoSave.Tick += KntTimerAutoSave_Tick;
            kntTimerAutoSave.Interval = Store.Settings.General.AutoSaveSeconds * 1000; 
            kntTimerAutoSave.Start();

            return new Result<EControllerResult>(EControllerResult.Executed);
        }
        catch (Exception ex)
        {
            var res = new Result<EControllerResult>(EControllerResult.Error);            
            res.AddErrorMessage(ex.Message);            
            return res;            
        }
    }

    #endregion 

    #region Private methods

    // Both timers are always re-enabled in "finally": an exception here used to leave them disabled,
    // silently stopping autosave/alarms for the rest of the session.
    private async void KntTimerAutoSave_Tick(object sender, EventArgs e)
    {
        if (!Store.Settings.General.AutoSaveActivated)
            return;
        kntTimerAutoSave.Enabled = false;
        try
        {
            await SaveNotes();
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "Autosave failed.");
        }
        finally
        {
            kntTimerAutoSave.Enabled = true;
        }
    }

    private async void kntTimerAlarms_Tick(object sender, EventArgs e)
    {
        if (!Store.Settings.General.AlarmActivated)
            return;
        kntTimerAlarms.Enabled = false;
        try
        {
            using (KntTimings.Measure("Alarms · check of every repository (timer)"))
                await AlarmsWindows();
            Store.Jobs.LastAlarmsCheck = DateTime.Now;
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "Alarms check failed.");
        }
        finally
        {
            kntTimerAlarms.Enabled = true;
        }
    }

    // The repositories where the user's role allows a use case (a controller or a Service command type,
    // see KntSecurityContext.IsAuthorized). This runs on a timer, so the rest are skipped without a word:
    // e.g. a Guest gets neither PostIts reopened nor alarms processed in that repository.
    public List<ServiceRef> RepositoriesAuthorizedFor(Type useCase)
        => Store.GetAllServiceRef().Where(s => Store.Security.IsAuthorized(useCase, s.Service)).ToList();

    // Every repository is processed on its own: one that fails (e.g. a SQL Server not reachable
    // yet at startup) is logged and skipped, without preventing the rest from being processed.
    private async void VisibleWindows()
    {
        lock (lockObject)
            execAutoSave = false;
        try
        {
            foreach (var serviceRef in RepositoriesAuthorizedFor(typeof(PostItEditorCtrl)))
            {
                try
                {
                    var service = serviceRef.Service;
                    var res = await service.Notes.GetVisibleNotesIdAsync(Store.AppUserName);
                    foreach (var id in NoteIdsOrEmpty(res, serviceRef, "visible PostIts"))
                        PostItVisible?.Invoke(this, new ControllerEventArgs<ServiceWithNoteId>(new ServiceWithNoteId { Service = service, NoteId = id }));
                }
                catch (Exception ex)
                {
                    Store.Logger?.LogError(ex, "Reopening the visible PostIts of repository {alias} failed.", serviceRef.Name);
                }
            }
        }
        finally
        {
            lock (lockObject)
                execAutoSave = true;
        }
    }

    private async Task AlarmsWindows()
    {
        lock (lockObject)
            execAutoSave = false;
        try
        {
            // Checking the alarms also updates them (KntNotesGetAlarmNotesIdAsyncCommand's role). The queries, off the UI thread: a job of
            // the light lane of the app's engine (T11); the windows, back on the UI thread.
            var repositories = RepositoriesAuthorizedFor(typeof(KNote.Service.ServicesCommands.KntNotesGetAlarmNotesIdAsyncCommand));
            var userName = Store.AppUserName;
            // Not where the KNote Server sends them (Options: Process Email alarms off): left due for it.
            var types = Store.Settings.Notifications.ProcessEmailAlarms
                ? new[] { EnumNotificationType.PostIt, EnumNotificationType.Email, EnumNotificationType.AppInfo, EnumNotificationType.ExecuteKntScript }
                : new[] { EnumNotificationType.PostIt, EnumNotificationType.AppInfo, EnumNotificationType.ExecuteKntScript };
            var found = new List<(IKntService Service, EnumNotificationType Type, Guid NoteId)>();
            await Store.Jobs.RunAsync(JobKinds.DesktopAlarms, null, token => QueryAlarmsAsync(repositories, userName, types, found, token),
                EnumJobPriority.Maintenance);

            foreach (var (service, type, noteId) in found)
            {
                var alarm = new ControllerEventArgs<ServiceWithNoteId>(new ServiceWithNoteId { Service = service, NoteId = noteId });
                switch (type)
                {
                    case EnumNotificationType.PostIt:
                        PostItAlarm?.Invoke(this, alarm);
                        break;
                    case EnumNotificationType.Email:
                        EMailAlarm?.Invoke(this, alarm);
                        break;
                    case EnumNotificationType.AppInfo:
                        AppAlarm?.Invoke(this, alarm);
                        break;
                    default:
                        ExecuteKntScript?.Invoke(this, alarm);
                        break;
                }
            }
        }
        finally
        {
            lock (lockObject)
                execAutoSave = true;
        }
    }

    // The due alarms of each repository and type, in found (in the job, on the engine's thread). A repository that fails is logged and
    // the others go on.
    private async Task QueryAlarmsAsync(List<ServiceRef> repositories, string userName, EnumNotificationType[] types,
        List<(IKntService Service, EnumNotificationType Type, Guid NoteId)> found, CancellationToken cancellationToken)
    {
        foreach (var serviceRef in repositories)
        {
            if (cancellationToken.IsCancellationRequested)
                return;
            try
            {
                var service = serviceRef.Service;
                foreach (var type in types)
                {
                    foreach (var id in await DueNoteIdsAsync(service, serviceRef, userName, type).ConfigureAwait(false))
                        found.Add((service, type, id));
                }
            }
            catch (Exception ex)
            {
                Store.Logger?.LogError(ex, "Checking the alarms of repository {alias} failed.", serviceRef.Name);
            }
        }
    }

    // The notes of the due alarms of a type, which this check consumes. The Application info ones, as the web app does
    // (ConsumeDueAlarmsAsync, T51): each one goes to a single consumer, even with the web app checking at the same time, and the
    // Service notes the notices handed over in the history. The others, as always.
    internal async Task<List<Guid>> DueNoteIdsAsync(IKntService service, ServiceRef serviceRef, string userName,
        EnumNotificationType type)
    {
        if (type != EnumNotificationType.AppInfo)
            return NoteIdsOrEmpty(await service.Notes.GetAlarmNotesIdAsync(userName, type).ConfigureAwait(false), serviceRef, $"{type} alarms");

        var res = await service.Notes.ConsumeDueAlarmsAsync(type).ConfigureAwait(false);
        if (res.Entity == null)
        {
            Store.Logger?.LogWarning("Getting the {query} of repository {alias} failed: {error}", "AppInfo alarms", serviceRef?.Name, res.ErrorMessage);
            return new List<Guid>();
        }
        return res.Entity.Where(m => m.NoteId != null).Select(m => m.NoteId.Value).ToList();
    }

    // Entity is null when the repository caught a database error itself (see GenericRepositoryEF)
    // instead of throwing it - the error is then only in the result's error message.
    private List<Guid> NoteIdsOrEmpty(Result<List<Guid>> res, ServiceRef serviceRef, string query)
    {
        if (res.Entity != null)
            return res.Entity;

        Store.Logger?.LogWarning("Getting the {query} of repository {alias} failed: {error}", query, serviceRef?.Name, res.ErrorMessage);
        return new List<Guid>();
    }

    private async Task SaveNotes()
    {        
        if (execAutoSave)
        {
            await Store.SaveActiveNotes();
            Store.Jobs.LastAutoSave = DateTime.Now;
        }
        else
        {
            kntTimerAutoSave.Enabled = false;
            Thread.Sleep(100);
            kntTimerAutoSave.Enabled = true;
        }
    }

    #endregion 
}
