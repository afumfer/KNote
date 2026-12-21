using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class HeavyProcessForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.HeavyProcessForm_ButtonCancel;
        labelProcess.Text = WinTexts.HeavyProcessForm_LabelProcess;
        Text = WinTexts.HeavyProcessForm_Text;
    }
}
