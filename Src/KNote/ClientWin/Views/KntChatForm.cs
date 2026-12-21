using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model;
using KNote.Model.Dto;
using KntIcons;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The chat room (KntChatCtrl), laid out as the AI assistant: the conversation of the thread shown (WebView2, see
// ChatRoomWebRenderer) over the message box, and the threads on the right. Images are sent with the Image button,
// pasted into the message box (Ctrl+V) or dropped on it. Closing it only hides it: the ctrl keeps receiving messages
// while the app is open, and shows it again when one arrives.
public partial class KntChatForm : KntForm, IViewChatRoom
{
    #region Private fields

    private readonly KntChatCtrl _ctrl;
    private readonly ChatRoomWebRenderer _conversation;
    private readonly ConversationFilterPanel _threadsFilter;
    // The menu items with a keyboard shortcut, by its text (AiChatHtml.ShortcutText).
    private readonly Dictionary<string, ToolStripMenuItem> _menuShortcuts;
    private static string ViewCaptionText => WinTexts.KntChatForm_Text;
    private static string NoThreadText => WinTexts.Chat_ChooseAThreadOnTheRight;
    // Part of the window the threads panel takes the first time (later, the width the user left).
    private const double ThreadsPanelShare = 0.25;
    // The threads list is being filled or its selection set from code: not the user choosing a thread.
    private bool _syncingThreads;
    private bool _boundsRestored;
    private bool _panelsLaidOut;
    // The thread on screen, to tell a new thread from the same one with new messages.
    private Guid? _shownThreadId;

    #endregion

    #region Constructor

    public KntChatForm(KntChatCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();

        buttonSend.SetKntIcon(KntIcon.Send);
        buttonSendImage.SetKntIcon(KntIcon.Image);
        buttonNewThread.SetKntIcon(KntIcon.Add);
        buttonUnfollow.SetKntIcon(KntIcon.Close);
        TextsLayout.FitButtons(buttonSend, buttonSendImage, buttonNewThread, buttonUnfollow);

        _ctrl = ctrl;

        ListViewStyle.ApplyStandard(listViewThreads);
        listViewThreads.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        listViewThreads.ShowItemToolTips = true;
        listViewThreads.Columns.Add(WinTexts.Chat_Thread, LogicalToDeviceUnits(140), HorizontalAlignment.Left);
        listViewThreads.Columns.Add(WinTexts.Chat_NewMessages, LogicalToDeviceUnits(38), HorizontalAlignment.Right);
        listViewThreads.Columns.Add(WinTexts.Chat_Activity, LogicalToDeviceUnits(70), HorizontalAlignment.Left);
        ListViewColumnResizer.Attach(listViewThreads, 0);
        _threadsFilter = new ConversationFilterPanel(_ctrl.ThreadsFilter);
        _threadsFilter.AttachOver(listViewThreads);
        _ctrl.ThreadsFilter.Changed += RefreshThreads;
        // The texts over the list start where it does, as the one of the filter.
        labelRepository.AlignTextTo(0);
        labelThreads.AlignTextTo(0);

        _menuShortcuts = MenuItems(menuChatRoom.Items)
            .Where(item => item.ShortcutKeys != Keys.None)
            .ToDictionary(item => AiChatHtml.ShortcutText(item.ShortcutKeys));
        _conversation = new ChatRoomWebRenderer(kntEditViewConversation, _ctrl.Store.KNoteWebViewStyle, _menuShortcuts.Keys);
        _conversation.ShortcutPressed += Conversation_ShortcutPressed;
        kntEditViewConversation.NavigationBorder = true;
        // A file dropped on the conversation would replace it with the file: images are dropped on the message box.
        kntEditViewConversation.WebViewControl.AllowExternalDrop = false;

        // The Actions menu repeats the buttons, running the same handlers: its items follow their enabled state.
        LinkMenuToControl(menuSend, buttonSend);
        LinkMenuToControl(menuSendImage, buttonSendImage);
        LinkMenuToControl(menuNewThread, buttonNewThread);
        LinkMenuToControl(menuUnfollow, buttonUnfollow);

        // Anchor=Right is not reliable for controls nested inside a SplitContainer panel when AutoScaleMode rescales
        // the form (see KNoteAIAssistantForm): the header's own Resize places them.
        panelConversationHeader.Resize += (s, e) => AlignConversationHeader();
        panelMessageHeader.Resize += (s, e) => AlignControlsRight(panelMessageHeader, 6, 6, buttonSendImage, buttonSend);
        panelThreadsHeader.Resize += (s, e) => AlignControlsRight(panelThreadsHeader, 6, 6, buttonNewThread);
        AlignConversationHeader();
        AlignControlsRight(panelMessageHeader, 6, 6, buttonSendImage, buttonSend);
        AlignControlsRight(panelThreadsHeader, 6, 6, buttonNewThread);
    }

    #endregion

    #region IViewChatRoom implementation

    public override void ShowView()
    {
        // Before the first Show(): StartPosition is still CenterScreen then (see KNoteAIAssistantForm).
        if (!_boundsRestored)
        {
            RestoreWindowBounds();
            _boundsRestored = true;
        }

        Show();

        if (!_panelsLaidOut)
        {
            LayOutPanels();
            _panelsLaidOut = true;
        }

        RefreshView();
    }

    public override void RefreshView()
    {
        PopulateRepositories();
        RefreshConnectionState();
        RefreshThreads();
        RefreshConversation();
    }

    public void VisibleView(bool visible)
    {
        if (visible)
        {
            if (!Visible)
                Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
        }
        else
            Hide();
    }

    public void RefreshThreads()
    {
        var threads = _ctrl.ShownThreads;
        _syncingThreads = true;
        listViewThreads.BeginUpdate();
        try
        {
            listViewThreads.Items.Clear();
            foreach (var thread in threads)
            {
                var unread = _ctrl.UnreadCount(thread.ThreadId);
                var followed = _ctrl.IsFollowed(thread.ThreadId);
                var item = new ListViewItem(thread.Topic)
                {
                    Tag = thread.ThreadId,
                    ToolTipText = followed ? string.Format(WinTexts.Chat_ThreadFollowed, thread.NoteNumber, thread.Topic) : $"#{thread.NoteNumber} {thread.Topic}",
                    Selected = thread.ThreadId == _ctrl.CurrentThreadId
                };
                item.SubItems.Add(unread > 0 ? (unread > 99 ? "99+" : unread.ToString()) : "");
                item.SubItems.Add(ActivityText(thread.ModificationDateTime));
                if (unread > 0)
                    item.Font = new Font(listViewThreads.Font, FontStyle.Bold);
                listViewThreads.Items.Add(item);
            }
            listViewThreads.SelectedItems.Cast<ListViewItem>().FirstOrDefault()?.EnsureVisible();
        }
        finally
        {
            listViewThreads.EndUpdate();
            _syncingThreads = false;
        }

        labelThreads.Text = $"{ConversationFilterRules.Title(WinTexts.Chat_Threads, threads.Count, _ctrl.Threads.Count, _ctrl.ThreadsFilter.Text)}:";
        _threadsFilter.ShowState(threads.Count, _ctrl.Threads.Count);
    }

    public void RefreshConversation()
    {
        var thread = _ctrl.CurrentThread;
        _shownThreadId = thread?.ThreadId;

        labelThread.Text = thread == null ? WinTexts.KntChatForm_LabelThread : $"#{thread.NoteNumber}  {thread.Topic}";
        var repository = string.IsNullOrEmpty(_ctrl.CurrentRepository?.Name) ? "" : $" - {_ctrl.CurrentRepository.Name}";
        Text = thread == null ? $"{ViewCaptionText}{repository}" : $"{ViewCaptionText}{repository} - {thread.Topic}";
        RefreshOnlineUsers();
        UpdateActions();
        ShowConversation();
    }

    public void AppendMessage(ChatRoomMessageDto message)
    {
        if (message.ThreadId != _shownThreadId || !_conversation.Append(message))
            ShowConversation();
    }

    public void RefreshOnlineUsers()
    {
        var thread = _ctrl.CurrentThread;
        labelOnline.Text = thread == null || thread.OnlineUserNames.Count == 0
            ? ""
            : $"● {thread.OnlineUserNames.Count} online: {string.Join(", ", thread.OnlineUserNames)}";
        AlignConversationHeader();
    }

    public void RefreshConnectionState()
    {
        toolStripStatusConnection.Text = _ctrl.ConnectionState switch
        {
            ChatRoomConnectionState.Connected => WinTexts.Chat_Connected,
            ChatRoomConnectionState.Connecting => WinTexts.Chat_Connecting,
            ChatRoomConnectionState.Reconnecting => WinTexts.Chat_Reconnecting,
            ChatRoomConnectionState.NotAuthorized => WinTexts.Chat_NotAllowedSignInAgainFrom,
            _ => string.IsNullOrEmpty(_ctrl.ConnectionError) ? WinTexts.Chat_Disconnected : string.Format(WinTexts.Chat_Disconnected2, _ctrl.ConnectionError)
        };
        toolStripStatusUser.Text = string.IsNullOrEmpty(_ctrl.UserName) ? WinTexts.Chat_NotSignedIn : _ctrl.UserName;
        toolStripStatusServer.Text = string.IsNullOrEmpty(_ctrl.CurrentRepository?.Name) ? _ctrl.ServerUrl : $"{_ctrl.ServerUrl} · {_ctrl.CurrentRepository.Name}";
        UpdateActions();
    }

    // The repositories of the Server where the user signed in (each one with its chat room): only with some, and
    // enabled with more than one.
    private void PopulateRepositories()
    {
        comboRepositories.SelectedIndexChanged -= comboRepositories_SelectedIndexChanged;

        var repositories = _ctrl.Repositories;
        comboRepositories.DataSource = null;
        comboRepositories.DisplayMember = nameof(ChatHubRepositoryConfig.Name);
        comboRepositories.DataSource = repositories.ToList();
        comboRepositories.SelectedItem = _ctrl.CurrentRepository;
        comboRepositories.Enabled = repositories.Count > 1;
        panelRepositoryHeader.Visible = repositories.Count > 0;

        comboRepositories.SelectedIndexChanged += comboRepositories_SelectedIndexChanged;
    }

    // Another repository's chat room: the threads of this one are left (only one chat room is connected).
    private async void comboRepositories_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (comboRepositories.SelectedItem is not ChatHubRepositoryConfig repository || repository == _ctrl.CurrentRepository)
            return;

        comboRepositories.Enabled = false;
        try
        {
            await _ctrl.SelectRepositoryAsync(repository.RepositoryId);
        }
        catch (Exception ex)
        {
            KntMessageBox.Show(ex.Message);
        }
        finally
        {
            comboRepositories.Enabled = _ctrl.Repositories.Count > 1;
            RefreshConnectionState();
            RefreshConversation();
        }
    }

    #endregion

    #region Form events handlers

    private void ChatForm_Load(object sender, EventArgs e)
    {
        UpdateActions();
    }

    // The app is closing (the ctrl finalizes the view): the window's layout is kept if it was on screen.
    public override void OnClosingView()
    {
        if (Visible)
            SaveWindowState();
        base.OnClosingView();
    }

    protected override void OnUserClosing(FormClosingEventArgs e)
    {
        SaveWindowState();

        if (_ctrl.AutoCloseCtrlOnViewExit)
            _ctrl.Finalize();
        // Not at Windows shutdown: cancelling would make Windows warn that the app is blocking it.
        else if (e.CloseReason != CloseReason.WindowsShutDown)
        {
            Hide();
            e.Cancel = true;
            // The filter isn't kept for the next time the window is shown.
            _ = _ctrl.ThreadsFilter.SetAsync("", false);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _ctrl.ThreadsFilter.Changed -= RefreshThreads;
        _conversation.Dispose();
        base.OnFormClosed(e);
    }

    private async void buttonSend_Click(object sender, EventArgs e)
    {
        if (!buttonSend.Enabled || string.IsNullOrWhiteSpace(textMessage.Text))
            return;

        var text = textMessage.Text;
        buttonSend.Enabled = false;
        try
        {
            // The text stays in the box until it is sent: a failure doesn't lose it.
            if (await _ctrl.SendMessageAsync(text))
                textMessage.Text = "";
        }
        catch (Exception ex)
        {
            KntMessageBox.Show(ex.Message);
        }
        finally
        {
            UpdateActions();
            ActiveControl = textMessage;
        }
    }

    // Enter sends, Shift+Enter is a new line (as in the Web chat room). Ctrl+V with an image (or image files) in the
    // clipboard sends it; with text, pastes it as always.
    private async void textMessage_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.V && e.Control && !e.Alt && buttonSendImage.Enabled)
        {
            var images = KntClipboardFiles.Read(f => ChatRoomImageDto.ContentTypeOf(f) != null);
            if (images.Count == 0)
                return;
            e.SuppressKeyPress = true;
            await SendImagesAsync(images);
            return;
        }

        if (e.KeyCode != Keys.Enter || e.Shift || e.Control || e.Alt)
            return;

        e.SuppressKeyPress = true;
        buttonSend_Click(sender, e);
    }

    private void textMessage_DragEnter(object sender, DragEventArgs e)
    {
        e.Effect = buttonSendImage.Enabled && e.Data?.GetDataPresent(DataFormats.FileDrop) == true
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private async void textMessage_DragDrop(object sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files)
            return;
        await SendImagesAsync(files.Select(f => (Path.GetFileName(f), (Func<byte[]>)(() => File.ReadAllBytes(f)))).ToList());
    }

    private async void buttonSendImage_Click(object sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = WinTexts.Chat_SendAnImageToTheThread,
            Filter = KntChatCtrl.ImageFilesFilter,
            Multiselect = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        await SendImagesAsync(dialog.FileNames.Select(f => (Path.GetFileName(f), (Func<byte[]>)(() => File.ReadAllBytes(f)))).ToList());
    }

    private async void buttonNewThread_Click(object sender, EventArgs e)
    {
        using var form = new ChatRoomThreadNewForm();
        if (form.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            await _ctrl.CreateThreadAsync(form.Topic);
            ActiveControl = textMessage;
        }
        catch (Exception ex)
        {
            KntMessageBox.Show(ex.Message);
        }
    }

    private async void buttonUnfollow_Click(object sender, EventArgs e)
    {
        try
        {
            await _ctrl.UnfollowCurrentThreadAsync();
        }
        catch (Exception ex)
        {
            KntMessageBox.Show(ex.Message);
        }
    }

    private async void menuReconnect_Click(object sender, EventArgs e)
    {
        try
        {
            await _ctrl.ReconnectAsync();
        }
        catch (Exception ex)
        {
            KntMessageBox.Show(ex.Message);
        }
    }

    private async void listViewThreads_ItemSelectionChanged(object sender, ListViewItemSelectionChangedEventArgs e)
    {
        if (_syncingThreads || !e.IsSelected || e.Item.Tag is not Guid threadId || threadId == _ctrl.CurrentThreadId)
            return;

        try
        {
            if (!await _ctrl.SelectThreadAsync(threadId))
                BeginInvoke(RefreshThreads);
            else
                ActiveControl = textMessage;
        }
        catch (Exception ex)
        {
            KntMessageBox.Show(ex.Message);
        }
    }

    // A menu shortcut pressed while the conversation had the focus: run it as the menu would have, only if the item
    // and its menus are enabled.
    private void Conversation_ShortcutPressed(object sender, string shortcut)
    {
        if (!_menuShortcuts.TryGetValue(shortcut, out var item))
            return;

        for (ToolStripItem i = item; i != null; i = i.OwnerItem)
            if (!i.Enabled)
                return;

        item.PerformClick();
    }

    #endregion

    #region Private methods

    private static IEnumerable<ToolStripMenuItem> MenuItems(ToolStripItemCollection items)
        => items.OfType<ToolStripMenuItem>().SelectMany(item => MenuItems(item.DropDownItems).Prepend(item));

    private static void LinkMenuToControl(ToolStripMenuItem item, Control control)
    {
        item.Enabled = control.Enabled;
        control.EnabledChanged += (s, e) => item.Enabled = control.Enabled;
    }

    private static void AlignControlsRight(Control header, int rightMargin, int spacing, params Control[] controlsLeftToRight)
    {
        int right = header.Width - rightMargin;
        for (int i = controlsLeftToRight.Length - 1; i >= 0; i--)
        {
            Control c = controlsLeftToRight[i];
            c.Left = right - c.Width;
            right = c.Left - spacing;
        }
    }

    // The time of today's activity, the date of older one: short enough for a narrow column.
    private static string ActivityText(DateTime modification) =>
        modification.Date == DateTime.Today ? modification.ToString("t") : modification.ToString("d");

    // The online users and the unfollow button on the right; the thread's title takes the rest.
    private void AlignConversationHeader()
    {
        AlignControlsRight(panelConversationHeader, 6, 10, labelOnline, buttonUnfollow);
        labelThread.Width = Math.Max(LogicalToDeviceUnits(80), labelOnline.Left - labelThread.Left - LogicalToDeviceUnits(10));
    }

    private void UpdateActions()
    {
        var connected = _ctrl.ConnectionState == ChatRoomConnectionState.Connected;
        var thread = _ctrl.CurrentThread != null;
        buttonSend.Enabled = connected && thread;
        buttonSendImage.Enabled = connected && thread;
        textMessage.Enabled = connected && thread;
        buttonNewThread.Enabled = connected;
        buttonUnfollow.Enabled = connected && thread;
        buttonUnfollow.Visible = thread;
        menuReconnect.Enabled = _ctrl.ConnectionState is ChatRoomConnectionState.Disconnected or ChatRoomConnectionState.NotAuthorized;
    }

    // One after the other, in the thread shown (KntChatCtrl.SendImageAsync reports what can't be sent).
    private async Task SendImagesAsync(IReadOnlyList<(string Name, Func<byte[]> Content)> images)
    {
        if (images.Count == 0)
            return;

        buttonSendImage.Enabled = false;
        UseWaitCursor = true;
        try
        {
            foreach (var (name, content) in images)
            {
                byte[] bytes;
                try
                {
                    bytes = content();
                }
                catch (Exception ex)
                {
                    ShowInfo(string.Format(WinTexts.AIAssistant_CouldNotBeRead, name, ex.Message));
                    continue;
                }
                if (!await _ctrl.SendImageAsync(name, bytes))
                    break;
            }
        }
        finally
        {
            UseWaitCursor = false;
            UpdateActions();
            ActiveControl = textMessage;
        }
    }

    // For the synchronous refreshes.
    private async void ShowConversation()
    {
        try
        {
            var thread = _ctrl.CurrentThread;
            // The user may be writing the filter when the chat room connects again.
            var filtering = _threadsFilter.ContainsFocus;
            await _conversation.LoadAsync(thread?.Messages ?? new List<ChatRoomMessageDto>(), _ctrl.UserName,
                thread == null ? NoThreadText : WinTexts.Chat_NoMessagesYetWriteTheFirst, _ctrl.ServerBaseUrl);
            // Loading the page moves the focus into WebView2: back to the message box, to type in it right away.
            if (filtering && ContainsFocus)
                _threadsFilter.FocusText();
            else if (textMessage.Enabled && ContainsFocus)
                ActiveControl = textMessage;
        }
        catch (Exception ex)
        {
            KntMessageBox.Show(ex.Message);
        }
    }

    // The saved position can be off every current screen (monitor or Windows scale changed since it was saved).
    private void RestoreWindowBounds()
    {
        var bounds = _ctrl.Store.State.ChatRoomWindow.Bounds;
        if (bounds.Width > 0)
            Size = new Size(bounds.Width, bounds.Height);
        if (bounds.X != 0 || bounds.Y != 0)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = WindowPlacement.EnsureVisible(new Rectangle(new Point(bounds.X, bounds.Y), Size));
        }
    }

    // In code: the Designer's SplitterDistance is not rescaled with the window. The threads take a quarter of the
    // window the first time; then, the width the user left.
    private void LayOutPanels()
    {
        var state = _ctrl.Store.State.ChatRoomWindow;
        var threadsWidth = state.ThreadsPanelWidth > 0 ? state.ThreadsPanelWidth : (int)(splitThreads.Width * ThreadsPanelShare);
        SetSplitterDistance(splitThreads, splitThreads.Width - splitThreads.SplitterWidth - threadsWidth);
        var messageHeight = state.MessagePanelHeight > 0 ? state.MessagePanelHeight : LogicalToDeviceUnits(124);
        SetSplitterDistance(splitChat, splitChat.Height - splitChat.SplitterWidth - messageHeight);
    }

    // RestoreBounds keeps the normal-state bounds while the window is maximized or minimized. Minimized, the panels
    // may have been laid out to the collapsed window: their sizes aren't kept.
    private void SaveWindowState()
    {
        var state = _ctrl.Store.State.ChatRoomWindow;
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        state.Bounds.X = bounds.X;
        state.Bounds.Y = bounds.Y;
        state.Bounds.Width = bounds.Width;
        state.Bounds.Height = bounds.Height;
        if (WindowState != FormWindowState.Minimized)
        {
            state.ThreadsPanelWidth = splitThreads.Panel2.Width;
            state.MessagePanelHeight = splitChat.Panel2.Height;
        }
        _ctrl.Store.SaveConfig();
    }

    // Kept within the panels' minimum sizes: the saved size may not fit a smaller window.
    private static void SetSplitterDistance(SplitContainer split, int distance)
    {
        int length = split.Orientation == Orientation.Vertical ? split.Width : split.Height;
        int max = length - split.SplitterWidth - split.Panel2MinSize;
        split.SplitterDistance = Math.Max(split.Panel1MinSize, Math.Min(distance, max));
    }

    #endregion
}
