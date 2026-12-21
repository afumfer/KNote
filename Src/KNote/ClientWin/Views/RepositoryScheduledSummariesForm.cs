using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// Section «Scheduled summaries» of the KNote Atlas window (RepositoryScheduledSummariesCtrl, stage 3b, B20), built here and not in the
// Designer: what they are, the model they are made with, the buttons (New…, Edit…, Delete, Run now, Open last summary, Refresh) and the
// list (name, when, next time, folder, last result, email), with the same actions in its context menu; double click edits. Always used
// embedded (PanelView()) inside AtlasForm: the form never creates its window, so nothing here uses its BeginInvoke.
public class RepositoryScheduledSummariesForm : KntForm, IViewScheduledSummaries
{
    #region Private fields

    private const int ResultColumnIndex = 4;

    private readonly RepositoryScheduledSummariesCtrl _ctrl;
    private readonly TableLayoutPanel _panel;
    private readonly Label _status;
    private readonly ListView _list;
    private readonly Button _new;
    private readonly Button _edit;
    private readonly Button _delete;
    private readonly Button _runNow;
    private readonly Button _openNote;
    private readonly Button _refresh;
    private readonly KntContextMenuStrip _menu;
    private bool _fitted;

    #endregion

    #region Constructor

    public RepositoryScheduledSummariesForm(RepositoryScheduledSummariesCtrl ctrl)
    {
        _ctrl = ctrl;

        // Sizes and margins in pixels at 96 dpi, through Pad and LogicalToDeviceUnits: the form never loads, so nothing scales what is
        // built here (at 200 %, the buttons of 29 pixels cut their text).
        _panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = Pad(8, 8, 8, 8) };
        _panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Labels anchored to both sides of their column: they wrap at its width.
        var help = new Label { Text = ScheduledSummaryRules.Help, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = Pad(3, 3, 3, 10) };
        _status = new Label { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Pad(3, 0, 3, 8) };

        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill, Margin = Pad(0, 0, 0, 8) };
        _new = AddButton(buttons, WinTexts.RepositoryScheduledSummaries_New, async () => await _ctrl.NewAsync());
        _edit = AddButton(buttons, WinTexts.RepositoryScheduledSummaries_Edit, async () => await _ctrl.EditAsync(Selected));
        _delete = AddButton(buttons, WinTexts.Common_Delete, async () => await _ctrl.DeleteAsync(Selected));
        _runNow = AddButton(buttons, WinTexts.RepositoryScheduledSummaries_RunNow, async () => await _ctrl.RunNowAsync(Selected));
        _openNote = AddButton(buttons, WinTexts.RepositoryScheduledSummaries_OpenLastSummary, async () => await _ctrl.OpenLastSummaryAsync(Selected));
        _refresh = AddButton(buttons, WinTexts.BackgroundJobs_Refresh, async () => await _ctrl.ReadAsync());

        _list = new KntListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, FullRowSelect = true, ShowItemToolTips = true };
        ListViewStyle.ApplyStandard(_list);
        _list.Columns.Add(WinTexts.AttributeEditor_Name, 150, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.BackgroundJobs_When, 170, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.RepositoryScheduledSummaries_NextTime, 120, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.DeletedNotes_Folder, 140, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.RepositoryScheduledSummaries_LastResult, 300, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.Management_Email, 200, HorizontalAlignment.Left);
        _list.Resize += (s, e) => ListViewColumnResizer.FitToContent(_list, ResultColumnIndex, maxShare: 0.2);
        _list.SelectedIndexChanged += (s, e) => UpdateButtons();
        _list.DoubleClick += async (s, e) => await _ctrl.EditAsync(Selected);
        _list.KeyDown += async (s, e) =>
        {
            if (e.KeyCode == Keys.Delete && Selected != null)
            {
                e.Handled = true;
                await _ctrl.DeleteAsync(Selected);
            }
        };

        _menu = new KntContextMenuStrip();
        _menu.Opening += (s, e) =>
        {
            BuildMenu();
            e.Cancel = Selected == null;
        };
        _list.ContextMenuStrip = _menu;

        _panel.Controls.Add(help, 0, 0);
        _panel.Controls.Add(_status, 0, 1);
        _panel.Controls.Add(buttons, 0, 2);
        _panel.Controls.Add(_list, 0, 3);
        Controls.Add(_panel);

        // The buttons as wide as their texts, once the window that holds the section is scaled (it is shown after its Load).
        _panel.VisibleChanged += (s, e) =>
        {
            if (_fitted || !_panel.Visible)
                return;
            _fitted = true;
            FooterButtons.FitTexts(buttons);
        };
    }

    #endregion

    #region IViewScheduledSummaries implementation

    public Control PanelView()
    {
        return _panel;
    }

    public override void RefreshView()
    {
        _status.Text = _ctrl.StatusText;
        _status.ForeColor = _ctrl.Info != null && !string.IsNullOrWhiteSpace(_ctrl.Info.LlmModel) ? SystemColors.ControlText : SystemColors.GrayText;

        var selectedId = Selected?.ScheduleId;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var schedule in _ctrl.Schedules)
        {
            var item = new ListViewItem(schedule.Name) { Tag = schedule, ToolTipText = _ctrl.ResultText(schedule) };
            item.SubItems.Add(_ctrl.WhenText(schedule));
            item.SubItems.Add(_ctrl.NextText(schedule));
            item.SubItems.Add(_ctrl.FolderText(schedule));
            item.SubItems.Add(_ctrl.ResultText(schedule));
            item.SubItems.Add(_ctrl.EmailText(schedule));
            item.Selected = schedule.ScheduleId == selectedId;
            _list.Items.Add(item);
        }
        _list.EndUpdate();
        ListViewColumnResizer.FitToContent(_list, ResultColumnIndex, maxShare: 0.2);
        UpdateButtons();
    }

    #endregion

    #region Private methods

    private ScheduledSummaryDto Selected => _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as ScheduledSummaryDto : null;

    private void UpdateButtons()
    {
        var selected = Selected;
        var ready = _ctrl.Info != null && !_ctrl.IsBusy;
        _new.Enabled = ready;
        _edit.Enabled = _delete.Enabled = ready && selected != null;
        _runNow.Enabled = selected != null && !_ctrl.IsBusy;
        _openNote.Enabled = selected != null && _ctrl.LastNote(selected) != null;
        _refresh.Enabled = _ctrl.Service != null;
    }

    // The actions of the row clicked, as the buttons.
    private void BuildMenu()
    {
        _menu.Items.Clear();
        var selected = Selected;
        if (selected == null)
            return;
        _menu.Items.Add(WinTexts.RepositoryScheduledSummaries_Edit, null, async (s, e) => await _ctrl.EditAsync(selected));
        _menu.Items.Add(WinTexts.RepositoryScheduledSummaries_RunNow, null, async (s, e) => await _ctrl.RunNowAsync(selected));
        if (_ctrl.LastNote(selected) != null)
            _menu.Items.Add(WinTexts.RepositoryScheduledSummaries_OpenLastSummary, null, async (s, e) => await _ctrl.OpenLastSummaryAsync(selected));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(WinTexts.Common_Delete, null, async (s, e) => await _ctrl.DeleteAsync(selected));
    }

    private Button AddButton(FlowLayoutPanel buttons, string text, Func<Task> click)
    {
        var button = FooterButtons.Create(text);
        button.Size = LogicalToDeviceUnits(button.Size);
        button.Margin = Pad(3, 3, 3, 3);
        button.Click += async (s, e) => await click();
        buttons.Controls.Add(button);
        return button;
    }

    // A margin in pixels at 96 dpi, in the ones of the screen.
    private Padding Pad(int left, int top, int right, int bottom) =>
        new(LogicalToDeviceUnits(left), LogicalToDeviceUnits(top), LogicalToDeviceUnits(right), LogicalToDeviceUnits(bottom));

    #endregion
}
