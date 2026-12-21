using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class UserProfileForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.UserProfileForm_ButtonCancel;
        buttonAccept.Text = WinTexts.UserProfileForm_ButtonAccept;
        labelUserName.Text = WinTexts.UserProfileForm_LabelUserName;
        labelFullName.Text = WinTexts.UserProfileForm_LabelFullName;
        labelEMail.Text = WinTexts.UserProfileForm_LabelEMail;
        labelCurrentPassword.Text = WinTexts.UserProfileForm_LabelCurrentPassword;
        checkApplyToAll.Text = WinTexts.UserProfileForm_CheckApplyToAll;
        Text = WinTexts.UserProfileForm_Text;
    }
}
