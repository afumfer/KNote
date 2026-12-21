using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class ChangePasswordForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.ChangePasswordForm_ButtonCancel;
        buttonAccept.Text = WinTexts.ChangePasswordForm_ButtonAccept;
        labelCurrentPassword.Text = WinTexts.ChangePasswordForm_LabelCurrentPassword;
        labelNewPassword.Text = WinTexts.ChangePasswordForm_LabelNewPassword;
        labelConfirmPassword.Text = WinTexts.ChangePasswordForm_LabelConfirmPassword;
        Text = WinTexts.ChangePasswordForm_Text;
    }
}
