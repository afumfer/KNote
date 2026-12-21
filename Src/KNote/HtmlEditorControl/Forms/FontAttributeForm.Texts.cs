using MSDN.Html.Editor.Resources;

namespace MSDN.Html.Editor;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class FontAttributeForm
{
    private void ApplyTexts()
    {
        bCancel.Text = HtmlEditorTexts.FontAttributeForm_BCancel;
        bApply.Text = HtmlEditorTexts.FontAttributeForm_BApply;
        checkBold.Text = HtmlEditorTexts.FontAttributeForm_CheckBold;
        checkUnderline.Text = HtmlEditorTexts.FontAttributeForm_CheckUnderline;
        checkItalic.Text = HtmlEditorTexts.FontAttributeForm_CheckItalic;
        labelSize.Text = HtmlEditorTexts.FontAttributeForm_LabelSize;
        checkStrikeout.Text = HtmlEditorTexts.FontAttributeForm_CheckStrikeout;
        checkSubscript.Text = HtmlEditorTexts.FontAttributeForm_CheckSubscript;
        checkSuperscript.Text = HtmlEditorTexts.FontAttributeForm_CheckSuperscript;
        labelName.Text = HtmlEditorTexts.FontAttributeForm_LabelName;
        labelSample.Text = HtmlEditorTexts.FontAttributeForm_LabelSample;
        Text = HtmlEditorTexts.FontAttributeForm_Text;
    }
}
