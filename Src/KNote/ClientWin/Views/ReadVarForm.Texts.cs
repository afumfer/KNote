using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class ReadVarForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.ReadVarForm_ButtonCancel;
        buttonAcept.Text = WinTexts.ReadVarForm_ButtonAcept;
        Text = WinTexts.ReadVarForm_Text;
    }
}
