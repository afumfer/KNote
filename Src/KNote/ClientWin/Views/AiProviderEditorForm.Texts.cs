using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class AiProviderEditorForm
{
    private void ApplyTexts()
    {
        labelHost.Text = WinTexts.AiProviderEditorForm_LabelHost;
        labelApiKey.Text = WinTexts.AiProviderEditorForm_LabelApiKey;
        labelModelName.Text = WinTexts.AiProviderEditorForm_LabelModelName;
        labelProvider.Text = WinTexts.AiProviderEditorForm_LabelProvider;
        labelAlias.Text = WinTexts.AiProviderEditorForm_LabelAlias;
        labelKind.Text = WinTexts.AiProviderEditorForm_LabelKind;
        labelContextWindow.Text = WinTexts.AiProviderEditorForm_LabelContextWindow;
        labelWebSearchApiKey.Text = WinTexts.AiProviderEditorForm_LabelWebSearchApiKey;
        buttonCancel.Text = WinTexts.AiProviderEditorForm_ButtonCancel;
        buttonAccept.Text = WinTexts.AiProviderEditorForm_ButtonAccept;
        buttonTest.Text = WinTexts.AiProviderEditorForm_ButtonTest;
        Text = WinTexts.AiProviderEditorForm_Text;
    }
}
