using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model;
using KNote.Model.Jobs;
using static KNote.ClientWin.Controllers.BackgroundJobsCtrl;

namespace KNote.ClientWin.Views;

// «Background jobs» (BackgroundJobsCtrl, KNote's background jobs, T.2b): a window built here and not in the Designer, not modal. The tab
// Now (T16): what runs and what is queued in the app (the job, its repository, who asked for it, its
// urgency and lane, its state with its reason or place in the queue, its progress and since when), read again at each change of a job;
// at the foot «Cancel» (the jobs the user asked for; an Admin, any) and «Close». T.3b, the tab Scheduled: the periodic jobs
// of each linked repository and the tasks of this computer, read when the tab is shown, with «Run now» and «Settings ...» at the foot.
public class BackgroundJobsForm : KntForm, IViewBackgroundJobs
{
    #region Private fields

    private readonly BackgroundJobsCtrl _ctrl;
    private readonly ListView _list;
    private readonly Label _empty;
    private readonly Button _cancel;
    private readonly TabControl _tabs;
    private readonly ListView _scheduled;
    private readonly Label _scheduledError;
    private readonly Button _runNow;
    private readonly Button _settings;
    private const int ScheduledLastRunColumnIndex = 4;
    private const int StateColumnIndex = 5;

    #endregion

    #region Constructor

    public BackgroundJobsForm(BackgroundJobsCtrl ctrl)
    {
        _ctrl = ctrl;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1000, 360);
        MinimumSize = new Size(560, 240);
        Text = JobTexts.PanelTitle;

        var tabs = _tabs = new TabControl { Dock = DockStyle.Fill };
        var now = new TabPage(JobTexts.NowTab) { Padding = new Padding(3) };
        tabs.TabPages.Add(now);

