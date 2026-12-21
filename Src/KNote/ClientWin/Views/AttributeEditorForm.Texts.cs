using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class AttributeEditorForm
{
    private void ApplyTexts()
    {
        labelDataType.Text = WinTexts.AttributeEditorForm_LabelDataType;
        labelNoteType.Text = WinTexts.AttributeEditorForm_LabelNoteType;
        labelOrder.Text = WinTexts.AttributeEditorForm_LabelOrder;
        checkRequiredValue.Text = WinTexts.AttributeEditorForm_CheckRequiredValue;
        labelDescription.Text = WinTexts.AttributeEditorForm_LabelDescription;
        labelName.Text = WinTexts.AttributeEditorForm_LabelName;
        labelTabulatedValues.Text = WinTexts.AttributeEditorForm_LabelTabulatedValues;
        buttonCancel.Text = WinTexts.AttributeEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.AttributeEditorForm_ButtonAccept;
        Text = WinTexts.AttributeEditorForm_Text;
    }
}
