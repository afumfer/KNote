using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class AtlasForm
{
    private void ApplyTexts()
    {
        labelHelp.Text = WinTexts.AtlasForm_LabelHelp;
        labelRepository.Text = WinTexts.AtlasForm_LabelRepository;
        tabProfile.Text = WinTexts.AtlasForm_TabProfile;
        labelProfileHelp.Text = WinTexts.AtlasForm_LabelProfileHelp;
        buttonCreateProfile.Text = WinTexts.AtlasForm_ButtonCreateProfile;
        buttonOpenProfile.Text = WinTexts.AtlasForm_ButtonOpenProfile;
        buttonFillProfile.Text = WinTexts.AtlasForm_ButtonFillProfile;
        tabGlossary.Text = WinTexts.AtlasForm_TabGlossary;
        labelGlossaryHelp.Text = WinTexts.AtlasForm_LabelGlossaryHelp;
        buttonCreateGlossary.Text = WinTexts.AtlasForm_ButtonCreateGlossary;
        buttonOpenGlossary.Text = WinTexts.AtlasForm_ButtonOpenGlossary;
        tabProposals.Text = WinTexts.AtlasForm_TabProposals;
        tabTasks.Text = WinTexts.AtlasForm_TabTasks;
        labelTasksHelp.Text = WinTexts.AtlasForm_LabelTasksHelp;
        columnTask.Text = WinTexts.AtlasForm_ColumnTask;
        columnState.Text = WinTexts.AtlasForm_ColumnState;
        buttonKNote.Text = WinTexts.AtlasForm_ButtonKNote;
        buttonCustomize.Text = WinTexts.AtlasForm_ButtonCustomize;
        tabPrompt.Text = WinTexts.AtlasForm_TabPrompt;
        labelPromptHelp.Text = WinTexts.AtlasForm_LabelPromptHelp;
        labelTask.Text = WinTexts.AtlasForm_LabelTask;
        labelTest.Text = WinTexts.AtlasForm_LabelTest;
        buttonTry.Text = WinTexts.AtlasForm_ButtonTry;
        buttonClose.Text = WinTexts.AtlasForm_ButtonClose;
    }
}
