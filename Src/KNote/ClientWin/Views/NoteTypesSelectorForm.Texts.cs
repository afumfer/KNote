using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NoteTypesSelectorForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.NoteTypesSelectorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.NoteTypesSelectorForm_ButtonAccept;
        Text = WinTexts.NoteTypesSelectorForm_Text;
    }
}
