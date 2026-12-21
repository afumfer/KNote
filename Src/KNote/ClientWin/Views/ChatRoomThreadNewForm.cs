using KNote.ClientWin.Utils;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The topic of a new chat room thread, asked by KntChatForm (the thread is created by KntChatCtrl).
public partial class ChatRoomThreadNewForm : KntForm
{
    public ChatRoomThreadNewForm()
    {
        InitializeComponent();
        ApplyTexts();
        TextsLayout.FitWindow(this, this);
        textTopic.MaxLength = ChatRoomThreadInfoDto.MaxTopicLength;
    }

    public string Topic => textTopic.Text.Trim();

    private void buttonAccept_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(textTopic.Text))
        {
            ShowInfo(WinTexts.ChatRoomThreadNew_TheTopicOfTheThreadIs);
            textTopic.Focus();
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
