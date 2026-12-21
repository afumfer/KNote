using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// A scheduled summary, new or edited (ScheduledSummaryEditorCtrl, stage 3b, B20): a modal window built here and not in the Designer, with the
// fields of the web's dialog in a table (a label and its control per row, a grey help below some): name and Enabled; weekly with its day
// of the week or monthly with its day of the month, and the time; the notes (folder, keywords, «Talks about…» if it can search by meaning);
// the summary (subject, words, language, attributes «By concept»); and the email addresses. Each control writes its value to the schedule
// of the controller; «Accept» closes it if it is valid, and says what is not if it is not.
public class ScheduledSummaryEditorForm : KntForm, IViewScheduledSummaryEditor
{
    #region Private fields

    private readonly ScheduledSummaryEditorCtrl _ctrl;
    private readonly TableLayoutPanel _table;
    private readonly Panel _scroll;
    private readonly FlowLayoutPanel _buttons;
    private readonly ComboBox _dayOfWeek;
    private readonly NumericUpDown _dayOfMonth;
    private readonly Label _dayHelp;
    private readonly Label _folder;
    private readonly Button _allFolders;
    private readonly TextBox _subject;
    private bool _built;

    #endregion

    #region Constructor

    public ScheduledSummaryEditorForm(ScheduledSummaryEditorCtrl ctrl)
    {
        _ctrl = ctrl;
        var schedule = ctrl.Schedule;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 560);
        MinimumSize = new Size(480, 360);
        ShowInTaskbar = false;
        MinimizeBox = false;
        Text = ctrl.ControllerName;

