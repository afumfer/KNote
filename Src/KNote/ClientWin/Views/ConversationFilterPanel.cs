using KNote.ClientWin.Utils;
using KNote.Model;
using KntIcons;

namespace KNote.ClientWin.Views;

/// <summary>
/// The filter over a list of conversations (the sessions of the AI assistant, the threads of the chat room): its box, the button that
/// clears it (as Esc), the check box that searches also in the messages and, only when there is something to say, a notice. The list is
/// filled by its window, when ConversationFilter.Changed says so, which then calls ShowState.
/// </summary>
internal sealed class ConversationFilterPanel : Panel
{
    private readonly ConversationFilter _filter;
    private readonly Label _label;
    private readonly TextBox _text;
    private readonly Button _clear;
    private readonly CheckBox _inMessages;
    private readonly Label _searching;
    private readonly Label _notice;
    private readonly ToolTip _toolTip = new();
    // The controls are being set from the filter: not the user.
    private bool _syncing;

    public ConversationFilterPanel(ConversationFilter filter)
    {
        _filter = filter;
        Dock = DockStyle.Top;

        _label = new Label { Text = ConversationFilterRules.FilterLabel, AutoSize = true, TabIndex = 0 };
        _text = new TextBox { MaxLength = ConversationFilterRules.MaxLength, AccessibleName = ConversationFilterRules.FilterLabel, TabIndex = 1 };
        _clear = new Button { Enabled = false, AccessibleName = ConversationFilterRules.ClearHelp, UseVisualStyleBackColor = true, TabIndex = 2 };
        _clear.SetKntIcon(KntIcon.Close);
        _inMessages = new CheckBox { Text = ConversationFilterRules.InMessages, AutoSize = true, TabIndex = 3 };
        _searching = new Label { Text = ConversationFilterRules.Searching, AutoSize = true, Visible = false };
        _notice = new Label { UseMnemonic = false };
        Controls.AddRange(new Control[] { _label, _text, _clear, _inMessages, _searching, _notice });

        _toolTip.SetToolTip(_text, ConversationFilterRules.FilterHelp);
        _toolTip.SetToolTip(_clear, ConversationFilterRules.ClearHelp);
        _toolTip.SetToolTip(_inMessages, ConversationFilterRules.InMessagesHelp);

        _text.TextChanged += (_, _) => SetFilter();
        _text.KeyDown += Text_KeyDown;
        _inMessages.CheckedChanged += (_, _) => SetFilter();
        _clear.Click += (_, _) =>
        {
            _text.Clear();
            _text.Focus();
        };
    }

    /// <summary>Adds it between the list and its header, both docked in the same panel.</summary>
    public void AttachOver(ListView list)
    {
        var parent = list.Parent!;
        parent.Controls.Add(this);
        parent.Controls.SetChildIndex(this, parent.Controls.GetChildIndex(list) + 1);
        TabIndex = list.TabIndex;
        list.TabIndex++;
    }

    /// <summary>The state of the filter, with the conversations its list shows now.</summary>
    public void ShowState(int shown, int total)
    {
        _syncing = true;
        if (_text.Text != _filter.Text)
            _text.Text = _filter.Text;
        _inMessages.Checked = _filter.InMessages;
        _syncing = false;

        // Disabled with the focus, it would go to the next control.
        if (_clear.Focused && _filter.Text.Length == 0)
            _text.Focus();
        _clear.Enabled = _filter.Text.Length > 0;
        _searching.Visible = _filter.Searching;
        _notice.Text = _filter.Notice ?? (shown == 0 && total > 0 && !_filter.Searching ? ConversationFilterRules.NothingFound : "");
        PerformLayout();
    }

    /// <summary>The focus back to the box, if it was in this panel before something took it.</summary>
    public void FocusText() => _text.Focus();

    // In code and from the width of the panel: Anchor isn't reliable inside a SplitContainer (see KNoteAIAssistantForm).
    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);

        var gap = LogicalToDeviceUnits(4);
        var width = ClientSize.Width;
        _label.AlignTextTo(0);
        _clear.Size = new Size(_text.Height + LogicalToDeviceUnits(2), _text.Height + LogicalToDeviceUnits(2));
        _clear.Location = new Point(width - _clear.Width, gap);
        _text.Left = _label.Right + gap;
        _text.Top = _clear.Top + (_clear.Height - _text.Height) / 2;
        _text.Width = Math.Max(LogicalToDeviceUnits(40), _clear.Left - gap - _text.Left);
        _label.Top = _text.Top + (_text.Height - _label.Height) / 2;

        _inMessages.Location = new Point(0, _clear.Bottom + gap);
        _searching.Location = new Point(_inMessages.Right + gap, _inMessages.Top + (_inMessages.Height - _searching.Height) / 2);

        var bottom = _inMessages.Bottom;
        var hasNotice = _notice.Text.Length > 0;
        _notice.Visible = hasNotice;
        if (hasNotice)
        {
            // Its text starts where the one of the label does.
            var noticeWidth = width - _label.Left;
            var height = TextRenderer.MeasureText(_notice.Text, _notice.Font, new Size(noticeWidth, int.MaxValue), TextFormatFlags.WordBreak).Height;
            _notice.SetBounds(_label.Left, bottom + gap, noticeWidth, height);
            bottom = _notice.Bottom;
        }
        Height = bottom + gap;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _toolTip.Dispose();
        base.Dispose(disposing);
    }

    private void SetFilter()
    {
        if (!_syncing)
            _ = _filter.SetAsync(_text.Text, _inMessages.Checked);
    }

    private void Text_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Escape || e.Modifiers != Keys.None)
            return;
        e.SuppressKeyPress = true;
        _text.Clear();
    }
}
