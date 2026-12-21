using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class RepositorySemanticIndexForm
{
    private void ApplyTexts()
    {
        labelDescription.Text = WinTexts.RepositorySemanticIndexForm_LabelDescription;
        labelOtherIndexes.Text = WinTexts.RepositorySemanticIndexForm_LabelOtherIndexes;
        buttonDeleteIndex.Text = WinTexts.RepositorySemanticIndexForm_ButtonDeleteIndex;
        buttonCancelRun.Text = WinTexts.RepositorySemanticIndexForm_ButtonCancelRun;
        buttonRebuild.Text = WinTexts.RepositorySemanticIndexForm_ButtonRebuild;
        buttonRun.Text = WinTexts.RepositorySemanticIndexForm_ButtonRun;
        Text = WinTexts.RepositorySemanticIndexForm_Text;
    }
}
