using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.Shared;

/// <summary>
/// What the alarms of a note (KMessageDto) are called in the web app: their periodicity and how they are notified, with a
/// Material Symbols icon for each notification. The values are ClientWin's (EnumAlarmType, EnumNotificationType); only
/// their texts are the web app's.
/// </summary>
public static class KntAlarmTexts
{
    public sealed record Option<T>(T Value, string Text);

    public static readonly List<Option<EnumAlarmType>> Periodicities = new()
    {
        new(EnumAlarmType.Standard, WebTexts.Alarm_Once),
        new(EnumAlarmType.Daily, WebTexts.Alarm_EveryDay),
        new(EnumAlarmType.Weekly, WebTexts.Alarm_EveryWeek),
        new(EnumAlarmType.Monthly, WebTexts.Alarm_EveryMonth),
        new(EnumAlarmType.Annual, WebTexts.Alarm_EveryYear),
        new(EnumAlarmType.InMinutes, WebTexts.Alarm_EveryFewMinutes)
    };

    public static readonly List<Option<EnumNotificationType>> Notifications = new()
    {
        new(EnumNotificationType.AppInfo, WebTexts.Alarm_ApplicationInfo),
        new(EnumNotificationType.Email, WebTexts.Alarm_Email),
        new(EnumNotificationType.PostIt, WebTexts.Alarm_PostItDesktopApp),
        new(EnumNotificationType.ExecuteKntScript, WebTexts.Alarm_RunKntScriptDesktopApp)
    };

    // Which ones each app notifies (the help of the notification's field).
    public static string NotificationsHelp =>
        WebTexts.Alarm_TheWebAppNotifiesApplicationInfo;

    // "Once", "Every week", "Every 15 minutes".
    public static string Periodicity(KMessageDto alarm) =>
        alarm.AlarmType == EnumAlarmType.InMinutes && alarm.AlarmMinutes > 0
            ? string.Format(WebTexts.Alarm_EveryMinutes, alarm.AlarmMinutes)
            : Periodicities.FirstOrDefault(p => p.Value == alarm.AlarmType)?.Text ?? alarm.AlarmType.ToString();

    public static string Notification(EnumNotificationType notification) =>
        Notifications.FirstOrDefault(n => n.Value == notification)?.Text ?? notification.ToString();

    public static string NotificationIcon(EnumNotificationType notification) => notification switch
    {
        EnumNotificationType.AppInfo => "notifications",
        EnumNotificationType.Email => "mail",
        EnumNotificationType.PostIt => "sticky_note_2",
        EnumNotificationType.ExecuteKntScript => "terminal",
        _ => "alarm"
    };
}
