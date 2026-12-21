using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class ChatRoomThreadNewForm
{
    private void ApplyTexts()
    {
        labelTopic.Text = WinTexts.ChatRoomThreadNewForm_LabelTopic;
        labelHelp.Text = WinTexts.ChatRoomThreadNewForm_LabelHelp;
        buttonAccept.Text = WinTexts.ChatRoomThreadNewForm_ButtonAccept;
        buttonCancel.Text = WinTexts.ChatRoomThreadNewForm_ButtonCancel;
        Text = WinTexts.ChatRoomThreadNewForm_Text;
    }
}
