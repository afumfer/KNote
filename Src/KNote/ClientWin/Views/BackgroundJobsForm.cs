using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.ClientWin.Resources;
using static KNote.ClientWin.Controllers.BackgroundJobsCtrl;

namespace KNote.ClientWin.Views;

// «Background jobs» (BackgroundJobsCtrl, KNote's background jobs, T.2b): a window built here and not in the Designer, not modal. The tab
// Now (T16): what runs and what is queued in the app (the job, its repository, who asked for it, its
// urgency and lane, its state with its reason or place in the queue, its progress and since when), read again at each change of a job;
// at the foot «Cancel» (the jobs the user asked for; an Admin, any) and «Close». T.3b, the tab Scheduled: a combo with the linked
// repositories (the active one first), the periodic jobs of the one chosen and the tasks of this computer, read when the tab is shown, with
// «Run now» and «Settings ...» at the foot. T.3c,
// the tab Log (T49): a combo with the linked repositories (the active one first), the rows of its background jobs in the last days, read when
// the tab is first shown, and «Open note ...», «Show more» and «Refresh» at the foot.
public class BackgroundJobsForm : KntForm, IViewBackgroundJobs
{
    #region Private fields

    private readonly BackgroundJobsCtrl _ctrl;
    private readonly ListView _list;
    private readonly Label _empty;
    private readonly Button _cancel;
    private readonly TabControl _tabs;
    private readonly ListView _scheduled;
    private readonly ComboBox _scheduledRepository;
    private readonly Label _scheduledError;
    private readonly Button _runNow;
    private readonly Button _settings;
    private readonly ListView _log;
    private readonly ComboBox _logRepository;
    private readonly Label _logSummary;
    private readonly Label _logError;
    private readonly Button _openNote;
    private readonly Button _moreLog;
    private readonly Button _refreshLog;
    private bool _settingRepositories;
    // 3a.2: Scheduled is read again while it is shown (JobPanelRules.ScheduledRefresh): a lease that expires changes it without a job event.
    private readonly System.Windows.Forms.Timer _scheduledTimer;
    private const int LogTabIndex = 2;
    private const int LogWhatColumnIndex = 3;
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

