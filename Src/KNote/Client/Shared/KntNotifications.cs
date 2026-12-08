namespace KNote.Client.Shared;

/// <summary>
/// How long the app's notifications (NotificationService) stay on the screen, so they all last the same. With Radzen's 3 s a notice of
/// success could not be read (two at once, even less).
/// </summary>
public static class KntNotifications
{
    /// <summary>A notice of success or of something asked for (saved, run...): 6 s.</summary>
    public const int SuccessDuration = 6000;

    /// <summary>An error: 12 s.</summary>
    public const int ErrorDuration = 12000;
}
