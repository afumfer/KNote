using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class RepositoryPeriodSummaryForm
{
    private void ApplyTexts()
    {
        labelFrom.Text = WinTexts.RepositoryPeriodSummaryForm_LabelFrom;
        checkFromBeginning.Text = WinTexts.RepositoryPeriodSummaryForm_CheckFromBeginning;
        labelTo.Text = WinTexts.RepositoryPeriodSummaryForm_LabelTo;
        labelFolder.Text = WinTexts.RepositoryPeriodSummaryForm_LabelFolder;
        labelKeywords.Text = WinTexts.RepositoryPeriodSummaryForm_LabelKeywords;
        labelMeaning.Text = WinTexts.RepositoryPeriodSummaryForm_LabelMeaning;
        buttonReview.Text = WinTexts.RepositoryPeriodSummaryForm_ButtonReview;
        linkRelevance.Text = WinTexts.RepositoryPeriodSummaryForm_LinkRelevance;
        labelSummary.Text = WinTexts.RepositoryPeriodSummaryForm_LabelSummary;
        labelSubject.Text = WinTexts.RepositoryPeriodSummaryForm_LabelSubject;
        labelWords.Text = WinTexts.RepositoryPeriodSummaryForm_LabelWords;
        labelLanguage.Text = WinTexts.RepositoryPeriodSummaryForm_LabelLanguage;
        labelModel.Text = WinTexts.RepositoryPeriodSummaryForm_LabelModel;
        labelConcepts.Text = WinTexts.RepositoryPeriodSummaryForm_LabelConcepts;
        linkOpenNote.Text = WinTexts.RepositoryPeriodSummaryForm_LinkOpenNote;
        buttonCancelSummary.Text = WinTexts.RepositoryPeriodSummaryForm_ButtonCancelSummary;
        buttonEstimate.Text = WinTexts.RepositoryPeriodSummaryForm_ButtonEstimate;
        buttonGenerate.Text = WinTexts.RepositoryPeriodSummaryForm_ButtonGenerate;
        buttonClassify.Text = WinTexts.RepositoryPeriodSummaryForm_ButtonClassify;
        buttonCancelClassify.Text = WinTexts.RepositoryPeriodSummaryForm_ButtonCancelClassify;
        Text = WinTexts.RepositoryPeriodSummaryForm_Text;
    }
}
