using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class ReportPreviewForm
{
    private void ApplyTexts()
    {
        buttonPrint.Text = WinTexts.ReportPreviewForm_ButtonPrint;
        buttonPrint.ToolTipText = WinTexts.ReportPreviewForm_ButtonPrint_ToolTipText;
        buttonSavePdf.Text = WinTexts.ReportPreviewForm_ButtonSavePdf;
        buttonSavePdf.ToolTipText = WinTexts.ReportPreviewForm_ButtonSavePdf_ToolTipText;
        buttonZoomOut.Text = WinTexts.ReportPreviewForm_ButtonZoomOut;
        buttonZoomIn.Text = WinTexts.ReportPreviewForm_ButtonZoomIn;
        buttonClose.Text = WinTexts.ReportPreviewForm_ButtonClose;
        Text = WinTexts.ReportPreviewForm_Text;
    }
}
