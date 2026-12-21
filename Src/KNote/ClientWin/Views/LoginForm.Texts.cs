using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class LoginForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.LoginForm_ButtonCancel;
        buttonAccept.Text = WinTexts.LoginForm_ButtonAccept;
        labelInfo.Text = WinTexts.LoginForm_LabelInfo;
        labelUserName.Text = WinTexts.LoginForm_LabelUserName;
        labelPassword.Text = WinTexts.LoginForm_LabelPassword;
        linkWindowsAccount.Text = WinTexts.LoginForm_LinkWindowsAccount;
        linkForgotPassword.Text = WinTexts.LoginForm_LinkForgotPassword;
        Text = WinTexts.LoginForm_Text;
    }
}
