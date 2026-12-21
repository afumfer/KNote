using MSDN.Html.Editor.Resources;

namespace MSDN.Html.Editor;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class EnterHrefForm
{
    private void ApplyTexts()
    {
        bInsert.Text = HtmlEditorTexts.EnterHrefForm_BInsert;
        bRemove.Text = HtmlEditorTexts.EnterHrefForm_BRemove;
        bCancel.Text = HtmlEditorTexts.EnterHrefForm_BCancel;
        labelText.Text = HtmlEditorTexts.EnterHrefForm_LabelText;
        labelHref.Text = HtmlEditorTexts.EnterHrefForm_LabelHref;
        labelTarget.Text = HtmlEditorTexts.EnterHrefForm_LabelTarget;
        Text = HtmlEditorTexts.EnterHrefForm_Text;
    }
}
