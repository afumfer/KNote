using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.Model;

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

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create("Cancel");
        cancel.DialogResult = DialogResult.Cancel;
        _save = FooterButtons.Create("Save");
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
        // Docked to the top: the last one added goes first.
        foreach (var job in Enumerable.Reverse(_ctrl.Jobs))
            _jobsPanel.Controls.Add(JobGroup(job));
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

    // The group of a job: its controls in a table that measures itself (the form is scaled by its font).
    private static Control JobGroup(JobSettingsEdit job)
    {
        var group = new GroupBox { Text = JobTexts.KindName(job.Kind), Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 6, 8, 8) };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var enabled = new CheckBox { Text = "Enabled", AutoSize = true, Checked = job.Enabled };
        enabled.CheckedChanged += (s, e) => job.Enabled = enabled.Checked;
        AddRow(table, null, enabled);

        var daily = new RadioButton { Text = "Every day at", AutoSize = true, Checked = job.Daily, Margin = new Padding(3, 6, 3, 3) };
        var at = new TextBox { Text = job.At, Width = 60, MaxLength = 5, PlaceholderText = "03:00" };
        var every = new RadioButton { Text = "Every N minutes", AutoSize = true, Checked = !job.Daily, Margin = new Padding(16, 6, 3, 3) };
        var minutes = new NumericUpDown { Minimum = 1, Maximum = 10080, Value = Math.Clamp(job.Minutes, 1, 10080), Width = 70 };

        // The window only goes with «every N minutes»: with «every day at» it is shown empty and disabled (what was written in it comes
        // back when going to «every N minutes» again, and it is not saved).
        var from = new TextBox { Width = 60, MaxLength = 5, PlaceholderText = "22:00" };
        var to = new TextBox { Width = 60, MaxLength = 5, PlaceholderText = "06:00" };
        var windowHelp = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(8, 6, 3, 3) };
        var showingWindow = false;
        from.TextChanged += (s, e) => { if (!showingWindow && !job.Daily) job.WindowFrom = from.Text; };
        to.TextChanged += (s, e) => { if (!showingWindow && !job.Daily) job.WindowTo = to.Text; };

        void UpdateWhen()
        {
            job.Daily = daily.Checked;
            at.Enabled = daily.Checked;
            minutes.Enabled = !daily.Checked;
            showingWindow = true;
            from.Text = job.Daily ? "" : job.WindowFrom;
            to.Text = job.Daily ? "" : job.WindowTo;
            showingWindow = false;
            from.Enabled = to.Enabled = !job.Daily;
            windowHelp.Text = job.Daily ? JobTexts.WindowOnlyEveryMinutes : JobTexts.WindowHelp;
        }
        daily.CheckedChanged += (s, e) => UpdateWhen();
        every.CheckedChanged += (s, e) => UpdateWhen();
        at.TextChanged += (s, e) => job.At = at.Text;
        minutes.ValueChanged += (s, e) => job.Minutes = (int)minutes.Value;
        UpdateWhen();
        AddRow(table, "When", Flow(daily, at, every, minutes));

        AddRow(table, "Window", Flow(new Label { Text = "from", AutoSize = true, Margin = new Padding(3, 6, 3, 3) }, from,
            new Label { Text = "to", AutoSize = true, Margin = new Padding(3, 6, 3, 3) }, to, windowHelp));

        var days = new List<Control>();
        foreach (var day in JobSettingsEdit.Week)
        {
            var check = new CheckBox { Text = JobTexts.Day(day), AutoSize = true, Checked = job.Days.Contains(day) };
            check.CheckedChanged += (s, e) =>
            {
                job.Days.Remove(day);
                if (check.Checked)
                    job.Days.Add(day);
            };
            days.Add(check);
        }
        AddRow(table, "Days", Flow(days.ToArray()));

        group.Controls.Add(table);
        return group;
    }

    private static FlowLayoutPanel Flow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = Padding.Empty,
            Dock = DockStyle.Fill };
        flow.Controls.AddRange(controls);
        return flow;
    }

    private static void AddRow(TableLayoutPanel table, string label, Control control)
    {
        var row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        if (label != null)
            table.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 9, 12, 3) }, 0, row);
        table.Controls.Add(control, label == null ? 0 : 1, row);
        if (label == null)
            table.SetColumnSpan(control, 2);
    }
}
