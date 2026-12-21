using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class AiPromptViewForm
{
    private void ApplyTexts()
    {
        labelSummary.Text = WinTexts.AiPromptViewForm_LabelSummary;
        buttonClose.Text = WinTexts.AiPromptViewForm_ButtonClose;
        Text = WinTexts.AiPromptViewForm_Text;
    }
}
