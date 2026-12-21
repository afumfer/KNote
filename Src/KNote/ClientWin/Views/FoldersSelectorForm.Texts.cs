using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class FoldersSelectorForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.FoldersSelectorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.FoldersSelectorForm_ButtonAccept;
        Text = WinTexts.FoldersSelectorForm_Text;
    }
}
