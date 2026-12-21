using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class KntServerCOMForm
{
    private void ApplyTexts()
    {
        buttonStart.Text = WinTexts.KntServerCOMForm_ButtonStart;
        buttonSend.Text = WinTexts.KntServerCOMForm_ButtonSend;
        buttonStop.Text = WinTexts.KntServerCOMForm_ButtonStop;
        label1.Text = WinTexts.KntServerCOMForm_Label1;
        label2.Text = WinTexts.KntServerCOMForm_Label2;
        tabPageService.Text = WinTexts.KntServerCOMForm_TabPageService;
        tabPageSettings.Text = WinTexts.KntServerCOMForm_TabPageSettings;
        labelPortName.Text = WinTexts.KntServerCOMForm_LabelPortName;
        buttonRefreshPorts.Text = WinTexts.KntServerCOMForm_ButtonRefreshPorts;
        labelBaudRate.Text = WinTexts.KntServerCOMForm_LabelBaudRate;
        labelHandshake.Text = WinTexts.KntServerCOMForm_LabelHandshake;
        labelRetroDelay.Text = WinTexts.KntServerCOMForm_LabelRetroDelay;
        labelRetroDelayUnit.Text = WinTexts.KntServerCOMForm_LabelRetroDelayUnit;
        groupBoxFrame.Text = WinTexts.KntServerCOMForm_GroupBoxFrame;
        labelParity.Text = WinTexts.KntServerCOMForm_LabelParity;
        labelDataBits.Text = WinTexts.KntServerCOMForm_LabelDataBits;
        labelStopBits.Text = WinTexts.KntServerCOMForm_LabelStopBits;
        buttonRestoreDefaults.Text = WinTexts.KntServerCOMForm_ButtonRestoreDefaults;
        buttonSaveSettings.Text = WinTexts.KntServerCOMForm_ButtonSaveSettings;
        labelAiProvider.Text = WinTexts.KntServerCOMForm_LabelAiProvider;
        buttonManageProviders.Text = WinTexts.KntServerCOMForm_ButtonManageProviders;
    }
}
