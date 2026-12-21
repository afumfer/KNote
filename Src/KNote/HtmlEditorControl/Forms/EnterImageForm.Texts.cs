using MSDN.Html.Editor.Resources;

namespace MSDN.Html.Editor;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class EnterImageForm
{
    private void ApplyTexts()
    {
        bInsert.Text = HtmlEditorTexts.EnterImageForm_BInsert;
        bCancel.Text = HtmlEditorTexts.EnterImageForm_BCancel;
        labelText.Text = HtmlEditorTexts.EnterImageForm_LabelText;
        labelHref.Text = HtmlEditorTexts.EnterImageForm_LabelHref;
        labelAlign.Text = HtmlEditorTexts.EnterImageForm_LabelAlign;
        Text = HtmlEditorTexts.EnterImageForm_Text;
    }
}
