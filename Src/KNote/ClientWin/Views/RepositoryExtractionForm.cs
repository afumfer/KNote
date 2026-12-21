using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// Section «Extract knowledge» of the KNote Atlas window (RepositoryExtractionCtrl, stage 5, 5.2), built here and not in the Designer: a
// table with a label and its control per row (a grey help below some): the request, format, words, where to search (folder, period),
// where to save it, language and model; below, the estimate, the progress and the buttons (Estimate, Review sources…, Extract, Cancel)
// with «Open the note»; then «Saved extractions» (5.2b): a list and its buttons (Open, Update, Refresh). Each control writes its value
// to the controller, which discards the estimate when it changes. Always used
// embedded (PanelView()) inside AtlasForm: the form never creates its window, so nothing here uses its BeginInvoke.
public class RepositoryExtractionForm : KntForm, IViewExtraction
{
    #region Private fields

    private sealed record ModelItem(string Text, AiProviderRef Provider)
    {
        public override string ToString() => Text;
    }

    private readonly RepositoryExtractionCtrl _ctrl;
    private readonly Panel _scroll;
    private readonly TableLayoutPanel _table;
    private readonly TextBox _request;
    private readonly ComboBox _format;
    private readonly NumericUpDown _words;
    private readonly Label _searchFolder;
    private readonly Button _allFolders;
    private readonly DateTimePicker _from;
    private readonly DateTimePicker _to;
    private readonly Label _saveFolder;
    private readonly Button _defaultSaveFolder;
    private readonly ComboBox _language;
    private readonly ComboBox _model;
    private readonly Label _estimate;
    private readonly ProgressBar _progress;
    private readonly Label _progressText;
    private readonly FlowLayoutPanel _buttons;
    private readonly Button _estimateButton;
    private readonly Button _review;
    private readonly Button _extract;
    private readonly Button _cancel;
    private readonly LinkLabel _openNote;
    private readonly KntListView _saved;
    private readonly Label _savedText;
    private readonly FlowLayoutPanel _savedButtons;
    private readonly Button _openSaved;
    private readonly Button _updateSaved;
    private readonly Button _proposeSaved;
    private readonly Button _addSavedToCard;
    private bool _filling;
    private bool _fitted;
    private int _row;

    #endregion

    #region Constructor

    public RepositoryExtractionForm(RepositoryExtractionCtrl ctrl)
    {
        _ctrl = ctrl;

        // Sizes and margins in pixels at 96 dpi, through Px: the form never loads, so nothing scales what is built here (and the
        // automatic scaling doesn't widen the controls of a TableLayoutPanel). At 200 %, the buttons of 29 pixels cut their text.
        _table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = Pad(12, 8, 16, 16) };
        _scroll.Controls.Add(_table);

        AddHeader(SummaryTexts.ExtractionTitle, ExtractionSectionRules.Help);

