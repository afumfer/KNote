using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class UserEditorForm
{
    private void ApplyTexts()
    {
        buttonResetPassword.Text = WinTexts.UserEditorForm_ButtonResetPassword;
        labelPassword.Text = WinTexts.UserEditorForm_LabelPassword;
        checkAdmin.Text = WinTexts.UserEditorForm_CheckAdmin;
        checkProjectManager.Text = WinTexts.UserEditorForm_CheckProjectManager;
        checkStaff.Text = WinTexts.UserEditorForm_CheckStaff;
        checkGuest.Text = WinTexts.UserEditorForm_CheckGuest;
        labelRoles.Text = WinTexts.UserEditorForm_LabelRoles;
        labelFullName.Text = WinTexts.UserEditorForm_LabelFullName;
        labelEMail.Text = WinTexts.UserEditorForm_LabelEMail;
        labelUserName.Text = WinTexts.UserEditorForm_LabelUserName;
        buttonCancel.Text = WinTexts.UserEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.UserEditorForm_ButtonAccept;
        Text = WinTexts.UserEditorForm_Text;
    }
}
