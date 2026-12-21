using MSDN.Html.Editor.Resources;

namespace MSDN.Html.Editor;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class FindReplaceForm
{
    private void ApplyTexts()
    {
        tabFind.Text = HtmlEditorTexts.FindReplaceForm_TabFind;
        tabFind.ToolTipText = HtmlEditorTexts.FindReplaceForm_TabFind_ToolTipText;
        tabReplace.Text = HtmlEditorTexts.FindReplaceForm_TabReplace;
        tabReplace.ToolTipText = HtmlEditorTexts.FindReplaceForm_TabReplace_ToolTipText;
        labelFind.Text = HtmlEditorTexts.FindReplaceForm_LabelFind;
        bCancel.Text = HtmlEditorTexts.FindReplaceForm_BCancel;
        bFindNext.Text = HtmlEditorTexts.FindReplaceForm_BFindNext;
        labelReplace.Text = HtmlEditorTexts.FindReplaceForm_LabelReplace;
        bReplaceAll.Text = HtmlEditorTexts.FindReplaceForm_BReplaceAll;
        bReplace.Text = HtmlEditorTexts.FindReplaceForm_BReplace;
        bOptions.Text = HtmlEditorTexts.FindReplaceForm_BOptions;
        optionMatchCase.Text = HtmlEditorTexts.FindReplaceForm_OptionMatchCase;
        optionMatchWhole.Text = HtmlEditorTexts.FindReplaceForm_OptionMatchWhole;
        Text = HtmlEditorTexts.FindReplaceForm_Text;
    }
}
