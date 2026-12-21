using MSDN.Html.Editor.Resources;

namespace MSDN.Html.Editor;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class EditHtmlForm
{
    private void ApplyTexts()
    {
        bOK.Text = HtmlEditorTexts.EditHtmlForm_BOK;
        bCancel.Text = HtmlEditorTexts.EditHtmlForm_BCancel;
        Text = HtmlEditorTexts.EditHtmlForm_Text;
    }
}
