using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The progress of the runs of KNote Atlas (the index, the resources, a summary or a translation) as the panel «Background jobs» shows it
/// (T.2b): what is done and the total of the column Progress, and the text of its state, the same as its own window. Common to both apps:
/// each one passes it to the engine (KntJobContext.Report) each time its progress changes. And why an update of the index started by
/// KNote itself is there (after a summary or the resources: a job of its own, asked for by KNote, that tells it).
/// </summary>
public static class AtlasJobProgress
{
    public record Line(int Done, int Total, string Text);

    public static Line Of(SemanticIndexProgressDto progress, string cause = null) =>
        new(progress.NotesDone, progress.NotesTotal, WithCause(cause, SemanticIndexTexts.Progress(progress)));

    public static Line Of(ResourceProcessingProgressDto progress) =>
        new(progress.PhotosDone + progress.DocumentsReadDone + progress.PagesDone + progress.DocumentsDone,
            progress.PhotosTotal + progress.DocumentsToReadTotal + progress.PagesTotal + progress.DocumentsTotal,
            OneLine(ResourceProcessingTexts.Progress(progress)));

    // A translation by pages; a summary (or a translation without pages) by calls to the model.
    public static Line Of(DocumentProcessProgressDto progress) =>
        progress.Page is int page && progress.PagesCount > 0
            ? new(page, progress.PagesCount, OneLine(SummaryTexts.Progress(progress)))
            : new(progress.CallsDone, progress.CallsTotal, OneLine(SummaryTexts.Progress(progress)));

    /// <summary>Why KNote updates the index after a summary or a translation that saved its note.</summary>
    public static string AfterNote(int? noteNumber) =>
        noteNumber is int number ? string.Format(KntTexts.AtlasJobProgress_ForTheNoteJustWritten, number) : KntTexts.AtlasJobProgress_ForTheNoteJustWritten2;

    /// <summary>Why KNote updates the index after «Process pending resources».</summary>
    public static string AfterResources => KntTexts.AtlasJobProgress_ForTheResourcesJustProcessed;

    public static string WithCause(string cause, string text) =>
        string.IsNullOrWhiteSpace(cause) ? OneLine(text) : $"{cause} · {OneLine(text)}";

    private static string OneLine(string text) =>
        string.IsNullOrEmpty(text) ? text : text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
}
