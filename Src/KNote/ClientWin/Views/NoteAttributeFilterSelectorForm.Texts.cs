using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NoteAttributeFilterSelectorForm
{
    private void ApplyTexts()
    {
        labelValue.Text = WinTexts.NoteAttributeFilterSelectorForm_LabelValue;
        labelAttribute.Text = WinTexts.NoteAttributeFilterSelectorForm_LabelAttribute;
        buttonCancel.Text = WinTexts.NoteAttributeFilterSelectorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.NoteAttributeFilterSelectorForm_ButtonAccept;
        Text = WinTexts.NoteAttributeFilterSelectorForm_Text;
    }
}