        _table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(10, 8, 10, 4) };
        _scroll.Controls.Add(_table);

        // When.
        AddHeader(WinTexts.BackgroundJobs_When);
        var name = new TextBox { Text = schedule.Name ?? "", MaxLength = ScheduledSummaryRules.MaxNameLength, Dock = DockStyle.Fill };
        name.TextChanged += (s, e) => { schedule.Name = name.Text; _subject.PlaceholderText = _ctrl.SubjectPlaceholder; };
        AddRow(WinTexts.AttributeEditor_Name, name);
        var enabled = new CheckBox { Text = WinTexts.JobSettings_Enabled, AutoSize = true, Checked = schedule.Enabled };
        enabled.CheckedChanged += (s, e) => schedule.Enabled = enabled.Checked;
        AddRow(null, enabled);

        var weekly = new RadioButton { Text = WinTexts.ScheduledSummaryEditor_Weekly, AutoSize = true, Checked = schedule.Frequency == EnumScheduleFrequency.Weekly };
        var monthly = new RadioButton { Text = WinTexts.ScheduledSummaryEditor_Monthly, AutoSize = true, Checked = schedule.Frequency == EnumScheduleFrequency.Monthly };
        weekly.CheckedChanged += (s, e) => { if (weekly.Checked) SetFrequency(EnumScheduleFrequency.Weekly); };
        monthly.CheckedChanged += (s, e) => { if (monthly.Checked) SetFrequency(EnumScheduleFrequency.Monthly); };
        AddRow(WinTexts.ScheduledSummaryEditor_Frequency, Flow(weekly, monthly));

        _dayOfWeek = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
        foreach (var day in ScheduledSummaryEditorCtrl.Days)
            _dayOfWeek.Items.Add(day);
        _dayOfWeek.SelectedItem = schedule.DayOfWeek;
        _dayOfWeek.SelectedIndexChanged += (s, e) => { if (_dayOfWeek.SelectedItem is DayOfWeek day) schedule.DayOfWeek = day; };
        _dayOfMonth = new NumericUpDown { Minimum = ScheduledSummaryRules.MinDayOfMonth, Maximum = ScheduledSummaryRules.MaxDayOfMonth, Width = 70,
            Value = Math.Clamp(schedule.DayOfMonth, ScheduledSummaryRules.MinDayOfMonth, ScheduledSummaryRules.MaxDayOfMonth) };
        _dayOfMonth.ValueChanged += (s, e) => schedule.DayOfMonth = (int)_dayOfMonth.Value;
        _dayHelp = Help("");
        AddRow(WinTexts.ScheduledSummaryEditor_Day, Flow(_dayOfWeek, _dayOfMonth, _dayHelp));

        var time = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
        var times = _ctrl.Times;
        foreach (var minutes in times)
            time.Items.Add(ScheduledSummaryRules.TimeText(minutes));
        time.SelectedIndex = times.IndexOf(schedule.TimeOfDayMinutes);
        time.SelectedIndexChanged += (s, e) => { if (time.SelectedIndex >= 0) schedule.TimeOfDayMinutes = times[time.SelectedIndex]; };
        AddRow(WinTexts.ScheduledSummaryEditor_Time, Flow(time, Help(WinTexts.ScheduledSummaryEditor_OfTheInstallationThatMakesIt)));

        // The notes.
        AddHeader(WinTexts.RepositoryKnowledge_Notes, WinTexts.ScheduledSummaryEditor_TheNotesOfThePeriodAs);
        _folder = new Label { AutoSize = true, Margin = new Padding(3, 7, 9, 3) };
        var changeFolder = new Button { Text = WinTexts.RepositoryExtraction_Change, AutoSize = true, UseVisualStyleBackColor = true };
        changeFolder.Click += async (s, e) => await _ctrl.ChooseFolderAsync();
        _allFolders = new Button { Text = ScheduledSummaryRules.AllFolders, AutoSize = true, UseVisualStyleBackColor = true };
        _allFolders.Click += (s, e) => _ctrl.ClearFolder();
        AddRow(WinTexts.DeletedNotes_Folder, Flow(_folder, changeFolder, _allFolders));
        AddHelpRow(WinTexts.ScheduledSummaryEditor_TheFolderAndItsSubfolders);
        var keywords = new TextBox { Text = schedule.Keywords ?? "", Dock = DockStyle.Fill };
        keywords.TextChanged += (s, e) => schedule.Keywords = keywords.Text;
        AddRow(WinTexts.ScheduledSummaryEditor_Keywords, keywords);
        AddHelpRow(WinTexts.ScheduledSummaryEditor_AsInTheSearchToLeave);
        if (_ctrl.ShowMeaning)
        {
            var meaning = new TextBox { Text = schedule.MeaningText ?? "", Dock = DockStyle.Fill };
            meaning.TextChanged += (s, e) => schedule.MeaningText = meaning.Text;
            AddRow(WinTexts.ScheduledSummaryEditor_TalksAbout, meaning);
            AddHelpRow(WinTexts.ScheduledSummaryEditor_ByMeaningAmongTheNotesOf);
        }

        // The summary.
        AddHeader(WinTexts.RepositoryPeriodSummaryForm_LabelSummary);
        _subject = new TextBox { Text = schedule.Subject ?? "", Dock = DockStyle.Fill, PlaceholderText = _ctrl.SubjectPlaceholder };
        _subject.TextChanged += (s, e) => schedule.Subject = _subject.Text;
        AddRow(WinTexts.ScheduledSummaryEditor_Subject, _subject);
        AddHelpRow(WinTexts.ScheduledSummaryEditor_EmptyTheNameAndTheDates);
        var words = new NumericUpDown { Minimum = PeriodSummaryRules.MinWords, Maximum = PeriodSummaryRules.MaxWords, Increment = 100, Width = 90,
            Value = PeriodSummaryRules.ClampWords(schedule.Words) };
        words.ValueChanged += (s, e) => schedule.Words = (int)words.Value;
        AddRow(WinTexts.NotesSearchParamForm_RadioSearchWords, words);
        AddHelpRow(SummaryTexts.WordsHelp);
        var language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 180, Text = schedule.Language ?? "" };
        language.Items.AddRange(SummaryTexts.Languages.ToArray<object>());
        language.Text = schedule.Language ?? "";
        language.TextChanged += (s, e) => schedule.Language = language.Text;
        AddRow(WinTexts.LongDocumentSummaryForm_LabelLanguage, language);
        AddHelpRow(SummaryTexts.PeriodLanguageHelp);
        if (_ctrl.ConceptChoices.Count == 0)
            AddRow(SummaryTexts.ConceptAttributesLabel, Help(WinTexts.ScheduledSummaryEditor_TheRepositoryHasNoAttributesThat));
        else
        {
            var concepts = new CheckedListBox { CheckOnClick = true, Dock = DockStyle.Fill, Height = 80, IntegralHeight = false };
            foreach (var choice in _ctrl.ConceptChoices)
                concepts.Items.Add(choice, _ctrl.IsConceptChosen(choice.KAttributeId));
            concepts.ItemCheck += (s, e) =>
                _ctrl.SetConceptChosen(((PeriodConceptRules.Choice)concepts.Items[e.Index]).KAttributeId, e.NewValue == CheckState.Checked);
            AddRow(SummaryTexts.ConceptAttributesLabel, concepts);
            AddHelpRow(SummaryTexts.ConceptAttributesHelp);
        }

        // The email.
        AddHeader(WinTexts.Management_Email);
        var addresses = new TextBox { Text = _ctrl.AddressesText ?? "", Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 48, Dock = DockStyle.Fill };
        addresses.TextChanged += (s, e) => _ctrl.AddressesText = addresses.Text;
        AddRow(WinTexts.ScheduledSummaryEditor_EmailAddresses, addresses);
        AddHelpRow(ScheduledSummaryRules.AddressesHelp);

        _buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create(WinTexts.LongDocumentSummaryForm_ButtonCancelRun);
        cancel.DialogResult = DialogResult.Cancel;
        var accept = FooterButtons.Create(WinTexts.ReviewSources_Accept);
        accept.Click += (s, e) => Accept();
        _buttons.Controls.Add(cancel);
        _buttons.Controls.Add(accept);
        CancelButton = cancel;
        AcceptButton = null;

        Controls.Add(_scroll);
        Controls.Add(_buttons);
        _built = true;
        ResumeLayout(true);
    }

    #endregion

    #region IViewScheduledSummaryEditor implementation

    public override void RefreshView()
    {
        if (!_built)
            return;
        var weekly = _ctrl.Schedule.Frequency == EnumScheduleFrequency.Weekly;
        _dayOfWeek.Visible = weekly;
        _dayOfMonth.Visible = !weekly;
        _dayHelp.Text = weekly ? WinTexts.ScheduledSummaryEditor_ItSummarizesThePreviousWeekMonday : WinTexts.ScheduledSummaryEditor_From1To28ItSummarizes;
        _folder.Text = _ctrl.FolderText;
        _allFolders.Enabled = _ctrl.Schedule.FolderId != null;
        _subject.PlaceholderText = _ctrl.SubjectPlaceholder;
    }

    #endregion

    #region Form event handlers

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        // Built in the constructor, before KntForm.OnLoad: its dark mode adjustments reach them.
        RefreshView();
        FitToContent();
    }

    protected override void OnUserClosing(FormClosingEventArgs e) => _ctrl.Finalize();

    #endregion

    #region Private methods

    // The window as high as its fields (no empty space below them), at most 90 % of the screen: beyond that, the fields scroll.
    private void FitToContent()
    {
        var height = _table.GetPreferredSize(new Size(_scroll.ClientSize.Width - _scroll.Padding.Horizontal, 0)).Height
            + _scroll.Padding.Vertical + _buttons.Height;
        var area = Screen.FromControl(this).WorkingArea;
        var frame = Size - ClientSize;
        ClientSize = new Size(ClientSize.Width, Math.Min(height, area.Height * 9 / 10 - frame.Height));
        if (Owner != null)
            CenterToParent();
        else
            CenterToScreen();
    }

    private void SetFrequency(EnumScheduleFrequency frequency)
    {
        _ctrl.Schedule.Frequency = frequency;
        RefreshView();
    }

    private void Accept()
    {
        if (_ctrl.Accept())
        {
            DialogResult = DialogResult.OK;
            Close();
        }
        else
            ShowInfo(string.Join("\r\n", _ctrl.Errors), _ctrl.ControllerName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private int _row;

    private void AddHeader(string title, string description = null)
    {
        var header = new Label { Text = title, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, _row == 0 ? 3 : 12, 3, 3) };
        _table.Controls.Add(header, 0, _row);
        _table.SetColumnSpan(header, 2);
        _row++;
        if (description != null)
        {
            var help = Help(description);
            _table.Controls.Add(help, 0, _row);
            _table.SetColumnSpan(help, 2);
            _row++;
        }
    }

    private void AddRow(string label, Control control)
    {
        if (label != null)
            _table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 12, 3) }, 0, _row);
        _table.Controls.Add(control, 1, _row);
        _row++;
    }

    private void AddHelpRow(string text)
    {
        var help = Help(text);
        help.Margin = new Padding(3, 0, 3, 6);
        _table.Controls.Add(help, 1, _row);
        _row++;
    }

    private static Label Help(string text) =>
        new() { Text = text, AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(3, 7, 3, 3) };

    private static FlowLayoutPanel Flow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
        flow.Controls.AddRange(controls);
        return flow;
    }

    #endregion
}
