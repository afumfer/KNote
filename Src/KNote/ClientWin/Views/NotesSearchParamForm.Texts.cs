using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NotesSearchParamForm
{
    private void ApplyTexts()
    {
        labelHelp.Text = WinTexts.NotesSearchParamForm_LabelHelp;
        checkSearchInDescription.Text = WinTexts.NotesSearchParamForm_CheckSearchInDescription;
        checkSearchInNoteTasks.Text = WinTexts.NotesSearchParamForm_CheckSearchInNoteTasks;
        checkSearchInResources.Text = WinTexts.NotesSearchParamForm_CheckSearchInResources;
        labelResourceKind.Text = WinTexts.NotesSearchParamForm_LabelResourceKind;
        labelSearchMode.Text = WinTexts.NotesSearchParamForm_LabelSearchMode;
        radioSearchWords.Text = WinTexts.NotesSearchParamForm_RadioSearchWords;
        radioSearchMeaning.Text = WinTexts.NotesSearchParamForm_RadioSearchMeaning;
        buttonClean.Text = WinTexts.NotesSearchParamForm_ButtonClean;
        label2.Text = WinTexts.NotesSearchParamForm_Label2;
        buttonSearch.Text = WinTexts.NotesSearchParamForm_ButtonSearch;
        label1.Text = WinTexts.NotesSearchParamForm_Label1;
        buttonCancel.Text = WinTexts.NotesSearchParamForm_ButtonCancel;
        buttonAccept.Text = WinTexts.NotesSearchParamForm_ButtonAccept;
        Text = WinTexts.NotesSearchParamForm_Text;
    }
}
