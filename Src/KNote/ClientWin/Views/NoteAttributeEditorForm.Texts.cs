using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NoteAttributeEditorForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.NoteAttributeEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.NoteAttributeEditorForm_ButtonAccept;
        labelAttribute.Text = WinTexts.NoteAttributeEditorForm_LabelAttribute;
        labelDescription.Text = WinTexts.NoteAttributeEditorForm_LabelDescription;
        Text = WinTexts.NoteAttributeEditorForm_Text;
    }
}
