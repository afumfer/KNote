using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NoteTypeEditorForm
{
    private void ApplyTexts()
    {
        labelDescription.Text = WinTexts.NoteTypeEditorForm_LabelDescription;
        labelName.Text = WinTexts.NoteTypeEditorForm_LabelName;
        buttonCancel.Text = WinTexts.NoteTypeEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.NoteTypeEditorForm_ButtonAccept;
        Text = WinTexts.NoteTypeEditorForm_Text;
    }
}
