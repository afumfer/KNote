using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class RepositoryEditorForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.RepositoryEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.RepositoryEditorForm_ButtonAccept;
        tabPageGeneral.Text = WinTexts.RepositoryEditorForm_TabPageGeneral;
        tabPageUsers.Text = WinTexts.RepositoryEditorForm_TabPageUsers;
        tabPageNoteTypes.Text = WinTexts.RepositoryEditorForm_TabPageNoteTypes;
        tabPageTraceNoteTypes.Text = WinTexts.RepositoryEditorForm_TabPageTraceNoteTypes;
        tabPageAttributes.Text = WinTexts.RepositoryEditorForm_TabPageAttributes;
        checkResourceContentInDB.Text = WinTexts.RepositoryEditorForm_CheckResourceContentInDB;
        labelContainerUrl.Text = WinTexts.RepositoryEditorForm_LabelContainerUrl;
        labelContainerRoot.Text = WinTexts.RepositoryEditorForm_LabelContainerRoot;
        labelContainer.Text = WinTexts.RepositoryEditorForm_LabelContainer;
        label1.Text = WinTexts.RepositoryEditorForm_Label1;
        label5.Text = WinTexts.RepositoryEditorForm_Label5;
        labelSqLiteDataBase.Text = WinTexts.RepositoryEditorForm_LabelSqLiteDataBase;
        labelDirectory.Text = WinTexts.RepositoryEditorForm_LabelDirectory;
        groupRepositoryType.Text = WinTexts.RepositoryEditorForm_GroupRepositoryType;
        labelName.Text = WinTexts.RepositoryEditorForm_LabelName;
        Text = WinTexts.RepositoryEditorForm_Text;
    }
}
