using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class LongDocumentSummaryForm
{
    private void ApplyTexts()
    {
        labelFile.Text = WinTexts.LongDocumentSummaryForm_LabelFile;
        labelIntro.Text = WinTexts.LongDocumentSummaryForm_LabelIntro;
        labelLanguage.Text = WinTexts.LongDocumentSummaryForm_LabelLanguage;
        labelLanguageHelp.Text = WinTexts.LongDocumentSummaryForm_LabelLanguageHelp;
        labelLength.Text = WinTexts.LongDocumentSummaryForm_LabelLength;
        buttonContinue.Text = WinTexts.LongDocumentSummaryForm_ButtonContinue;
        labelModel.Text = WinTexts.LongDocumentSummaryForm_LabelModel;
        buttonEstimate.Text = WinTexts.LongDocumentSummaryForm_ButtonEstimate;
        buttonTranscribeFirst.Text = WinTexts.LongDocumentSummaryForm_ButtonTranscribeFirst;
        buttonOpenNote.Text = WinTexts.LongDocumentSummaryForm_ButtonOpenNote;
        buttonGenerate.Text = WinTexts.LongDocumentSummaryForm_ButtonGenerate;
        buttonCancelRun.Text = WinTexts.LongDocumentSummaryForm_ButtonCancelRun;
        buttonClose.Text = WinTexts.LongDocumentSummaryForm_ButtonClose;
        Text = WinTexts.LongDocumentSummaryForm_Text;
    }
}
