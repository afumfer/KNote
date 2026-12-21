using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class SavedFilterNameForm
{
    private void ApplyTexts()
    {
        labelName.Text = WinTexts.SavedFilterNameForm_LabelName;
        labelHelp.Text = WinTexts.SavedFilterNameForm_LabelHelp;
        buttonAccept.Text = WinTexts.SavedFilterNameForm_ButtonAccept;
        buttonCancel.Text = WinTexts.SavedFilterNameForm_ButtonCancel;
        Text = WinTexts.SavedFilterNameForm_Text;
    }
}
