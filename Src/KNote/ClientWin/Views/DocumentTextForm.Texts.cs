using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class DocumentTextForm
{
    private void ApplyTexts()
    {
        labelFile.Text = WinTexts.DocumentTextForm_LabelFile;
        labelState.Text = WinTexts.DocumentTextForm_LabelState;
        buttonRead.Text = WinTexts.DocumentTextForm_ButtonRead;
        buttonClose.Text = WinTexts.DocumentTextForm_ButtonClose;
        buttonTranscribe.Text = WinTexts.DocumentTextForm_ButtonTranscribe;
        labelPage.Text = WinTexts.DocumentTextForm_LabelPage;
        buttonOriginalPage.Text = WinTexts.DocumentTextForm_ButtonOriginalPage;
        Text = WinTexts.DocumentTextForm_Text;
    }
}
