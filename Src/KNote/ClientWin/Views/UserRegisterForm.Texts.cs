using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class UserRegisterForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.UserRegisterForm_ButtonCancel;
        buttonAccept.Text = WinTexts.UserRegisterForm_ButtonAccept;
        labelUserName.Text = WinTexts.UserRegisterForm_LabelUserName;
        labelFullName.Text = WinTexts.UserRegisterForm_LabelFullName;
        labelEMail.Text = WinTexts.UserRegisterForm_LabelEMail;
        labelPassword.Text = WinTexts.UserRegisterForm_LabelPassword;
        Text = WinTexts.UserRegisterForm_Text;
    }
}