        _list = new KntListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, FullRowSelect = true, ShowItemToolTips = true };
        ListViewStyle.ApplyStandard(_list);
        _list.Columns.Add(WinTexts.BackgroundJobs_Job, 200, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.NewRepositoryDefaults_Repository, 130, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.BackgroundJobs_AskedForBy, 100, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.BackgroundJobs_Urgency, 90, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.BackgroundJobs_Lane, 50, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.AtlasForm_ColumnState, 260, HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.BackgroundJobs_Progress, 90, HorizontalAlignment.Right);
        _list.Columns.Add(WinTexts.BackgroundJobs_Since, 80, HorizontalAlignment.Left);
        _list.Resize += (s, e) => ListViewColumnResizer.FitToContent(_list, StateColumnIndex);
        _list.SelectedIndexChanged += (s, e) => UpdateButtons();

        _empty = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 28, Text = JobTexts.NothingNow, ForeColor = SystemColors.GrayText,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0) };
        now.Controls.Add(_list);
        now.Controls.Add(_empty);

        // T.3b, the tab Scheduled: the periodic jobs of a linked repository (the active one first) and the tasks of this computer.
        var scheduledPage = new TabPage(JobTexts.ScheduledTab) { Padding = new Padding(3) };
        tabs.TabPages.Add(scheduledPage);
        _scheduled = new KntListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, FullRowSelect = true, ShowItemToolTips = true };
        ListViewStyle.ApplyStandard(_scheduled);
        _scheduled.Columns.Add(WinTexts.NewRepositoryDefaults_Repository, 130, HorizontalAlignment.Left);
        _scheduled.Columns.Add(WinTexts.BackgroundJobs_Job, 150, HorizontalAlignment.Left);
        _scheduled.Columns.Add(WinTexts.BackgroundJobs_Schedule, 170, HorizontalAlignment.Left);
        _scheduled.Columns.Add(WinTexts.BackgroundJobs_HandledBy, 170, HorizontalAlignment.Left);
        _scheduled.Columns.Add(WinTexts.BackgroundJobs_LastRun, 230, HorizontalAlignment.Left);
        _scheduled.Columns.Add(WinTexts.AtlasForm_ColumnState, 150, HorizontalAlignment.Left);
        _scheduled.Resize += (s, e) => ListViewColumnResizer.FitToContent(_scheduled, ScheduledLastRunColumnIndex);
        _scheduled.SelectedIndexChanged += (s, e) => UpdateButtons();
        _scheduledError = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(6, 4, 6, 4), Visible = false };
        _scheduledRepository = CreateRepositoryCombo(async repositoryId =>
        {
            _ctrl.ScheduledRepositoryId = repositoryId;
            await LoadScheduledAsync();
        });
        scheduledPage.Controls.Add(_scheduled);
        scheduledPage.Controls.Add(_scheduledError);
        scheduledPage.Controls.Add(CreateRepositoryRow(_scheduledRepository));
        _scheduledTimer = new System.Windows.Forms.Timer { Interval = (int)JobPanelRules.ScheduledRefresh.TotalMilliseconds };
        _scheduledTimer.Tick += async (s, e) =>
        {
            if (!IsDisposed && Visible && WindowState != FormWindowState.Minimized && OnScheduled)
                await LoadScheduledAsync(quiet: true);
        };
        // T.3c, the tab Log (T49): the rows of the background jobs of a linked repository (the active one first) in the last days.
        var logPage = new TabPage(JobTexts.LogTab) { Padding = new Padding(3) };
        tabs.TabPages.Add(logPage);
        _logRepository = CreateRepositoryCombo(async repositoryId =>
        {
            _ctrl.LogRepositoryId = repositoryId;
            await LoadLogAsync();
        });
        _logSummary = new Label { AutoSize = true, ForeColor = SystemColors.GrayText };
        _log = new KntListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, FullRowSelect = true, ShowItemToolTips = true };
        ListViewStyle.ApplyStandard(_log);
        _log.Columns.Add(WinTexts.BackgroundJobs_When, 150, HorizontalAlignment.Left);
        _log.Columns.Add(WinTexts.BackgroundJobs_Job, 170, HorizontalAlignment.Left);
        _log.Columns.Add(WinTexts.BackgroundJobs_AskedForBy, 110, HorizontalAlignment.Left);
        _log.Columns.Add(WinTexts.BackgroundJobs_WhatHappened, 450, HorizontalAlignment.Left);
        _log.Resize += (s, e) => ListViewColumnResizer.Resize(_log, LogWhatColumnIndex);
        _log.SelectedIndexChanged += (s, e) => UpdateButtons();
        _log.DoubleClick += async (s, e) => await _ctrl.OpenLogNoteAsync(SelectedLog());
        _logError = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(6, 4, 6, 4), Visible = false };
        var logHelp = new Label { Dock = DockStyle.Bottom, AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(3, 4, 3, 2),
            Text = JobTexts.LogHelp };
        logPage.Controls.Add(_log);
        logPage.Controls.Add(_logError);
        logPage.Controls.Add(CreateRepositoryRow(_logRepository, _logSummary));
        logPage.Controls.Add(logHelp);
        logPage.Resize += (s, e) => logHelp.MaximumSize = new Size(Math.Max(100, logPage.ClientSize.Width - 8), 0);

        tabs.SelectedIndexChanged += async (s, e) =>
        {
            UpdateButtons();
            if (tabs.SelectedTab == scheduledPage)
                await LoadScheduledAsync();
            else if (tabs.SelectedTab == logPage && _ctrl.Log == null)
                await LoadLogAsync();
        };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var close = FooterButtons.Create(WinTexts.ReportPreviewForm_ButtonClose);
        close.Click += (s, e) => Close();
        _cancel = FooterButtons.Create(JobTexts.CancelJob);
        _cancel.Click += (s, e) => CancelSelected();
        _settings = FooterButtons.Create(JobTexts.SettingsButton);
        _settings.Click += async (s, e) => await _ctrl.OpenSettingsAsync(SelectedScheduled());
        _runNow = FooterButtons.Create(JobTexts.RunNow);
        _runNow.Click += (s, e) => RunNowSelected();
        // Measured with the longest of its texts (FitTexts): a row with several notes says «Open note ...».
        _openNote = FooterButtons.Create(WinTexts.JobNotesOpener_OpenNote);
        _openNote.Click += async (s, e) => await _ctrl.OpenLogNoteAsync(SelectedLog());
        _moreLog = FooterButtons.Create(WinTexts.BackgroundJobs_ShowMore);
        _moreLog.Click += async (s, e) => await MoreLogAsync();
        _refreshLog = FooterButtons.Create(WinTexts.BackgroundJobs_Refresh);
        _refreshLog.Click += async (s, e) => await LoadLogAsync();
        var toolTip = new ToolTip();
        toolTip.SetToolTip(_runNow, JobTexts.RunNowHelp);
        toolTip.SetToolTip(_settings, JobTexts.SettingsHelp);
        buttons.Controls.Add(close);
        buttons.Controls.Add(_cancel);
        buttons.Controls.Add(_settings);
        buttons.Controls.Add(_runNow);
        buttons.Controls.Add(_refreshLog);
        buttons.Controls.Add(_moreLog);
        buttons.Controls.Add(_openNote);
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
        ListViewColumnResizer.FitToContent(_list, StateColumnIndex);
        RefreshScheduled();
        RefreshLog();
        UpdateButtons();
    }

    private void RefreshScheduled()
    {
        RefreshRepositories(_scheduledRepository, _ctrl.ScheduledRepositoryId);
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
        ListViewColumnResizer.FitToContent(_scheduled, ScheduledLastRunColumnIndex);
    }

    // The tab Log: its repositories (the active one first), its rows and its header.
    private void RefreshLog()
    {
        RefreshRepositories(_logRepository, _ctrl.LogRepositoryId);
        var selected = SelectedLog()?.KLogId;
        _log.BeginUpdate();
        _log.Items.Clear();
        foreach (var row in _ctrl.Log ?? new())
        {
            var item = new ListViewItem(HistoryRules.WhenText(row)) { Tag = row, ToolTipText = row.RegistryMessage };
            item.SubItems.Add(JobTexts.LogFailed(row) ? $"{JobTexts.LogJob(row)} (failed)" : JobTexts.LogJob(row));
            item.SubItems.Add(JobTexts.LogRequestedBy(row));
            item.SubItems.Add(row.RegistryMessage ?? "");
            item.Selected = row.KLogId == selected;
            _log.Items.Add(item);
        }
        _log.EndUpdate();
        _logSummary.Text = _ctrl.LogSummary;
        _logError.Text = _ctrl.LogError ?? "";
        _logError.Visible = !string.IsNullOrEmpty(_ctrl.LogError);
        ListViewColumnResizer.Resize(_log, LogWhatColumnIndex);
    }

    public JobNoteDto ChooseJobNote(List<JobNoteDto> notes, string title) => JobNotesForm.Choose(this, notes, title);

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
        _scheduledTimer.Start();
    }

    protected override void OnUserClosing(FormClosingEventArgs e) => _ctrl.Finalize();

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _scheduledTimer.Dispose();
        base.OnFormClosed(e);
    }

    #endregion

    // The combo of the repositories of a tab; chosen, only when the user changes it (not when RefreshRepositories fills it).
    private ComboBox CreateRepositoryCombo(Func<Guid, Task> chosen)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        combo.SelectedIndexChanged += async (s, e) =>
        {
            if (!_settingRepositories && combo.SelectedItem is LinkedRepository repository)
                await chosen(repository.RepositoryId);
        };
        return combo;
    }

    // The line over the list of a tab: «Repository:», its combo and, if any, a text. Anchored only left, each one is centered in the height
    // of the line, so their texts are level at any scaling (with a top margin, scaled, the labels were lower than the combo).
    private static TableLayoutPanel CreateRepositoryRow(ComboBox combo, Label text = null)
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 1, Padding = new Padding(3) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.Controls.Add(new Label { Text = WinTexts.BackgroundJobs_RepositoryLabel, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 0, 3, 0) }, 0, 0);
        combo.Anchor = AnchorStyles.Left;
        combo.Margin = new Padding(0, 3, 12, 3);
        row.Controls.Add(combo, 1, 0);
        if (text != null)
        {
            text.Anchor = AnchorStyles.Left;
            text.Margin = new Padding(3, 0, 3, 0);
            row.Controls.Add(text, 2, 0);
        }
        return row;
    }

    // The repositories of a tab (the active one first) and the one it shows. Called at each change of a job: filled again only if they
    // changed, and never while the user is choosing one.
    private void RefreshRepositories(ComboBox combo, Guid? repositoryId)
    {
        if (combo.DroppedDown)
            return;
        var repositories = _ctrl.Repositories;
        _settingRepositories = true;
        try
        {
            if (!combo.Items.Cast<LinkedRepository>().SequenceEqual(repositories))
            {
                combo.BeginUpdate();
                combo.Items.Clear();
                foreach (var repository in repositories)
                    combo.Items.Add(repository);
                combo.EndUpdate();
            }
            combo.SelectedIndex = repositories.Count == 0 ? -1 : Math.Max(0, repositories.FindIndex(r => r.RepositoryId == repositoryId));
            combo.Enabled = repositories.Count > 1;
        }
        finally
        {
            _settingRepositories = false;
        }
    }

    private JobSnapshotDto Selected() => _list.SelectedItems.Count == 0
        ? null
        : _ctrl.Jobs.FirstOrDefault(j => j.JobId.ToString() == _list.SelectedItems[0].Name);

    private bool OnScheduled => _tabs.SelectedIndex == 1;

    private ScheduledLine SelectedScheduled() => _scheduled.SelectedItems.Count == 0 ? null : _scheduled.SelectedItems[0].Tag as ScheduledLine;

    private bool OnLog => _tabs.SelectedIndex == LogTabIndex;

    private KLogDto SelectedLog() => _log.SelectedItems.Count == 0 ? null : _log.SelectedItems[0].Tag as KLogDto;

    private void UpdateButtons()
    {
        _cancel.Visible = !OnScheduled && !OnLog;
        _runNow.Visible = _settings.Visible = OnScheduled;
        _openNote.Visible = _refreshLog.Visible = OnLog;
        _moreLog.Visible = OnLog && _ctrl.LogHasMore;
        var row = SelectedLog();
        _openNote.Text = _ctrl.LogOpenText(row);
        _openNote.Enabled = _ctrl.CanOpenLog(row);
        _cancel.Enabled = Selected() is { } job && _ctrl.CanCancel(job);
        _runNow.Enabled = SelectedScheduled()?.CanRunNow == true;
    }

    // The tab Log again (its first page); a failure is said in the tab.
    private async Task LoadLogAsync()
    {
        _logSummary.Text = WinTexts.BackgroundJobs_LoadingTheLog;
        await _ctrl.LoadLogAsync();
        if (!IsDisposed)
            RefreshView();
    }

    private async Task MoreLogAsync()
    {
        _moreLog.Enabled = false;
        try
        {
            await _ctrl.LoadMoreLogAsync();
            if (!IsDisposed)
                RefreshView();
        }
        finally
        {
            if (!IsDisposed)
                _moreLog.Enabled = true;
        }
    }

    // quiet: the reading of the timer (a failure is not shown each 30 s; the tab keeps what it had).
    private async Task LoadScheduledAsync(bool quiet = false)
    {
        try
        {
            await _ctrl.LoadScheduledAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !quiet)
                ShowInfo(string.Format(WinTexts.BackgroundJobs_TheScheduledJobsCouldNotBe, ex.Message));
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
        if (ShowInfo(string.Format(WinTexts.BackgroundJobs_CancelWhatIsDoneIsKept, _ctrl.KindText(job)), JobTexts.PanelTitle, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        if (!_ctrl.Cancel(job))
            ShowInfo(WinTexts.BackgroundJobs_TheJobIsNoLongerRunning);
    }
}