        _request = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = Px(72), Dock = DockStyle.Fill,
            MaxLength = ExtractionPlanRules.MaxRequestLength, AcceptsReturn = true };
        _request.TextChanged += (s, e) => FieldToCtrl(() => _ctrl.Request = _request.Text);
        AddRow(WinTexts.RepositoryExtraction_Request, _request);
        AddHelpRow(ExtractionSectionRules.RequestHelp);

        _format = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(180), FormattingEnabled = true };
        _format.Format += (s, e) => { if (e.ListItem is EnumExtractionFormat format) e.Value = ExtractionDocument.FormatName(format); };
        foreach (var format in ExtractionSectionRules.Formats)
            _format.Items.Add(format);
        _format.SelectedIndexChanged += (s, e) => FieldToCtrl(() => { if (_format.SelectedItem is EnumExtractionFormat format) _ctrl.Format = format; });
        AddRow(WinTexts.RepositoryExtraction_Format, _format);

        _words = new NumericUpDown { Minimum = ExtractionDocument.MinWords, Maximum = ExtractionDocument.MaxWords, Increment = 100, Width = Px(90) };
        _words.ValueChanged += (s, e) => FieldToCtrl(() => _ctrl.Words = (int)_words.Value);
        AddRow(WinTexts.NotesSearchParamForm_RadioSearchWords, _words);
        AddHelpRow(string.Format(WinTexts.RepositoryExtraction_FromTo, ExtractionDocument.MinWords, ExtractionDocument.MaxWords));

        AddHeader(WinTexts.RepositoryExtraction_WhereToSearch);
        _searchFolder = new Label { AutoSize = true, Margin = Pad(3, 7, 9, 3) };
        var changeSearchFolder = new Button { Text = WinTexts.RepositoryExtraction_Change, AutoSize = true, UseVisualStyleBackColor = true };
        changeSearchFolder.Click += async (s, e) => await _ctrl.ChooseSearchFolderAsync();
        _allFolders = new Button { Text = ExtractionSectionRules.AllFolders, AutoSize = true, UseVisualStyleBackColor = true };
        _allFolders.Click += (s, e) => _ctrl.ClearSearchFolder();
        AddRow(WinTexts.RepositoryExtraction_SearchIn, Flow(_searchFolder, changeSearchFolder, _allFolders));
        AddHelpRow(ExtractionSectionRules.SearchInHelp);

        _from = new DateTimePicker { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, Width = Px(130) };
        _to = new DateTimePicker { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, Width = Px(130) };
        _from.ValueChanged += (s, e) => FieldToCtrl(() => _ctrl.From = _from.Checked ? _from.Value.Date : null);
        _to.ValueChanged += (s, e) => FieldToCtrl(() => _ctrl.To = _to.Checked ? _to.Value.Date : null);
        AddRow(WinTexts.RepositoryExtraction_Period, Flow(Help(WinTexts.RepositoryPeriodSummaryForm_LabelFrom), _from, Help(WinTexts.RepositoryExtraction_To), _to));
        AddHelpRow(ExtractionSectionRules.PeriodHelp);

        AddHeader(WinTexts.RepositoryExtraction_TheExtraction);
        _saveFolder = new Label { AutoSize = true, Margin = Pad(3, 7, 9, 3) };
        var changeSaveFolder = new Button { Text = WinTexts.RepositoryExtraction_Change, AutoSize = true, UseVisualStyleBackColor = true };
        changeSaveFolder.Click += async (s, e) => await _ctrl.ChooseSaveFolderAsync();
        _defaultSaveFolder = new Button { Text = ExtractionSectionRules.DefaultSaveFolder, AutoSize = true, UseVisualStyleBackColor = true };
        _defaultSaveFolder.Click += (s, e) => _ctrl.ClearSaveFolder();
        AddRow(WinTexts.RepositoryExtraction_SaveIn, Flow(_saveFolder, changeSaveFolder, _defaultSaveFolder));
        AddHelpRow(ExtractionSectionRules.SaveInHelp);

        _language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = Px(180) };
        _language.Items.AddRange(SummaryTexts.Languages.ToArray<object>());
        _language.TextChanged += (s, e) => FieldToCtrl(() => _ctrl.Language = _language.Text);
        AddRow(WinTexts.LongDocumentSummaryForm_LabelLanguage, _language);
        AddHelpRow(ExtractionSectionRules.LanguageHelp);

        _model = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(360) };
        _model.SelectedIndexChanged += (s, e) => FieldToCtrl(() => _ctrl.Provider = (_model.SelectedItem as ModelItem)?.Provider);
        AddRow(WinTexts.LongDocumentSummaryForm_LabelModel, _model);

        // The estimate, the progress and the buttons, under the fields.
        _estimate = new Label { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Pad(3, 16, 3, 4) };
        AddRow(null, _estimate);
        _progress = new ProgressBar { Dock = DockStyle.Fill, Height = Px(8), Margin = Pad(3, 8, 3, 4) };
        AddRow(null, _progress);
        _progressText = new Label { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Pad(3, 4, 3, 4) };
        AddRow(null, _progressText);

        _buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = Pad(0, 12, 0, 4) };
        _estimateButton = AddButton(SummaryTexts.Estimate, async () => await _ctrl.EstimateAsync());
        _review = AddButton(ExtractionSectionRules.ReviewSources, () => { _ctrl.ReviewSources(); return Task.CompletedTask; });
        _extract = AddButton(ExtractionSectionRules.Extract, async () => await _ctrl.ExtractAsync());
        _cancel = AddButton(SummaryTexts.Cancel, () => { _ctrl.Cancel(); return Task.CompletedTask; });
        _openNote = new LinkLabel { Text = SummaryTexts.OpenNote, AutoSize = true, Margin = Pad(12, 10, 3, 3) };
        _openNote.LinkClicked += async (s, e) => await _ctrl.OpenNoteAsync();
        _buttons.Controls.Add(_openNote);
        AddRow(null, _buttons);

        // «Saved extractions» (5.2b): the list of the repository's, with what can be done with the one selected.
        AddHeader(ExtractionSectionRules.SavedTitle, ExtractionSectionRules.SavedHelp);
        _savedButtons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = Pad(0, 0, 0, 4) };
        _openSaved = AddButton(_savedButtons, ExtractionSectionRules.Open, async () => await _ctrl.OpenSavedAsync());
        _updateSaved = AddButton(_savedButtons, ExtractionSectionRules.Update, async () => await _ctrl.UpdateSavedAsync());
        _proposeSaved = AddButton(_savedButtons, KnowledgeCandidateSectionRules.Propose, async () => await _ctrl.ProposeSavedAsync());
        _addSavedToCard = AddButton(_savedButtons, KnowledgeAddRules.Add, async () => await _ctrl.AddSavedToCardAsync());
        AddButton(_savedButtons, ExtractionSectionRules.Refresh, async () => await _ctrl.LoadSavedAsync());
        AddSpanRow(_savedButtons);
        _saved = new KntListView { Dock = DockStyle.Fill, Height = Px(200), MultiSelect = false, HideSelection = false, FullRowSelect = true,
            ShowItemToolTips = true, Margin = Pad(3, 4, 3, 4) };
        ListViewStyle.ApplyStandard(_saved);
        _saved.Columns.Add(WinTexts.AppInfoAlarms_Note, Px(60), HorizontalAlignment.Left);
        _saved.Columns.Add(WinTexts.DeletedNotes_Topic, Px(300), HorizontalAlignment.Left);
        _saved.Columns.Add(WinTexts.RepositoryExtraction_Date, Px(90), HorizontalAlignment.Left);
        _saved.Columns.Add(WinTexts.LongDocumentSummaryForm_LabelModel, Px(150), HorizontalAlignment.Left);
        _saved.Columns.Add(WinTexts.RepositoryExtraction_Sources, Px(70), HorizontalAlignment.Right);
        _saved.Columns.Add("", Px(260), HorizontalAlignment.Left);
        _saved.Resize += (s, e) => ListViewColumnResizer.FitToContent(_saved, 1);
        _saved.SelectedIndexChanged += (s, e) =>
        {
            if (_filling)
                return;
            _ctrl.SelectedSaved = _saved.SelectedItems.Count > 0 ? _saved.SelectedItems[0].Tag as SavedExtractionDto : null;
            RefreshState();
        };
        _saved.DoubleClick += async (s, e) => await _ctrl.OpenSavedAsync();
        AddSpanRow(_saved);
        _savedText = Help("");
        AddSpanRow(_savedText);

        Controls.Add(_scroll);

        // The buttons as wide as their texts (their font is the one of the window that holds the section).
        _scroll.VisibleChanged += (s, e) =>
        {
            if (_fitted || !_scroll.Visible)
                return;
            _fitted = true;
            FooterButtons.FitTexts(_buttons);
            FooterButtons.FitTexts(_savedButtons);
        };
    }

    #endregion

    #region IViewExtraction implementation

    public Control PanelView()
    {
        return _scroll;
    }

    // The fields as the controller has them (a repository read) and the rest of the section.
    public override void RefreshView()
    {
        _filling = true;
        try
        {
            if (_request.Text != _ctrl.Request)
                _request.Text = _ctrl.Request;
            _format.SelectedItem = _ctrl.Format;
            _words.Value = Math.Clamp(_ctrl.Words, ExtractionDocument.MinWords, ExtractionDocument.MaxWords);
            SetDate(_from, _ctrl.From);
            SetDate(_to, _ctrl.To);
            if (_language.Text != _ctrl.Language)
                _language.Text = _ctrl.Language;
            ShowModels();
            _searchFolder.Text = _ctrl.SearchFolderText;
            _allFolders.Enabled = _ctrl.SearchFolder != null;
            _saveFolder.Text = _ctrl.SaveFolderText;
            _defaultSaveFolder.Enabled = _ctrl.SaveFolder != null;
            ShowSaved();
        }
        finally
        {
            _filling = false;
        }
        RefreshState();
    }

    // «Update» (5.2b): OK and Cancel; Cancel the default button if nothing changed.
    public bool Confirm(string question, string caption, bool cancelByDefault) =>
        KntMessageBox.Show(question, caption, MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
            cancelByDefault ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) == DialogResult.OK;

    public string AskCardName(SavedExtractionDto extraction, IReadOnlyList<KnowledgeCardInfoDto> cards, string previousName)
    {
        using var form = new KnowledgeProposeForm(extraction, cards, previousName);
        return form.ShowDialog(_scroll.FindForm()) == DialogResult.OK ? form.CardName : null;
    }

    // «Add to a card…» (5.5c).
    public KnowledgeAddToCardChoice AskCardToAdd(KnowledgeAddToCardInput input)
    {
        using var form = new KnowledgeAddToCardForm(input);
        return form.ShowDialog(_scroll.FindForm()) == DialogResult.OK ? form.Choice : null;
    }

    #endregion

    #region Private methods

    // A field written by the user: to the controller, and what depends on it (the estimate is discarded, the buttons).
    private void FieldToCtrl(Action write)
    {
        if (_filling)
            return;
        write();
        RefreshState();
    }

    private void RefreshState()
    {
        var running = _ctrl.IsRunning;
        // Without an estimate, why the fields can't be used (once something is written).
        var fieldsError = _ctrl.EstimateText.Length == 0 && _ctrl.Request.Trim().Length > 0 ? _ctrl.FieldsError : null;
        // Without an estimate nor an error, why the last one is gone (a field changed after it).
        var discarded = fieldsError == null && _ctrl.EstimateText.Length == 0 ? _ctrl.DiscardedText : null;
        _estimate.Text = fieldsError ?? discarded ?? _ctrl.EstimateText;
        _estimate.ForeColor = _ctrl.EstimateError != null || fieldsError != null ? Color.Firebrick
            : discarded != null ? SystemColors.GrayText : SystemColors.ControlText;
        _estimate.Visible = _estimate.Text.Length > 0;

        // The run's progress, or a bar that moves while the AI plans and KNote searches (the estimate says no number before it ends).
        var progress = _ctrl.Progress;
        // While «Update» searches the notes again (before it asks), the bar too.
        var estimating = (_ctrl.IsEstimating || _ctrl.IsCheckingUpdate) && !running;
        _progress.Visible = running || estimating;
        _progress.Maximum = Math.Max(progress?.CallsTotal ?? 1, 1);
        _progress.Value = Math.Min(progress?.CallsDone ?? 0, _progress.Maximum);
        _progress.Style = !estimating && (progress?.CallsTotal > 0 || progress?.Phase == EnumDocumentProcessPhase.Queued)
            ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee;
        _progressText.Text = running ? $"{_ctrl.ProgressText}\r\n{SummaryTexts.ExtractionRunning}" : _ctrl.ProgressText;
        _progressText.ForeColor = progress?.Phase == EnumDocumentProcessPhase.Failed ? Color.Firebrick : SystemColors.ControlText;
        _progressText.Visible = _progressText.Text.Length > 0;

        _estimateButton.Enabled = _ctrl.CanEstimate;
        _review.Enabled = _ctrl.CanReview;
        _extract.Enabled = _ctrl.CanExtract;
        _cancel.Visible = _ctrl.IsEstimating || running;
        _openNote.Visible = _ctrl.CanOpenNote;

        _openSaved.Enabled = _ctrl.CanOpenSaved;
        _updateSaved.Enabled = _ctrl.CanUpdateSaved;
        _proposeSaved.Enabled = _ctrl.CanProposeSaved;
        _addSavedToCard.Enabled = _ctrl.CanAddSavedToCard;
        _savedText.Text = _ctrl.SavedError ?? (_ctrl.IsCheckingUpdate ? ExtractionSectionRules.CheckingUpdate
            : _ctrl.SavedExtractions == null ? WinTexts.RepositoryExtraction_ReadingTheSavedExtractions
            : _ctrl.SavedExtractions.Count == 0 ? ExtractionSectionRules.NoSaved
            : _ctrl.SelectedSaved is { CanUpdate: false } ? ExtractionSectionRules.NoHeader : "");
        _savedText.ForeColor = _ctrl.SavedError != null ? Color.Firebrick : SystemColors.GrayText;
        _savedText.Visible = _savedText.Text.Length > 0;
    }

    // The list as the controller has it, only if it changed (a refresh of the section must not lose the scroll nor the selection).
    private void ShowSaved()
    {
        var list = _ctrl.SavedExtractions ?? new List<SavedExtractionDto>();
        if (!_saved.Items.Cast<ListViewItem>().Select(i => i.Tag).SequenceEqual(list))
        {
            _saved.BeginUpdate();
            _saved.Items.Clear();
            foreach (var saved in list)
            {
                var state = ExtractionSectionRules.State(saved);
                var item = new ListViewItem($"#{saved.NoteNumber}") { Tag = saved, ToolTipText = saved.Header?.Request ?? state };
                item.SubItems.Add(saved.Topic ?? "");
                item.SubItems.Add(saved.Date.ToString("yyyy-MM-dd"));
                item.SubItems.Add(saved.Header?.Model ?? "");
                item.SubItems.Add(ExtractionSectionRules.SourcesText(saved));
                item.SubItems.Add(state);
                _saved.Items.Add(item);
            }
            _saved.EndUpdate();
            ListViewColumnResizer.FitToContent(_saved, 1);
        }
        foreach (ListViewItem item in _saved.Items)
            item.Selected = item.Tag == _ctrl.SelectedSaved;
    }

    private void ShowModels()
    {
        var items = new List<ModelItem> { new(ExtractionSectionRules.RecommendedModel, null) };
        items.AddRange(_ctrl.Providers.Select(p => new ModelItem($"{p.Alias} ({p.Model})", p)));
        if (!_model.Items.Cast<ModelItem>().Select(i => i.Provider).SequenceEqual(items.Select(i => i.Provider)))
        {
            _model.Items.Clear();
            _model.Items.AddRange(items.ToArray<object>());
        }
        _model.SelectedItem = _model.Items.Cast<ModelItem>().FirstOrDefault(i => i.Provider == _ctrl.Provider) ?? _model.Items[0];
    }

    private static void SetDate(DateTimePicker picker, DateTime? date)
    {
        if (date is DateTime value)
            picker.Value = value;
        picker.Checked = date != null;
    }

    private Button AddButton(string text, Func<Task> click) => AddButton(_buttons, text, click);

    private Button AddButton(FlowLayoutPanel buttons, string text, Func<Task> click)
    {
        var button = FooterButtons.Create(text);
        button.Size = LogicalToDeviceUnits(button.Size);
        button.Margin = Pad(3, 3, 3, 3);
        button.Click += async (s, e) => await click();
        buttons.Controls.Add(button);
        return button;
    }

    private void AddHeader(string title, string description = null)
    {
        var header = new Label { Text = title, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = Pad(3, _row == 0 ? 3 : 20, 3, 6) };
        _table.Controls.Add(header, 0, _row);
        _table.SetColumnSpan(header, 2);
        _row++;
        if (description != null)
        {
            var help = Help(description);
            help.Margin = Pad(3, 0, 3, 10);
            _table.Controls.Add(help, 0, _row);
            _table.SetColumnSpan(help, 2);
            _row++;
        }
    }

    private void AddRow(string label, Control control)
    {
        if (label != null)
            _table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Left, Margin = Pad(3, 10, 20, 4) }, 0, _row);
        // Some room above and below each field (the ones with their own margin keep it).
        if (control.Margin == new Padding(3))
            control.Margin = Pad(3, 6, 3, 4);
        _table.Controls.Add(control, 1, _row);
        _row++;
    }

    // A control as wide as the table, under the label column too.
    private void AddSpanRow(Control control)
    {
        _table.Controls.Add(control, 0, _row);
        _table.SetColumnSpan(control, 2);
        _row++;
    }

    private void AddHelpRow(string text)
    {
        var help = Help(text);
        help.Margin = Pad(3, 2, 3, 10);
        _table.Controls.Add(help, 1, _row);
        _row++;
    }

    private Label Help(string text) =>
        new() { Text = text, AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Pad(3, 7, 3, 3) };

    private FlowLayoutPanel Flow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Pad(0, 4, 0, 2) };
        flow.Controls.AddRange(controls);
        return flow;
    }

    // Pixels at 96 dpi to the ones of the screen.
    private int Px(int pixels) => LogicalToDeviceUnits(pixels);

    private Padding Pad(int left, int top, int right, int bottom) => new(Px(left), Px(top), Px(right), Px(bottom));

    #endregion
}
