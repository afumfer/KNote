using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class KNoteAboutForm
{
    private void ApplyTexts()
    {
        labelVersion.Text = WinTexts.KNoteAboutForm_LabelVersion;
        labelAppName.Text = WinTexts.KNoteAboutForm_LabelAppName;
        buttonAccept.Text = WinTexts.KNoteAboutForm_ButtonAccept;
        labelInfo.Text = WinTexts.KNoteAboutForm_LabelInfo;
        labelRepository.Text = WinTexts.KNoteAboutForm_LabelRepository;
        Text = WinTexts.KNoteAboutForm_Text;
    }
}
