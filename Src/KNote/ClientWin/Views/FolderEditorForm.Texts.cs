using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class FolderEditorForm
{
    private void ApplyTexts()
    {
        groupOrderNotes.Text = WinTexts.FolderEditorForm_GroupOrderNotes;
        labelOrderNotesInfo.Text = WinTexts.FolderEditorForm_LabelOrderNotesInfo;
        label5.Text = WinTexts.FolderEditorForm_Label5;
        label3.Text = WinTexts.FolderEditorForm_Label3;
        label2.Text = WinTexts.FolderEditorForm_Label2;
        label1.Text = WinTexts.FolderEditorForm_Label1;
        buttonAccept.Text = WinTexts.FolderEditorForm_ButtonAccept;
        buttonCancel.Text = WinTexts.FolderEditorForm_ButtonCancel;
        Text = WinTexts.FolderEditorForm_Text;
    }
}
