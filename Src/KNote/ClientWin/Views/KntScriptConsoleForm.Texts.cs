using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class KntScriptConsoleForm
{
    private void ApplyTexts()
    {
        toolStripConsole.Text = WinTexts.KntScriptConsoleForm_ToolStripConsole;
        buttonNew.Text = WinTexts.KntScriptConsoleForm_ButtonNew;
        buttonOpen.Text = WinTexts.KntScriptConsoleForm_ButtonOpen;
        buttonSave.Text = WinTexts.KntScriptConsoleForm_ButtonSave;
        buttonInsertCode.Text = WinTexts.KntScriptConsoleForm_ButtonInsertCode;
        labelLanguage.Text = WinTexts.KntScriptConsoleForm_LabelLanguage;
        buttonRun.Text = WinTexts.KntScriptConsoleForm_ButtonRun;
        buttonRunIntegrated.Text = WinTexts.KntScriptConsoleForm_ButtonRunIntegrated;
        buttonRunStdOut.Text = WinTexts.KntScriptConsoleForm_ButtonRunStdOut;
        labelInput.Text = WinTexts.KntScriptConsoleForm_LabelInput;
        buttonCloseInput.Text = WinTexts.KntScriptConsoleForm_ButtonCloseInput;
        Text = WinTexts.KntScriptConsoleForm_Text;
    }
}
