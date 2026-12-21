namespace KNote.Model;

/// <summary>
/// The codes of the errors that the code tells apart (ResultBase.HasError). Their messages are in the language of the interface: nothing
/// compares a message to decide.
/// </summary>
public static class KntErrorCodes
{
    /// <summary>The file of a resource is not in this installation.</summary>
    public const string FileNotAvailable = "file-not-available";

    /// <summary>A scanned page that is not pending of a transcription (transcribed already, or the document was read again).</summary>
    public const string NotPendingTranscription = "not-pending-transcription";

    /// <summary>A scanned document whose pages wait for their transcription.</summary>
    public const string NeedsTranscription = "needs-transcription";

    /// <summary>A document that can't be read: protected, encrypted or damaged.</summary>
    public const string Unreadable = "unreadable";
}
