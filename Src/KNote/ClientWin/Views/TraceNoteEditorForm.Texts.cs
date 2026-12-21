using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class TraceNoteEditorForm
{
    private void ApplyTexts()
    {
        labelWeight.Text = WinTexts.TraceNoteEditorForm_LabelWeight;
        labelOrder.Text = WinTexts.TraceNoteEditorForm_LabelOrder;
        labelTraceNoteType.Text = WinTexts.TraceNoteEditorForm_LabelTraceNoteType;
        labelRelatedNote.Text = WinTexts.TraceNoteEditorForm_LabelRelatedNote;
        buttonCancel.Text = WinTexts.TraceNoteEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.TraceNoteEditorForm_ButtonAccept;
        Text = WinTexts.TraceNoteEditorForm_Text;
    }
}
