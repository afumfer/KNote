using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class TaskEditorForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.TaskEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.TaskEditorForm_ButtonAccept;
        tabPageBasicData.Text = WinTexts.TaskEditorForm_TabPageBasicData;
        label3.Text = WinTexts.TaskEditorForm_Label3;
        checkResolved.Text = WinTexts.TaskEditorForm_CheckResolved;
        label10.Text = WinTexts.TaskEditorForm_Label10;
        label9.Text = WinTexts.TaskEditorForm_Label9;
        label2.Text = WinTexts.TaskEditorForm_Label2;
        label11.Text = WinTexts.TaskEditorForm_Label11;
        tabPageMoreDetails.Text = WinTexts.TaskEditorForm_TabPageMoreDetails;
        label1.Text = WinTexts.TaskEditorForm_Label1;
        label8.Text = WinTexts.TaskEditorForm_Label8;
        label7.Text = WinTexts.TaskEditorForm_Label7;
        label6.Text = WinTexts.TaskEditorForm_Label6;
        label5.Text = WinTexts.TaskEditorForm_Label5;
        label4.Text = WinTexts.TaskEditorForm_Label4;
        Text = WinTexts.TaskEditorForm_Text;
    }
}
