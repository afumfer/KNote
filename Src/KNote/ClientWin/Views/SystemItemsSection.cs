using KNote.ClientWin.Utils;
using KNote.Model;

namespace KNote.ClientWin.Views;

/// <summary>
/// The types of the system (or their attributes) under the list of the people's, in the tabs of the repository administration screen: a
/// check box that shows them, off at first, and a list that is only read. With add, a button adds to the repository the selected one,
/// when it does not have it yet.
/// </summary>
internal sealed class SystemItemsSection : Panel
{
    private readonly CheckBox _show;
    private readonly ListView _list;
    private readonly Button _add;
    private readonly ToolTip _toolTip = new();
    private readonly int _primaryColumn;
    private readonly HashSet<string> _canAdd = new();
    private Control _listAbove;

    public SystemItemsSection(string showText, int primaryColumn, Func<string, Task> add, params (string Title, int Width)[] columns)
    {
        _primaryColumn = primaryColumn;
        _show = new CheckBox { Text = showText, AutoSize = true, Location = new Point(Px(2), Px(7)), TabIndex = 0 };
        _show.CheckedChanged += (_, _) => Arrange();

        _list = new ListView { MultiSelect = false, HideSelection = false, ShowItemToolTips = true, Visible = false, TabIndex = 2 };
        ListViewStyle.ApplyStandard(_list);
        foreach (var (title, width) in columns)
            _list.Columns.Add(title, Px(width), HorizontalAlignment.Left);
        _list.Resize += (_, _) => ListViewColumnResizer.Resize(_list, _primaryColumn);
        _list.SelectedIndexChanged += (_, _) => UpdateAdd();
        Controls.Add(_show);
        Controls.Add(_list);

        if (add != null)
        {
            _toolTip.SetToolTip(_show, SystemTypes.TypesHelp);
            _add = new Button { Text = SystemTypes.AddToRepository, Size = new Size(Px(160), Px(26)), Visible = false, Enabled = false,
                TabIndex = 1, UseVisualStyleBackColor = true };
            _add.Click += async (_, _) =>
            {
                if (SelectedKey is { } key && _canAdd.Contains(key))
                    await add(key);
            };
            // Wide enough for its text in the language of the interface.
            _add.Width = Math.Max(_add.Width, TextRenderer.MeasureText(_add.Text, _add.Font).Width + Px(16));
            Controls.Add(_add);
        }
    }

    private string SelectedKey => _list.SelectedItems.Count == 0 ? null : _list.SelectedItems[0].Name;

    /// <summary>Takes the bottom of the panel of the list, which gives it that space.</summary>
    public void AttachUnder(ListView listAbove)
    {
        _listAbove = listAbove;
        listAbove.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Dock = DockStyle.Bottom;
        listAbove.Parent!.Controls.Add(this);
        listAbove.Parent.SizeChanged += (_, _) => Arrange();
        Arrange();
    }

    public void SetItems(IEnumerable<(string Key, bool CanAdd, string[] Texts)> items)
    {
        var selected = SelectedKey;
        _canAdd.Clear();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var (key, canAdd, texts) in items)
        {
            if (canAdd)
                _canAdd.Add(key);
            _list.Items.Add(new ListViewItem(texts) { Name = key, ToolTipText = texts[_primaryColumn], Selected = key == selected });
        }
        _list.EndUpdate();
        ListViewColumnResizer.Resize(_list, _primaryColumn);
        UpdateAdd();
    }

    private void UpdateAdd()
    {
        if (_add != null)
            _add.Enabled = SelectedKey is { } key && _canAdd.Contains(key);
    }

    // The height of the section (a line or, with the list, almost half the panel) and, with it, the one of the list above.
    private void Arrange()
    {
        if (_listAbove?.Parent is not { } parent)
            return;

        var line = Px(34);
        Height = _show.Checked ? Math.Max(line + Px(90), parent.ClientSize.Height * 45 / 100) : line;
        _listAbove.Height = Math.Max(Px(60), parent.ClientSize.Height - Height - _listAbove.Top);
        // As the list above, with its margins.
        var width = _listAbove.Width;
        _show.Left = _listAbove.Left;
        _list.Bounds = new Rectangle(_listAbove.Left, line, width, Math.Max(Px(40), Height - line - Px(6)));
        _list.Visible = _show.Checked;
        if (_add == null)
            return;
        _add.Location = new Point(_listAbove.Left + width - _add.Width, Px(4));
        _add.Visible = _show.Checked;
    }

    private int Px(int logical) => LogicalToDeviceUnits(logical);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _toolTip.Dispose();
        base.Dispose(disposing);
    }
}
