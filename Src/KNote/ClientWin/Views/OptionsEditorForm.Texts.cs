using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class OptionsEditorForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.OptionsEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.OptionsEditorForm_ButtonAccept;
        tabGlobalOptions.Text = WinTexts.OptionsEditorForm_TabGlobalOptions;
        tabEmailOptions.Text = WinTexts.OptionsEditorForm_TabEmailOptions;
        labelSmtpHost.Text = WinTexts.OptionsEditorForm_LabelSmtpHost;
        labelSmtpPort.Text = WinTexts.OptionsEditorForm_LabelSmtpPort;
        checkSmtpEnableSsl.Text = WinTexts.OptionsEditorForm_CheckSmtpEnableSsl;
        checkProcessEmailAlarms.Text = WinTexts.OptionsEditorForm_CheckProcessEmailAlarms;
        labelSmtpFromAddress.Text = WinTexts.OptionsEditorForm_LabelSmtpFromAddress;
        labelSmtpFromDisplayName.Text = WinTexts.OptionsEditorForm_LabelSmtpFromDisplayName;
        labelSmtpUsername.Text = WinTexts.OptionsEditorForm_LabelSmtpUsername;
        labelSmtpPassword.Text = WinTexts.OptionsEditorForm_LabelSmtpPassword;
        labelTestEmailTo.Text = WinTexts.OptionsEditorForm_LabelTestEmailTo;
        buttonTestSmtp.Text = WinTexts.OptionsEditorForm_ButtonTestSmtp;
        label2.Text = WinTexts.OptionsEditorForm_Label2;
        labelAlarmSeconds.Text = WinTexts.OptionsEditorForm_LabelAlarmSeconds;
        checkBackgroundWork.Text = WinTexts.OptionsEditorForm_CheckBackgroundWork;
        checkAutoSaveActivated.Text = WinTexts.OptionsEditorForm_CheckAutoSaveActivated;
        checkAlarmActivated.Text = WinTexts.OptionsEditorForm_CheckAlarmActivated;
        labelColorMode.Text = WinTexts.OptionsEditorForm_LabelColorMode;
        labelAuthenticationMode.Text = WinTexts.OptionsEditorForm_LabelAuthenticationMode;
        labelUiLanguage.Text = WinTexts.OptionsEditorForm_LabelUiLanguage;
        tabChatRoomOptions.Text = WinTexts.OptionsEditorForm_TabChatRoomOptions;
        labelChatHubUrl.Text = WinTexts.OptionsEditorForm_LabelChatHubUrl;
        labelChatHubUrlHelp.Text = WinTexts.OptionsEditorForm_LabelChatHubUrlHelp;
        labelChatUserName.Text = WinTexts.OptionsEditorForm_LabelChatUserName;
        labelChatPassword.Text = WinTexts.OptionsEditorForm_LabelChatPassword;
        buttonChatSignIn.Text = WinTexts.OptionsEditorForm_ButtonChatSignIn;
        buttonChatSignOut.Text = WinTexts.OptionsEditorForm_ButtonChatSignOut;
        labelChatStatus.Text = WinTexts.OptionsEditorForm_LabelChatStatus;
        Text = WinTexts.OptionsEditorForm_Text;
    }
}
