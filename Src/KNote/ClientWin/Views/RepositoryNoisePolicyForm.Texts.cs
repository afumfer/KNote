using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class RepositoryNoisePolicyForm
{
    private void ApplyTexts()
    {
        labelTypes.Text = WinTexts.RepositoryNoisePolicyForm_LabelTypes;
        labelNoTypes.Text = WinTexts.RepositoryNoisePolicyForm_LabelNoTypes;
        labelFolders.Text = WinTexts.RepositoryNoisePolicyForm_LabelFolders;
        buttonAddFolder.Text = WinTexts.RepositoryNoisePolicyForm_ButtonAddFolder;
        buttonRemoveFolder.Text = WinTexts.RepositoryNoisePolicyForm_ButtonRemoveFolder;
        buttonCountAgain.Text = WinTexts.RepositoryNoisePolicyForm_ButtonCountAgain;
        buttonDiscard.Text = WinTexts.RepositoryNoisePolicyForm_ButtonDiscard;
        buttonSave.Text = WinTexts.RepositoryNoisePolicyForm_ButtonSave;
        Text = WinTexts.RepositoryNoisePolicyForm_Text;
    }
}
