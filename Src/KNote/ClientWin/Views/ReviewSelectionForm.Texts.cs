using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class ReviewSelectionForm
{
    private void ApplyTexts()
    {
        buttonAccept.Text = WinTexts.ReviewSelectionForm_ButtonAccept;
        buttonCancel.Text = WinTexts.ReviewSelectionForm_ButtonCancel;
        Text = WinTexts.ReviewSelectionForm_Text;
    }
}
