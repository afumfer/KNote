using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class MessageEditorForm
{
    private void ApplyTexts()
    {
        checkAlarmActivated.Text = WinTexts.MessageEditorForm_CheckAlarmActivated;
        label5.Text = WinTexts.MessageEditorForm_Label5;
        label4.Text = WinTexts.MessageEditorForm_Label4;
        label3.Text = WinTexts.MessageEditorForm_Label3;
        label2.Text = WinTexts.MessageEditorForm_Label2;
        label1.Text = WinTexts.MessageEditorForm_Label1;
        buttonCancel.Text = WinTexts.MessageEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.MessageEditorForm_ButtonAccept;
        labelMinutes.Text = WinTexts.MessageEditorForm_LabelMinutes;
        Text = WinTexts.MessageEditorForm_Text;
    }
}
