using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class KntChatForm
{
    private void ApplyTexts()
    {
        toolStripStatusConnection.Text = WinTexts.KntChatForm_ToolStripStatusConnection;
        toolStripStatusUser.Text = WinTexts.KntChatForm_ToolStripStatusUser;
        toolStripStatusServer.Text = WinTexts.KntChatForm_ToolStripStatusServer;
        buttonUnfollow.Text = WinTexts.KntChatForm_ButtonUnfollow;
        labelThread.Text = WinTexts.KntChatForm_LabelThread;
        labelMessage.Text = WinTexts.KntChatForm_LabelMessage;
        buttonSend.Text = WinTexts.KntChatForm_ButtonSend;
        buttonSendImage.Text = WinTexts.KntChatForm_ButtonSendImage;
        labelThreads.Text = WinTexts.KntChatForm_LabelThreads;
        buttonNewThread.Text = WinTexts.KntChatForm_ButtonNewThread;
        labelRepository.Text = WinTexts.KntChatForm_LabelRepository;
        menuChatRoom.Text = WinTexts.KntChatForm_MenuChatRoom;
        menuActions.Text = WinTexts.KntChatForm_MenuActions;
        menuSend.Text = WinTexts.KntChatForm_MenuSend;
        menuSendImage.Text = WinTexts.KntChatForm_MenuSendImage;
        menuNewThread.Text = WinTexts.KntChatForm_MenuNewThread;
        menuUnfollow.Text = WinTexts.KntChatForm_MenuUnfollow;
        menuReconnect.Text = WinTexts.KntChatForm_MenuReconnect;
        Text = WinTexts.KntChatForm_Text;
    }
}
