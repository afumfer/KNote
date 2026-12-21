using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class PostItPropertiesForm
{
    private void ApplyTexts()
    {
        buttonCancel.Text = WinTexts.PostItPropertiesForm_ButtonCancel;
        buttonAccept.Text = WinTexts.PostItPropertiesForm_ButtonAccept;
        buttonCaptionTextColor.Text = WinTexts.PostItPropertiesForm_ButtonCaptionTextColor;
        buttonNoteFont.Text = WinTexts.PostItPropertiesForm_ButtonNoteFont;
        buttonNoteColor.Text = WinTexts.PostItPropertiesForm_ButtonNoteColor;
        buttonLightGray.Text = WinTexts.PostItPropertiesForm_ButtonLightGray;
        buttonDark.Text = WinTexts.PostItPropertiesForm_ButtonDark;
        label2.Text = WinTexts.PostItPropertiesForm_Label2;
        buttonCaptionColor.Text = WinTexts.PostItPropertiesForm_ButtonCaptionColor;
        labelCaption.Text = WinTexts.PostItPropertiesForm_LabelCaption;
        buttonYellow.Text = WinTexts.PostItPropertiesForm_ButtonYellow;
        label1.Text = WinTexts.PostItPropertiesForm_Label1;
        Text = WinTexts.PostItPropertiesForm_Text;
    }
}
