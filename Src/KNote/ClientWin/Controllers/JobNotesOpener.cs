using KNote.ClientWin.Core;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// «Open note ...» of a row of a background job (T48), the same in «Repository changes» and in the tab Log of «Background jobs»: the notes
/// it touched that still exist (JobLogRules.NotesToOpen); the only one opens in its editor, several are chosen first in a short list (the
/// view's ChooseJobNote: its number and topic).
/// </summary>
public static class JobNotesOpener
{
    /// <summary>Whether a row is of a job with some note to open.</summary>
    public static bool CanOpen(KLogDto row, IReadOnlyCollection<Guid> existingNotes) => JobLogRules.NotesToOpen(row, existingNotes).Count > 0;

    /// <summary>The text of the button: «Open note ...» when it asks which (several notes), «Open note» if not.</summary>
    public static string OpenText(KLogDto row, IReadOnlyCollection<Guid> existingNotes) =>
        JobLogRules.NotesToOpen(row, existingNotes).Count > 1 ? WinTexts.JobNotesOpener_OpenNote : WinTexts.JobNotesOpener_OpenNote2;

    /// <summary>The note to open of a row: the only one, or the one chosen (null: none, or the choice was canceled).</summary>
    public static JobNoteDto NoteToOpen(KLogDto row, IReadOnlyCollection<Guid> existingNotes, IViewJobNotesChooser chooser)
    {
        var notes = JobLogRules.NotesToOpen(row, existingNotes);
        return notes.Count switch
        {
            0 => null,
            1 => notes[0],
            _ => chooser?.ChooseJobNote(notes, HistoryRules.WhatText(row))
        };
    }

    /// <summary>Opens the note of a row in its editor (the only one, or the one chosen). False if there was none to open.</summary>
    public static async Task<bool> OpenAsync(Store store, IKntService service, KLogDto row, IReadOnlyCollection<Guid> existingNotes,
        IViewJobNotesChooser chooser)
    {
        if (service == null || NoteToOpen(row, existingNotes, chooser) is not JobNoteDto note)
            return false;
        var editor = new NoteEditorCtrl(store);
        if (await editor.LoadModelById(service, note.NoteId, false))
        {
            editor.Run();
            return true;
        }
        editor.Dispose();
        return false;
    }
}
