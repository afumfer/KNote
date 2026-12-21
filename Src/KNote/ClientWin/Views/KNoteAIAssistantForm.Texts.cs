using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class KNoteAIAssistantForm
{
    private void ApplyTexts()
    {
        toolStripStatusServiceRef.Text = WinTexts.KNoteAIAssistantForm_ToolStripStatusServiceRef;
        toolStripStatusLabelTokens.Text = WinTexts.KNoteAIAssistantForm_ToolStripStatusLabelTokens;
        labelSessions.Text = WinTexts.KNoteAIAssistantForm_LabelSessions;
        buttonNavigate.Text = WinTexts.KNoteAIAssistantForm_ButtonNavigate;
        labelResult.Text = WinTexts.KNoteAIAssistantForm_LabelResult;
        buttonNewSession.Text = WinTexts.KNoteAIAssistantForm_ButtonNewSession;
        buttonAttach.Text = WinTexts.KNoteAIAssistantForm_ButtonAttach;
        labelPrompt.Text = WinTexts.KNoteAIAssistantForm_LabelPrompt;
        buttonSend.Text = WinTexts.KNoteAIAssistantForm_ButtonSend;
        menuAssistant.Text = WinTexts.KNoteAIAssistantForm_MenuAssistant;
        menuActions.Text = WinTexts.KNoteAIAssistantForm_MenuActions;
        menuSend.Text = WinTexts.KNoteAIAssistantForm_MenuSend;
        menuNewSession.Text = WinTexts.KNoteAIAssistantForm_MenuNewSession;
        menuModel.Text = WinTexts.KNoteAIAssistantForm_MenuModel;
        menuNavigateView.Text = WinTexts.KNoteAIAssistantForm_MenuNavigateView;
        menuMarkdownView.Text = WinTexts.KNoteAIAssistantForm_MenuMarkdownView;
        menuOptions.Text = WinTexts.KNoteAIAssistantForm_MenuOptions;
        menuGetStream.Text = WinTexts.KNoteAIAssistantForm_MenuGetStream;
        menuGetCompletion.Text = WinTexts.KNoteAIAssistantForm_MenuGetCompletion;
        menuCatalogPrompts.Text = WinTexts.KNoteAIAssistantForm_MenuCatalogPrompts;
        menuViewSystem.Text = WinTexts.KNoteAIAssistantForm_MenuViewSystem;
        menuShowModelInfo.Text = WinTexts.KNoteAIAssistantForm_MenuShowModelInfo;
        menuManageModels.Text = WinTexts.KNoteAIAssistantForm_MenuManageModels;
        Text = WinTexts.KNoteAIAssistantForm_Text;
    }
}
