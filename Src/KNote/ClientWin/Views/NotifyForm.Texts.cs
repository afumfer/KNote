using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NotifyForm
{
    private void ApplyTexts()
    {
        menuNewNote.Text = WinTexts.NotifyForm_MenuNewNote;
        menuShowKNoteManagement.Text = WinTexts.NotifyForm_MenuShowKNoteManagement;
        menuPostItsVisibles.Text = WinTexts.NotifyForm_MenuPostItsVisibles;
        menuAppInfoAlarms.Text = WinTexts.NotifyForm_MenuAppInfoAlarms;
        menuKNoteOptions.Text = WinTexts.NotifyForm_MenuKNoteOptions;
        menuHelp.Text = WinTexts.NotifyForm_MenuHelp;
        menuAbout.Text = WinTexts.NotifyForm_MenuAbout;
        menuExit.Text = WinTexts.NotifyForm_MenuExit;
    }
}