        _list = new ListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, FullRowSelect = true, ShowItemToolTips = true };
        ListViewStyle.ApplyStandard(_list);
        _list.Columns.Add("Job", 200, HorizontalAlignment.Left);
        _list.Columns.Add("Repository", 130, HorizontalAlignment.Left);
        _list.Columns.Add("Asked for by", 100, HorizontalAlignment.Left);
        _list.Columns.Add("Urgency", 90, HorizontalAlignment.Left);
        _list.Columns.Add("Lane", 50, HorizontalAlignment.Left);
        _list.Columns.Add("State", 260, HorizontalAlignment.Left);
        _list.Columns.Add("Progress", 90, HorizontalAlignment.Right);
        _list.Columns.Add("Since", 80, HorizontalAlignment.Left);
        _list.Resize += (s, e) => ListViewColumnResizer.Resize(_list, StateColumnIndex);
        _list.SelectedIndexChanged += (s, e) => UpdateButtons();

        _empty = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 28, Text = JobTexts.NothingNow, ForeColor = SystemColors.GrayText,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0) };
        now.Controls.Add(_list);
        now.Controls.Add(_empty);

        // T.3b, the tab Scheduled: the periodic jobs of each linked repository and the tasks of this computer.
        var scheduledPage = new TabPage(JobTexts.ScheduledTab) { Padding = new Padding(3) };
        tabs.TabPages.Add(scheduledPage);
        _scheduled = new ListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, FullRowSelect = true, ShowItemToolTips = true };
        ListViewStyle.ApplyStandard(_scheduled);
        _scheduled.Columns.Add("Repository", 130, HorizontalAlignment.Left);
        _scheduled.Columns.Add("Job", 150, HorizontalAlignment.Left);
        _scheduled.Columns.Add("Schedule", 170, HorizontalAlignment.Left);
        _scheduled.Columns.Add("Handled by", 170, HorizontalAlignment.Left);
        _scheduled.Columns.Add("Last run", 230, HorizontalAlignment.Left);
        _scheduled.Columns.Add("State", 150, HorizontalAlignment.Left);
        _scheduled.Resize += (s, e) => ListViewColumnResizer.Resize(_scheduled, ScheduledLastRunColumnIndex);
        _scheduled.SelectedIndexChanged += (s, e) => UpdateButtons();
        _scheduledError = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(6, 4, 6, 4), Visible = false };
        scheduledPage.Controls.Add(_scheduled);
        scheduledPage.Controls.Add(_scheduledError);
        tabs.SelectedIndexChanged += async (s, e) =>
        {
            UpdateButtons();
            if (tabs.SelectedTab == scheduledPage)
                await LoadScheduledAsync();
        };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var close = FooterButtons.Create("Close");
        close.Click += (s, e) => Close();
        _cancel = FooterButtons.Create(JobTexts.CancelJob);
        _cancel.Click += (s, e) => CancelSelected();
        _settings = FooterButtons.Create(JobTexts.SettingsButton);
        _settings.Click += async (s, e) => await _ctrl.OpenSettingsAsync(SelectedScheduled());
        _runNow = FooterButtons.Create(JobTexts.RunNow);
        _runNow.Click += (s, e) => RunNowSelected();
        var toolTip = new ToolTip();
        toolTip.SetToolTip(_runNow, JobTexts.RunNowHelp);
        toolTip.SetToolTip(_settings, JobTexts.SettingsHelp);
        buttons.Controls.Add(close);
        buttons.Controls.Add(_cancel);
        buttons.Controls.Add(_settings);
        buttons.Controls.Add(_runNow);
        CancelButton = close;

        // A small margin around the tabs, as the other tab controls of the app; the same as the buttons at the foot.
        var tabsPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 6, 6, 0) };
        tabsPanel.Controls.Add(tabs);

        Controls.Add(tabsPanel);
        Controls.Add(buttons);
        ResumeLayout(true);
    }

    #endregion

    #region IViewBackgroundJobs implementation

    public override void RefreshView()
    {
        if (IsDisposed)
            return;
        var selected = Selected()?.JobId;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var job in _ctrl.Jobs)
        {
            var item = new ListViewItem(_ctrl.KindText(job)) { Name = job.JobId.ToString(), ToolTipText = JobTexts.State(job) };
            item.SubItems.Add(_ctrl.RepositoryText(job));
            item.SubItems.Add(JobTexts.RequestedBy(job));
            item.SubItems.Add(JobTexts.Priority(job.Priority));
            item.SubItems.Add(JobTexts.Lane(job.Lane));
            item.SubItems.Add(JobTexts.State(job));
            item.SubItems.Add(JobTexts.Progress(job));
            item.SubItems.Add((job.Started ?? job.Enqueued).ToLocalTime().ToString("t"));
            item.Selected = job.JobId == selected;
            _list.Items.Add(item);
        }
        _list.EndUpdate();
        _empty.Visible = _ctrl.Jobs.Count == 0;
        ListViewColumnResizer.Resize(_list, StateColumnIndex);
        RefreshScheduled();
        UpdateButtons();
    }

    private void RefreshScheduled()
    {
        var selected = SelectedScheduled();
        _scheduled.BeginUpdate();
        _scheduled.Items.Clear();
        foreach (var line in _ctrl.Scheduled)
        {
            var item = new ListViewItem(line.Repository) { Tag = line, ToolTipText = line.Row?.Reason ?? "" };
            item.SubItems.Add(line.Job);
            item.SubItems.Add(line.Schedule);
            item.SubItems.Add(line.HandledBy);
            item.SubItems.Add(line.LastRun);
            item.SubItems.Add(line.State);
            item.Selected = selected != null && line.RepositoryId == selected.RepositoryId && line.Job == selected.Job;
            _scheduled.Items.Add(item);
        }
        _scheduled.EndUpdate();
        _scheduledError.Text = _ctrl.ScheduledError ?? "";
        _scheduledError.Visible = !string.IsNullOrEmpty(_ctrl.ScheduledError);
        ListViewColumnResizer.Resize(_scheduled, ScheduledLastRunColumnIndex);
    }
    public void ActivateView()
    {
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Show();
        Activate();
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

    private JobSnapshotDto Selected() => _list.SelectedItems.Count == 0
        ? null
        : _ctrl.Jobs.FirstOrDefault(j => j.JobId.ToString() == _list.SelectedItems[0].Name);

    private bool OnScheduled => _tabs.SelectedIndex == 1;

    private ScheduledLine SelectedScheduled() => _scheduled.SelectedItems.Count == 0 ? null : _scheduled.SelectedItems[0].Tag as ScheduledLine;

    private void UpdateButtons()
    {
        _cancel.Visible = !OnScheduled;
        _runNow.Visible = _settings.Visible = OnScheduled;
        _cancel.Enabled = Selected() is { } job && _ctrl.CanCancel(job);
        _runNow.Enabled = SelectedScheduled()?.CanRunNow == true;
    }

    private async Task LoadScheduledAsync()
    {
        try
        {
            await _ctrl.LoadScheduledAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                ShowInfo($"The scheduled jobs could not be read: {ex.Message}");
        }
    }

    private void RunNowSelected()
    {
        var line = SelectedScheduled();
        if (line != null && _ctrl.RunNow(line))
            ShowInfo(JobTexts.RunAsked, line.Job);
    }

    private void CancelSelected()
    {
        var job = Selected();
        if (job == null || !_ctrl.CanCancel(job))
            return;
        if (ShowInfo($"Cancel «{_ctrl.KindText(job)}»? What is done is kept.", JobTexts.PanelTitle, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        if (!_ctrl.Cancel(job))
            ShowInfo("The job is no longer running nor queued.");
    }
}
