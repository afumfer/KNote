using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «Scheduled jobs settings» (JobSettingsCtrl, KNote's background jobs, T.3b): a modal window built here and not in the Designer. One group
// per periodic job of the app in the repository: enabled, every day at a time or every N minutes, a window (empty: any time), the days and
// the most items of a run (empty: the job's own limit). Each control writes its value to the JobSettingsEdit of its job; «Save» saves them
// all (the controller says what is not valid).
public class JobSettingsForm : KntForm, IViewJobSettings
{
    #region Private fields

    private readonly JobSettingsCtrl _ctrl;
    private readonly Panel _jobsPanel;
    private readonly Button _save;
    private readonly FlowLayoutPanel _buttons;

    #endregion

    #region Constructor

    public JobSettingsForm(JobSettingsCtrl ctrl)
    {
        _ctrl = ctrl;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(640, 400);
        MinimumSize = new Size(480, 280);
        ShowInTaskbar = false;
        MinimizeBox = false;

        _jobsPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(10, 8, 10, 4) };

        var buttons = _buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create(WinTexts.LongDocumentSummaryForm_ButtonCancelRun);
        cancel.DialogResult = DialogResult.Cancel;
        _save = FooterButtons.Create(WinTexts.Common_Save);
        _save.Click += async (s, e) => await SaveAsync();
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(_save);
        CancelButton = cancel;

        Controls.Add(_jobsPanel);
        Controls.Add(buttons);
        ResumeLayout(true);
    }

    #endregion

    #region IViewJobSettings implementation

    public override void RefreshView()
    {
        Text = _ctrl.Title;
        _jobsPanel.SuspendLayout();
        _jobsPanel.Controls.Clear();
        if (_ctrl.Jobs.Count == 0)
            _jobsPanel.Controls.Add(new Label { AutoSize = true, Dock = DockStyle.Top, Text = JobTexts.NothingScheduled, ForeColor = SystemColors.GrayText });
        // Docked to the top: the last one added goes first. A strip of space between two groups (docked controls ignore their margins).
        var first = true;
        foreach (var job in Enumerable.Reverse(_ctrl.Jobs))
        {
            if (!first)
                _jobsPanel.Controls.Add(new Panel { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(12) });
            _jobsPanel.Controls.Add(JobGroup(job));
            first = false;
        }
        // Built after KntForm.OnLoad: its dark mode adjustments have not reached these controls.
        AppTheme.AdjustControlsForDarkMode(_jobsPanel);
        _jobsPanel.ResumeLayout(true);
        _save.Enabled = _ctrl.Jobs.Count > 0;
    }

    #endregion

    #region Form event handlers

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        RefreshView();
        FitToContent();
    }

    protected override void OnUserClosing(FormClosingEventArgs e) => _ctrl.Finalize();

    #endregion

    private async Task SaveAsync()
    {
        _save.Enabled = false;
        try
        {
            if (await _ctrl.SaveAsync())
            {
                DialogResult = DialogResult.OK;
                Close();
            }
            else
                ShowInfo(_ctrl.Error, JobTexts.SettingsTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed)
                _save.Enabled = true;
        }
    }

    // The window as big as its groups (no empty space below them, nothing cut on the right), at most 90 % of the screen (beyond that, the
    // panel scrolls). Room for the vertical scroll bar is always kept, so the groups are not cut when it shows up.
    private void FitToContent()
    {
        var width = 0;
        var height = 0;
        foreach (Control control in _jobsPanel.Controls)
        {
            var size = control.AutoSize ? control.GetPreferredSize(Size.Empty) : control.Size;
            width = Math.Max(width, size.Width);
            height += size.Height;
        }
        width += _jobsPanel.Padding.Horizontal + SystemInformation.VerticalScrollBarWidth;
        height += _jobsPanel.Padding.Vertical + _buttons.Height;

        var area = Screen.FromControl(this).WorkingArea;
        var frame = Size - ClientSize;
        ClientSize = new Size(Math.Min(Math.Max(width, ClientSize.Width), area.Width * 9 / 10 - frame.Width),
            Math.Min(height, area.Height * 9 / 10 - frame.Height));
        if (Owner != null)
            CenterToParent();
        else
            CenterToScreen();
    }

    // The group of a job: its controls in a table that measures itself. They are created after the form is scaled (OnLoad), so they take
    // its font, but sizes and spaces given here are at 96 dpi and pass through LogicalToDeviceUnits (Px), and the boxes are measured with
    // the text they hold. Rows don't wrap: the window is made as wide as they need (FitToContent), and the height of a group never changes.
    private Control JobGroup(JobSettingsEdit job)
    {
        var group = new GroupBox { Text = JobTexts.KindName(job.Kind), Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(Px(12), Px(8), Px(12), Px(10)) };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var enabled = new CheckBox { Text = WinTexts.JobSettings_Enabled, AutoSize = true, Checked = job.Enabled, Margin = new Padding(Px(3), Px(2), Px(3), Px(6)) };
        enabled.CheckedChanged += (s, e) => job.Enabled = enabled.Checked;
        AddRow(table, null, enabled);

        var timeWidth = Math.Max(Px(60), TextRenderer.MeasureText("88:88", Font).Width + Px(16));
        var daily = Inline(new RadioButton { Text = WinTexts.JobSettings_EveryDayAt, AutoSize = true, Checked = job.Daily });
        var at = Box(new TextBox { Width = timeWidth, MaxLength = 5 });
        var every = Inline(new RadioButton { Text = WinTexts.JobSettings_EveryNMinutes, AutoSize = true, Checked = !job.Daily }, Px(24));
        var minutes = Box(new NumericUpDown { Minimum = 1, Maximum = 10080, Value = Math.Clamp(job.Minutes, 1, 10080),
            Width = Math.Max(Px(70), TextRenderer.MeasureText("10080", Font).Width + SystemInformation.VerticalScrollBarWidth + Px(16)) });

        // Only the boxes of the option chosen have something: the ones of the other (the window goes with «every N minutes») are shown empty
        // and disabled, and what was written in them comes back when it is chosen again. The help is in labels, never inside an empty box,
        // where it looks like data.
        var from = Box(new TextBox { Width = timeWidth, MaxLength = 5 });
        var to = Box(new TextBox { Width = timeWidth, MaxLength = 5 });
        var whenHelp = Help(JobTexts.TimeHelp, JobTexts.MinutesHelp);
        var windowHelp = Help(JobTexts.WindowHelp, JobTexts.WindowOnlyEveryMinutes);
        var showing = false;
        at.TextChanged += (s, e) => { if (!showing && job.Daily) job.At = at.Text; };
        minutes.ValueChanged += (s, e) => job.Minutes = (int)minutes.Value;
        from.TextChanged += (s, e) => { if (!showing && !job.Daily) job.WindowFrom = from.Text; };
        to.TextChanged += (s, e) => { if (!showing && !job.Daily) job.WindowTo = to.Text; };

        void UpdateWhen()
        {
            job.Daily = daily.Checked;
            at.Enabled = daily.Checked;
            minutes.Enabled = !daily.Checked;
            showing = true;
            at.Text = job.Daily ? job.At : "";
            // Only its text: the value is kept.
            minutes.Text = job.Daily ? "" : minutes.Value.ToString("0");
            from.Text = job.Daily ? "" : job.WindowFrom;
            to.Text = job.Daily ? "" : job.WindowTo;
            showing = false;
            from.Enabled = to.Enabled = !job.Daily;
            whenHelp.Text = job.Daily ? JobTexts.TimeHelp : JobTexts.MinutesHelp;
            windowHelp.Text = job.Daily ? JobTexts.WindowOnlyEveryMinutes : JobTexts.WindowHelp;
        }
        daily.CheckedChanged += (s, e) => UpdateWhen();
        every.CheckedChanged += (s, e) => UpdateWhen();
        UpdateWhen();
        AddRow(table, WinTexts.BackgroundJobs_When, Flow(daily, at, every, minutes, whenHelp));

        AddRow(table, WinTexts.JobSettings_Window, Flow(Inline(new Label { Text = WinTexts.JobSettings_From, AutoSize = true }), from,
            Inline(new Label { Text = WinTexts.JobSettings_To, AutoSize = true }, Px(8)), to, windowHelp));

        var days = new List<Control>();
        foreach (var day in JobSettingsEdit.Week)
        {
            var check = Inline(new CheckBox { Text = JobTexts.Day(day), AutoSize = true, Checked = job.Days.Contains(day) }, days.Count == 0 ? Px(3) : Px(10));
            check.CheckedChanged += (s, e) =>
            {
                job.Days.Remove(day);
                if (check.Checked)
                    job.Days.Add(day);
            };
            days.Add(check);
        }
        AddRow(table, WinTexts.JobSettings_Days, Flow(days.ToArray()));

        group.Controls.Add(table);
        return group;
    }

    private int Px(int logical) => LogicalToDeviceUnits(logical);

    // A label, radio button or check box in a row: centered on the height of the boxes beside it (in a FlowLayoutPanel, anchored only to
    // the left centers the control vertically in its line).
    private T Inline<T>(T control, int left = -1) where T : Control
    {
        control.Anchor = AnchorStyles.Left;
        control.Margin = new Padding(left < 0 ? Px(3) : left, Px(3), Px(6), Px(3));
        return control;
    }

    // The help of a row, that changes with «When»: room for the longest of its texts, so changing it doesn't move anything.
    private Label Help(params string[] texts) =>
        Inline(new Label { AutoSize = false, ForeColor = SystemColors.GrayText, TextAlign = ContentAlignment.MiddleLeft,
            Size = new Size(texts.Max(t => TextRenderer.MeasureText(t, Font).Width) + Px(8), Font.Height + Px(4)) }, Px(12));

    private T Box<T>(T control) where T : Control
    {
        control.Anchor = AnchorStyles.Left;
        control.Margin = new Padding(Px(3), Px(4), Px(3), Px(4));
        return control;
    }

    private FlowLayoutPanel Flow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
            Margin = new Padding(0, Px(2), 0, Px(2)), Dock = DockStyle.Fill };
        flow.Controls.AddRange(controls);
        return flow;
    }

    private void AddRow(TableLayoutPanel table, string label, Control control)
    {
        var row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        if (label != null)
            table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(Px(3), Px(3), Px(16), Px(3)) }, 0, row);
        table.Controls.Add(control, label == null ? 0 : 1, row);
        if (label == null)
            table.SetColumnSpan(control, 2);
    }
}
