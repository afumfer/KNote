using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class TraceNoteTypeEditorForm
{
    private void ApplyTexts()
    {
        labelDescription.Text = WinTexts.TraceNoteTypeEditorForm_LabelDescription;
        labelName.Text = WinTexts.TraceNoteTypeEditorForm_LabelName;
        buttonCancel.Text = WinTexts.TraceNoteTypeEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.TraceNoteTypeEditorForm_ButtonAccept;
        Text = WinTexts.TraceNoteTypeEditorForm_Text;
    }
}
