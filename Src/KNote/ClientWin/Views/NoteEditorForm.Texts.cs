using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NoteEditorForm
{
    private void ApplyTexts()
    {
        toolBarNoteEditor.Text = WinTexts.NoteEditorForm_ToolBarNoteEditor;
        buttonSave.Text = WinTexts.NoteEditorForm_ButtonSave;
        buttonDelete.Text = WinTexts.NoteEditorForm_ButtonDelete;
        buttonUndo.Text = WinTexts.NoteEditorForm_ButtonUndo;
        buttonUndo.ToolTipText = WinTexts.NoteEditorForm_ButtonUndo_ToolTipText;
        buttonPostIt.Text = WinTexts.NoteEditorForm_ButtonPostIt;
        buttonCheck.Text = WinTexts.NoteEditorForm_ButtonCheck;
        buttonPrint.Text = WinTexts.NoteEditorForm_ButtonPrint;
        buttonPrint.ToolTipText = WinTexts.NoteEditorForm_ButtonPrint_ToolTipText;
        buttonTextSearch.Text = WinTexts.NoteEditorForm_ButtonTextSearch;
        buttonTextSearchNext.Text = WinTexts.NoteEditorForm_ButtonTextSearchNext;
        buttonAddTaskSelectedText.Text = WinTexts.NoteEditorForm_ButtonAddTaskSelectedText;
        buttonInsertTemplate.Text = WinTexts.NoteEditorForm_ButtonInsertTemplate;
        buttonKNoteAssistant.Text = WinTexts.NoteEditorForm_ButtonKNoteAssistant;
        buttonExecuteKntScript.Text = WinTexts.NoteEditorForm_ButtonExecuteKntScript;
        buttonExecuteKntScriptInNewTask.Text = WinTexts.NoteEditorForm_ButtonExecuteKntScriptInNewTask;
        buttonExecuteKntScriptStdOutConsole.Text = WinTexts.NoteEditorForm_ButtonExecuteKntScriptStdOutConsole;
        buttonInsertCode.Text = WinTexts.NoteEditorForm_ButtonInsertCode;
        buttonLockFormat.Text = WinTexts.NoteEditorForm_ButtonLockFormat;
        tabBasicData.Text = WinTexts.NoteEditorForm_TabBasicData;
        toolDescription.Text = WinTexts.NoteEditorForm_ToolDescription;
        toolDescriptionHtmlTitle1.Text = WinTexts.NoteEditorForm_ToolDescriptionHtmlTitle1;
        toolDescriptionHtmlTitle2.Text = WinTexts.NoteEditorForm_ToolDescriptionHtmlTitle2;
        toolDescriptionHtmlTitle3.Text = WinTexts.NoteEditorForm_ToolDescriptionHtmlTitle3;
        toolDescriptionHtmlTitle4.Text = WinTexts.NoteEditorForm_ToolDescriptionHtmlTitle4;
        toolDescriptionHtmlEdit.Text = WinTexts.NoteEditorForm_ToolDescriptionHtmlEdit;
        toolDescriptionMarkdownH1.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownH1;
        toolDescriptionMarkdownH2.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownH2;
        toolDescriptionMarkdownH3.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownH3;
        toolDescriptionMarkdownH4.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownH4;
        toolDescriptionMarkdownBold.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownBold;
        toolDescriptionMarkdownStrikethrough.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownStrikethrough;
        toolDescriptionMarkdownItalic.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownItalic;
        toolDescriptionMarkdownList.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownList;
        toolDescriptionMarkdownListOrdered.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownListOrdered;
        toolDescriptionMarkdownLine.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownLine;
        toolDescriptionMarkdownLink.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownLink;
        toolDescriptionMarkdownImage.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownImage;
        toolDescriptionMarkdownTable.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownTable;
        toolDescriptionMarkdownCode.Text = WinTexts.NoteEditorForm_ToolDescriptionMarkdownCode;
        toolDescriptionUploadResource.Text = WinTexts.NoteEditorForm_ToolDescriptionUploadResource;
        toolDescriptionUploadResourceFromClipboard.Text = WinTexts.NoteEditorForm_ToolDescriptionUploadResourceFromClipboard;
        buttonNavigate.Text = WinTexts.NoteEditorForm_ButtonNavigate;
        buttonViewHtml.Text = WinTexts.NoteEditorForm_ButtonViewHtml;
        labelContent.Text = WinTexts.NoteEditorForm_LabelContent;
        label8.Text = WinTexts.NoteEditorForm_Label8;
        label7.Text = WinTexts.NoteEditorForm_Label7;
        label3.Text = WinTexts.NoteEditorForm_Label3;
        label2.Text = WinTexts.NoteEditorForm_Label2;
        label1.Text = WinTexts.NoteEditorForm_Label1;
        tabAttributes.Text = WinTexts.NoteEditorForm_TabAttributes;
        toolTipHelps.SetToolTip(buttonDeleteType, WinTexts.NoteEditorForm_ButtonDeleteType_ToolTip);
        toolTipHelps.SetToolTip(buttonNoteType, WinTexts.NoteEditorForm_ButtonNoteType_ToolTip);
        label15.Text = WinTexts.NoteEditorForm_Label15;
        label10.Text = WinTexts.NoteEditorForm_Label10;
        tabResources.Text = WinTexts.NoteEditorForm_TabResources;
        tabResources.ToolTipText = WinTexts.NoteEditorForm_TabResources_ToolTipText;
        label12.Text = WinTexts.NoteEditorForm_Label12;
        buttonDescribePhotos.Text = WinTexts.NoteEditorForm_ButtonDescribePhotos;
        toolTipHelps.SetToolTip(buttonDescribePhotos, WinTexts.NoteEditorForm_ButtonDescribePhotos_ToolTip);
        toolTipHelps.SetToolTip(buttonResourceAdd, WinTexts.NoteEditorForm_ButtonResourceAdd_ToolTip);
        toolTipHelps.SetToolTip(buttonInsertLink, WinTexts.NoteEditorForm_ButtonInsertLink_ToolTip);
        toolTipHelps.SetToolTip(buttonSaveResource, WinTexts.NoteEditorForm_ButtonSaveResource_ToolTip);
        linkViewFile.Text = WinTexts.NoteEditorForm_LinkViewFile;
        labelPreview.Text = WinTexts.NoteEditorForm_LabelPreview;
        tabActivities.Text = WinTexts.NoteEditorForm_TabActivities;
        label11.Text = WinTexts.NoteEditorForm_Label11;
        label16.Text = WinTexts.NoteEditorForm_Label16;
        tabAlarms.Text = WinTexts.NoteEditorForm_TabAlarms;
        label4.Text = WinTexts.NoteEditorForm_Label4;
        tabCode.Text = WinTexts.NoteEditorForm_TabCode;
        labelCodeType.Text = WinTexts.NoteEditorForm_LabelCodeType;
        labelScriptCode.Text = WinTexts.NoteEditorForm_LabelScriptCode;
        tabTraceNotes.Text = WinTexts.NoteEditorForm_TabTraceNotes;
        label14.Text = WinTexts.NoteEditorForm_Label14;
        label13.Text = WinTexts.NoteEditorForm_Label13;
        Text = WinTexts.NoteEditorForm_Text;
    }
}
