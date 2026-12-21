using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class RepositoryAiModelsForm
{
    private void ApplyTexts()
    {
        labelDescription.Text = WinTexts.RepositoryAiModelsForm_LabelDescription;
        labelEmbeddingModel.Text = WinTexts.RepositoryAiModelsForm_LabelEmbeddingModel;
        labelDimensions.Text = WinTexts.RepositoryAiModelsForm_LabelDimensions;
        labelQueryInstruction.Text = WinTexts.RepositoryAiModelsForm_LabelQueryInstruction;
        labelLlmModel.Text = WinTexts.RepositoryAiModelsForm_LabelLlmModel;
        buttonSave.Text = WinTexts.RepositoryAiModelsForm_ButtonSave;
        buttonManageProviders.Text = WinTexts.RepositoryAiModelsForm_ButtonManageProviders;
        Text = WinTexts.RepositoryAiModelsForm_Text;
    }
}
