using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class UsersSelectorForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.UsersSelectorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.UsersSelectorForm_ButtonAccept;
        Text = WinTexts.UsersSelectorForm_Text;
    }
}
