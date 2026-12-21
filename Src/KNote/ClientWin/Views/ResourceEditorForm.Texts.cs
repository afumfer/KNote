using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class ResourceEditorForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.ResourceEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.ResourceEditorForm_ButtonAccept;
        labelPreview.Text = WinTexts.ResourceEditorForm_LabelPreview;
        checkLockDescription.Text = WinTexts.ResourceEditorForm_CheckLockDescription;
        labelDescription.Text = WinTexts.ResourceEditorForm_LabelDescription;
        labelOrder.Text = WinTexts.ResourceEditorForm_LabelOrder;
        buttonSelectFile.Text = WinTexts.ResourceEditorForm_ButtonSelectFile;
        labelFileName.Text = WinTexts.ResourceEditorForm_LabelFileName;
        Text = WinTexts.ResourceEditorForm_Text;
    }
}
