using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class NotesFilterParamForm
{
    private void ApplyTexts()
    {
        labelModified.Text = WinTexts.NotesFilterParamForm_LabelModified;
        labelMeaningText.Text = WinTexts.NotesFilterParamForm_LabelMeaningText;
        columnAttribute.Text = WinTexts.NotesFilterParamForm_ColumnAttribute;
        columnValue.Text = WinTexts.NotesFilterParamForm_ColumnValue;
        labelAttributes.Text = WinTexts.NotesFilterParamForm_LabelAttributes;
        checkIncludeChildFolders.Text = WinTexts.NotesFilterParamForm_CheckIncludeChildFolders;
        labelFolder.Text = WinTexts.NotesFilterParamForm_LabelFolder;
        labelNoteType.Text = WinTexts.NotesFilterParamForm_LabelNoteType;
        labelTags.Text = WinTexts.NotesFilterParamForm_LabelTags;
        checkDescriptionInTasks.Text = WinTexts.NotesFilterParamForm_CheckDescriptionInTasks;
        checkDescriptionInResources.Text = WinTexts.NotesFilterParamForm_CheckDescriptionInResources;
        labelDescription.Text = WinTexts.NotesFilterParamForm_LabelDescription;
        labelTopic.Text = WinTexts.NotesFilterParamForm_LabelTopic;
        labelSavedFilters.Text = WinTexts.NotesFilterParamForm_LabelSavedFilters;
        buttonSaveFilter.Text = WinTexts.NotesFilterParamForm_ButtonSaveFilter;
        buttonSaveAsNewFilter.Text = WinTexts.NotesFilterParamForm_ButtonSaveAsNewFilter;
        labelHelp.Text = WinTexts.NotesFilterParamForm_LabelHelp;
        labelRepository.Text = WinTexts.NotesFilterParamForm_LabelRepository;
        buttonClean.Text = WinTexts.NotesFilterParamForm_ButtonClean;
        buttonFilter.Text = WinTexts.NotesFilterParamForm_ButtonFilter;
        buttonCancel.Text = WinTexts.NotesFilterParamForm_ButtonCancel;
        buttonAccept.Text = WinTexts.NotesFilterParamForm_ButtonAccept;
        Text = WinTexts.NotesFilterParamForm_Text;
    }
}
