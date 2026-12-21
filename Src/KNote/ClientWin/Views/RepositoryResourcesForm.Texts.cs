using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class RepositoryResourcesForm
{
    private void ApplyTexts()
    {
        checkPhotos.Text = WinTexts.RepositoryResourcesForm_CheckPhotos;
        checkDocuments.Text = WinTexts.RepositoryResourcesForm_CheckDocuments;
        checkPages.Text = WinTexts.RepositoryResourcesForm_CheckPages;
        checkOcrPages.Text = WinTexts.RepositoryResourcesForm_CheckOcrPages;
        buttonCancelRun.Text = WinTexts.RepositoryResourcesForm_ButtonCancelRun;
        buttonRun.Text = WinTexts.RepositoryResourcesForm_ButtonRun;
        Text = WinTexts.RepositoryResourcesForm_Text;
    }
}
