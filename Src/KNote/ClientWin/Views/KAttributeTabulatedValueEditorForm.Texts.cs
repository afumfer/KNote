using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class KAttributeTabulatedValueEditorForm
{
    private void ApplyTexts()
    {
        labelOrder.Text = WinTexts.KAttributeTabulatedValueEditorForm_LabelOrder;
        labelDescription.Text = WinTexts.KAttributeTabulatedValueEditorForm_LabelDescription;
        labelValue.Text = WinTexts.KAttributeTabulatedValueEditorForm_LabelValue;
        buttonCancel.Text = WinTexts.KAttributeTabulatedValueEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.KAttributeTabulatedValueEditorForm_ButtonAccept;
        Text = WinTexts.KAttributeTabulatedValueEditorForm_Text;
    }
}
