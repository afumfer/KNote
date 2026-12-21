using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NotesSelectorForm
{
    private void ApplyTexts()
    {
        textFilter.PlaceholderText = WinTexts.NotesSelectorForm_TextFilter_PlaceholderText;
        buttonCancel.Text = WinTexts.NotesSelectorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.NotesSelectorForm_ButtonAccept;
        Text = WinTexts.NotesSelectorForm_Text;
    }
}
