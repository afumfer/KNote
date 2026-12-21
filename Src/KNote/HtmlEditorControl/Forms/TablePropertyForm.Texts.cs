using MSDN.Html.Editor.Resources;

namespace MSDN.Html.Editor;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class TablePropertyForm
{
    private void ApplyTexts()
    {
        bCancel.Text = HtmlEditorTexts.TablePropertyForm_BCancel;
        bInsert.Text = HtmlEditorTexts.TablePropertyForm_BInsert;
        groupCaption.Text = HtmlEditorTexts.TablePropertyForm_GroupCaption;
        labelLocation.Text = HtmlEditorTexts.TablePropertyForm_LabelLocation;
        labelCaptionAlign.Text = HtmlEditorTexts.TablePropertyForm_LabelCaptionAlign;
        labelCaption.Text = HtmlEditorTexts.TablePropertyForm_LabelCaption;
        groupLayout.Text = HtmlEditorTexts.TablePropertyForm_GroupLayout;
        labelSpacing.Text = HtmlEditorTexts.TablePropertyForm_LabelSpacing;
        labelPadding.Text = HtmlEditorTexts.TablePropertyForm_LabelPadding;
        labelRowColumn.Text = HtmlEditorTexts.TablePropertyForm_LabelRowColumn;
        radioWidthPixel.Text = HtmlEditorTexts.TablePropertyForm_RadioWidthPixel;
        radioWidthPercent.Text = HtmlEditorTexts.TablePropertyForm_RadioWidthPercent;
        labelWidth.Text = HtmlEditorTexts.TablePropertyForm_LabelWidth;
        groupTable.Text = HtmlEditorTexts.TablePropertyForm_GroupTable;
        labelBorderAlign.Text = HtmlEditorTexts.TablePropertyForm_LabelBorderAlign;
        labelBorderSize.Text = HtmlEditorTexts.TablePropertyForm_LabelBorderSize;
        Text = HtmlEditorTexts.TablePropertyForm_Text;
    }
}
