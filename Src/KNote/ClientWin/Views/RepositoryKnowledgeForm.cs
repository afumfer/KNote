using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// Section «Knowledge base» of the KNote Atlas window (RepositoryKnowledgeCtrl, stage 5, 5.4a), built here and not in the Designer, as
// «Extract knowledge»: the line of the job, the summary of the cards, the buttons of the card selected (New card…, Open, Write now or
// Update now, Rewrite, Archive or Reactivate, Open the catalog, Refresh), the list (a row per class of a card, as the catalog), the model,
// what the last action said, the progress of the run of a card (Cancel, Open the note), «Candidates» (5.5b: Accept…, Add to a card…, Dismiss, Open note,
// Open extraction), «To review» (5.4b: the buttons of the kind of the item selected) and the settings with Save. Always used embedded
// (PanelView()) inside AtlasForm: the form never creates its window, so nothing here uses its BeginInvoke. Sizes and margins in pixels at
// 96 dpi, through Px (the form never loads, so nothing scales what is built here).
public class RepositoryKnowledgeForm : KntForm, IViewKnowledge
{
    #region Private fields

    private sealed record ModelItem(string Text, AiProviderRef Provider)
    {
        public override string ToString() => Text;
    }

    private readonly RepositoryKnowledgeCtrl _ctrl;
    private readonly Panel _scroll;
    private readonly TableLayoutPanel _table;
    private readonly Label _jobLine;
    private readonly Label _summary;
    private readonly FlowLayoutPanel _cardButtons;
    private readonly Button _newCard;
    private readonly Button _open;
    private readonly Button _write;
    private readonly Button _rewrite;
    private readonly Button _archive;
    private readonly Button _openCatalog;
    private readonly KntListView _cards;
    private readonly ComboBox _model;
    private readonly Label _notice;
    private readonly ProgressBar _progress;
    private readonly Label _progressText;
    private readonly FlowLayoutPanel _runButtons;
    private readonly Button _cancel;
    private readonly LinkLabel _openNote;
    private readonly Label _candidatesSummary;
    private readonly FlowLayoutPanel _candidateButtons;
    private readonly Button _accept;
    private readonly Button _addToCard;
    private readonly Button _dismiss;
    private readonly Button _openSample;
    private readonly Button _openExtraction;
    private readonly KntListView _candidates;
    private readonly Label _reviewSummary;
    private readonly FlowLayoutPanel _reviewButtons;
    private readonly Button _markReviewed;
    private readonly Button _openCited;
    private readonly Button _rewriteReviewed;
    private readonly Button _keepEdited;
    private readonly Button _archiveReviewed;
    private readonly Button _keep;
    private readonly Button _openReviewCard;
    private readonly KntListView _review;
    private readonly ComboBox _language;
    private readonly NumericUpDown _words;
    private readonly NumericUpDown _sources;
    private readonly FlowLayoutPanel _settingsButtons;
    private bool _filling;
    private bool _fitted;
    private int _row;

    #endregion

    #region Constructor

    public RepositoryKnowledgeForm(RepositoryKnowledgeCtrl ctrl)
    {
        _ctrl = ctrl;

        _table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = Pad(12, 8, 16, 16) };
        _scroll.Controls.Add(_table);

        AddHeader(WinTexts.Atlas_KnowledgeBase, KnowledgeSectionRules.Help);
        _jobLine = Line("");
        AddSpanRow(_jobLine);
        _summary = Line("");
        AddSpanRow(_summary);

        _cardButtons = Buttons();
        _newCard = AddButton(_cardButtons, KnowledgeSectionRules.NewCardText, async () => await _ctrl.NewCardAsync());
        _open = AddButton(_cardButtons, KnowledgeSectionRules.Open, async () => await _ctrl.OpenSelectedAsync());
        _write = AddButton(_cardButtons, KnowledgeSectionRules.UpdateNow, async () => await _ctrl.WriteAsync(rewrite: false));
        _rewrite = AddButton(_cardButtons, KnowledgeSectionRules.Rewrite, async () => await _ctrl.WriteAsync(rewrite: true));
        _archive = AddButton(_cardButtons, KnowledgeSectionRules.ReactivateText, async () => await _ctrl.ArchiveOrReactivateAsync());
        _openCatalog = AddButton(_cardButtons, KnowledgeSectionRules.OpenCatalog, async () => await _ctrl.OpenCatalogAsync());
        AddButton(_cardButtons, KnowledgeSectionRules.Refresh, async () => await _ctrl.RefreshAsync());
        AddSpanRow(_cardButtons);

        _cards = new KntListView { Dock = DockStyle.Fill, Height = Px(240), MultiSelect = false, HideSelection = false, FullRowSelect = true,
            ShowItemToolTips = true, Margin = Pad(3, 4, 3, 4) };
        ListViewStyle.ApplyStandard(_cards);
        _cards.Columns.Add(WinTexts.RepositoryKnowledge_Class, Px(130), HorizontalAlignment.Left);
        _cards.Columns.Add(WinTexts.RepositoryKnowledge_Card, Px(240), HorizontalAlignment.Left);
        _cards.Columns.Add(WinTexts.RepositoryExtraction_Sources, Px(70), HorizontalAlignment.Right);
        _cards.Columns.Add(WinTexts.RepositoryKnowledge_Written, Px(120), HorizontalAlignment.Left);
        _cards.Columns.Add(WinTexts.LongDocumentSummaryForm_LabelModel, Px(140), HorizontalAlignment.Left);
        _cards.Columns.Add("", Px(120), HorizontalAlignment.Left);
        _cards.Resize += (s, e) => ListViewColumnResizer.FitToContent(_cards, 1);
        _cards.SelectedIndexChanged += (s, e) =>
        {
            if (_filling)
                return;
            _ctrl.Selected = _cards.SelectedItems.Count > 0 ? (_cards.SelectedItems[0].Tag as KnowledgeSectionRow)?.Card : null;
            RefreshState();
        };
        _cards.DoubleClick += async (s, e) => await _ctrl.OpenSelectedAsync();
        AddSpanRow(_cards);

        _model = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(360) };
        _model.SelectedIndexChanged += (s, e) => { if (!_filling) _ctrl.Provider = (_model.SelectedItem as ModelItem)?.Provider; };
        AddRow(WinTexts.LongDocumentSummaryForm_LabelModel, _model);
        AddHelpRow(WinTexts.RepositoryKnowledge_TheOneWriteNowUpdateNow);

        _notice = Line("");
        _notice.Margin = Pad(3, 10, 3, 4);
        AddSpanRow(_notice);
        _progress = new ProgressBar { Dock = DockStyle.Fill, Height = Px(8), Margin = Pad(3, 8, 3, 4) };
        AddSpanRow(_progress);
        _progressText = Line("");
        AddSpanRow(_progressText);
        _runButtons = Buttons();
        _cancel = AddButton(_runButtons, SummaryTexts.Cancel, () => { _ctrl.Cancel(); return Task.CompletedTask; });
        _openNote = new LinkLabel { Text = SummaryTexts.OpenNote, AutoSize = true, Margin = Pad(12, 10, 3, 3) };
        _openNote.LinkClicked += async (s, e) => await _ctrl.OpenRunNoteAsync();
        _runButtons.Controls.Add(_openNote);
        AddSpanRow(_runButtons);

        // «Candidates» (5.5b): the subjects that could have a card, and what can be done with the one selected.
        AddHeader(KnowledgeCandidateSectionRules.Title, KnowledgeCandidateSectionRules.Help);
        _candidatesSummary = Line("");
        AddSpanRow(_candidatesSummary);
        _candidateButtons = Buttons();
        _accept = AddButton(_candidateButtons, KnowledgeCandidateSectionRules.Accept, async () => await _ctrl.AcceptCandidateAsync());
        _addToCard = AddButton(_candidateButtons, KnowledgeAddRules.Add, async () => await _ctrl.AddCandidateToCardAsync());
        _dismiss = AddButton(_candidateButtons, KnowledgeCandidateSectionRules.Dismiss, async () => await _ctrl.DismissCandidateAsync());
        _openSample = AddButton(_candidateButtons, KnowledgeCandidateSectionRules.OpenNote, () => OpenNoteAsync(_openSample,
            _ctrl.CandidateNotes.Select(n => (n.NoteNumber, KnowledgeCandidateSectionRules.Sample(n))).ToList()));
        _openExtraction = AddButton(_candidateButtons, KnowledgeCandidateSectionRules.OpenExtraction, async () => await _ctrl.OpenExtractionAsync());
        AddSpanRow(_candidateButtons);
        _candidates = new KntListView { Dock = DockStyle.Fill, Height = Px(200), MultiSelect = false, HideSelection = false, FullRowSelect = true,
            ShowItemToolTips = true, Margin = Pad(3, 4, 3, 4) };
        ListViewStyle.ApplyStandard(_candidates);
        _candidates.Columns.Add(WinTexts.AttributeEditor_Name, Px(180), HorizontalAlignment.Left);
        _candidates.Columns.Add(WinTexts.Common_Origin, Px(130), HorizontalAlignment.Left);
        _candidates.Columns.Add(WinTexts.RepositoryKnowledge_Notes, Px(60), HorizontalAlignment.Right);
        _candidates.Columns.Add(WinTexts.RepositoryKnowledge_Folders, Px(70), HorizontalAlignment.Right);
        _candidates.Columns.Add(WinTexts.RepositoryKnowledge_Examples, Px(300), HorizontalAlignment.Left);
        _candidates.Resize += (s, e) => ListViewColumnResizer.FitToContent(_candidates, 4);
        _candidates.SelectedIndexChanged += (s, e) =>
        {
            if (_filling)
                return;
            _ctrl.CandidateSelected = _candidates.SelectedItems.Count > 0 ? _candidates.SelectedItems[0].Tag as KnowledgeCandidateDto : null;
            RefreshState();
        };
        _candidates.DoubleClick += async (s, e) => await _ctrl.AcceptCandidateAsync();
        AddSpanRow(_candidates);

        // «To review» (5.4b): the buttons of the kind of the item selected, and «Open card» for all.
        AddHeader(KnowledgeReviewRules.Title, KnowledgeReviewRules.Help);
        _reviewSummary = Line("");
        AddSpanRow(_reviewSummary);
        _reviewButtons = Buttons();
        _markReviewed = AddButton(_reviewButtons, KnowledgeReviewRules.MarkReviewed, async () => await _ctrl.MarkReviewedAsync());
        _openCited = AddButton(_reviewButtons, KnowledgeReviewRules.OpenNote, () => OpenNoteAsync(_openCited,
            _ctrl.ReviewNotes.Select(n => (n, $"#{n}")).ToList()));
        _rewriteReviewed = AddButton(_reviewButtons, KnowledgeReviewRules.Rewrite, async () => await _ctrl.RewriteReviewedAsync());
        _keepEdited = AddButton(_reviewButtons, KnowledgeReviewRules.KeepEdited, async () => await _ctrl.KeepEditedAsync());
        _archiveReviewed = AddButton(_reviewButtons, KnowledgeReviewRules.Archive, async () => await _ctrl.ArchiveReviewedAsync());
        _keep = AddButton(_reviewButtons, KnowledgeReviewRules.Keep, async () => await _ctrl.KeepAsync());
        _openReviewCard = AddButton(_reviewButtons, KnowledgeReviewRules.OpenCard, async () => await _ctrl.OpenReviewCardAsync());
        AddSpanRow(_reviewButtons);
        _review = new KntListView { Dock = DockStyle.Fill, Height = Px(160), MultiSelect = false, HideSelection = false, FullRowSelect = true,
            ShowItemToolTips = true, Margin = Pad(3, 4, 3, 4) };
        ListViewStyle.ApplyStandard(_review);
        _review.Columns.Add(WinTexts.RepositoryKnowledge_Card, Px(180), HorizontalAlignment.Left);
        _review.Columns.Add(WinTexts.RepositoryChanges_What, Px(130), HorizontalAlignment.Left);
        _review.Columns.Add(WinTexts.RepositoryKnowledge_Detail, Px(400), HorizontalAlignment.Left);
        _review.Resize += (s, e) => ListViewColumnResizer.FitToContent(_review, 2);
        _review.SelectedIndexChanged += (s, e) =>
        {
            if (_filling)
                return;
            _ctrl.ReviewSelected = _review.SelectedItems.Count > 0 ? _review.SelectedItems[0].Tag as KnowledgeReviewItemDto : null;
            RefreshState();
        };
        _review.DoubleClick += async (s, e) => await _ctrl.OpenReviewCardAsync();
        AddSpanRow(_review);

        AddHeader(WinTexts.RepositoryKnowledge_Settings, KnowledgeSectionRules.SettingsHelp);
        _language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = Px(180) };
        _language.Items.AddRange(SummaryTexts.Languages.ToArray<object>());
        _language.TextChanged += (s, e) => { if (!_filling && _ctrl.Settings != null) _ctrl.Settings.Language = _language.Text; };
        AddRow(WinTexts.LongDocumentSummaryForm_LabelLanguage, _language);
        _words = new NumericUpDown { Minimum = KnowledgeSettingsDto.MinWords, Maximum = KnowledgeSettingsDto.MaxWords, Increment = 50, Width = Px(90) };
        _words.ValueChanged += (s, e) => { if (!_filling && _ctrl.Settings != null) _ctrl.Settings.Words = (int)_words.Value; };
        AddRow(WinTexts.NotesSearchParamForm_RadioSearchWords, _words);
        AddHelpRow(string.Format(WinTexts.RepositoryExtraction_FromTo, KnowledgeSettingsDto.MinWords, KnowledgeSettingsDto.MaxWords));
        _sources = new NumericUpDown { Minimum = KnowledgeSettingsDto.MinSources, Maximum = KnowledgeSettingsDto.MaxSourcesLimit, Width = Px(90) };
        _sources.ValueChanged += (s, e) => { if (!_filling && _ctrl.Settings != null) _ctrl.Settings.MaxSources = (int)_sources.Value; };
        AddRow(WinTexts.RepositoryExtraction_Sources, _sources);
        AddHelpRow(string.Format(WinTexts.RepositoryKnowledge_TheMostNotesACardReads, KnowledgeSettingsDto.MinSources, KnowledgeSettingsDto.MaxSourcesLimit));
        _settingsButtons = Buttons();
        AddButton(_settingsButtons, WinTexts.Common_Save, async () => await _ctrl.SaveSettingsAsync());
        AddRow(null, _settingsButtons);

        Controls.Add(_scroll);

        // The buttons as wide as their texts (their font is the one of the window that holds the section).
        _scroll.VisibleChanged += (s, e) =>
        {
            if (_fitted || !_scroll.Visible)
                return;
            _fitted = true;
            FooterButtons.FitTexts(_cardButtons);
            FooterButtons.FitTexts(_runButtons);
            FooterButtons.FitTexts(_candidateButtons);
            FooterButtons.FitTexts(_reviewButtons);
            FooterButtons.FitTexts(_settingsButtons);
        };
    }

    #endregion

    #region IViewKnowledge implementation

    public Control PanelView()
    {
        return _scroll;
    }

    public override void RefreshView()
    {
        _filling = true;
        try
        {
            ShowCards();
            ShowCandidates();
            ShowReview();
            ShowModels();
            var settings = _ctrl.Settings;
            if (settings != null)
            {
                if (_language.Text != (settings.Language ?? ""))
                    _language.Text = settings.Language ?? "";
                _words.Value = Math.Clamp(settings.Words, KnowledgeSettingsDto.MinWords, KnowledgeSettingsDto.MaxWords);
                _sources.Value = Math.Clamp(settings.MaxSources, KnowledgeSettingsDto.MinSources, KnowledgeSettingsDto.MaxSourcesLimit);
            }
        }
        finally
        {
            _filling = false;
        }
        RefreshState();
    }

    public bool Confirm(string question, string caption, bool cancelByDefault) =>
        KntMessageBox.Show(question, caption, MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
            cancelByDefault ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) == DialogResult.OK;

    public KnowledgeNewCardInput AskNewCard(IReadOnlyList<string> profileClasses, IReadOnlyList<KnowledgeCardInfoDto> cards, KnowledgeNewCardInput previous)
    {
        using var form = new KnowledgeNewCardForm(profileClasses, cards, previous);
        return form.ShowDialog(_scroll.FindForm()) == DialogResult.OK ? form.Input : null;
    }

    public string AskReviewComment(KnowledgeReviewItemDto item)
    {
        using var form = new KnowledgeReviewedForm(item);
        return form.ShowDialog(_scroll.FindForm()) == DialogResult.OK ? form.Comment : null;
    }

    public KnowledgeNewCardInput AskAcceptCandidate(IReadOnlyList<string> profileClasses, IReadOnlyList<KnowledgeCardInfoDto> cards,
        KnowledgeCandidateDto candidate, KnowledgeNewCardInput previous)
    {
        using var form = new KnowledgeNewCardForm(profileClasses, cards, previous, candidate);
        return form.ShowDialog(_scroll.FindForm()) == DialogResult.OK ? form.Input : null;
    }

    // «Add to a card…» (5.5c).
    public KnowledgeAddToCardChoice AskCardToAdd(KnowledgeAddToCardInput input)
    {
        using var form = new KnowledgeAddToCardForm(input);
        return form.ShowDialog(_scroll.FindForm()) == DialogResult.OK ? form.Choice : null;
    }

    #endregion

    #region Private methods

    private void RefreshState()
    {
        var running = _ctrl.IsRunning;
        _jobLine.Text = _ctrl.JobLine;
        _jobLine.Visible = _jobLine.Text.Length > 0;
        _summary.Text = _ctrl.LoadError ?? (_ctrl.Base == null ? WinTexts.RepositoryKnowledge_ReadingTheKnowledgeBase : _ctrl.Summary);
        _summary.ForeColor = _ctrl.LoadError != null ? Color.Firebrick : SystemColors.ControlText;

        _newCard.Enabled = _ctrl.CanNewCard;
        _open.Enabled = _ctrl.Selected != null;
        _write.Text = _ctrl.WriteLabel;
        _write.Enabled = _ctrl.CanWrite;
        _rewrite.Enabled = _ctrl.CanRewrite;
        _archive.Text = _ctrl.Selected?.IsArchived == true ? KnowledgeSectionRules.ReactivateText : KnowledgeSectionRules.ArchiveText;
        _archive.Enabled = _ctrl.CanArchiveOrReactivate;
        _openCatalog.Enabled = _ctrl.CanOpenCatalog;
        _model.Enabled = !running;

        _notice.Text = _ctrl.IsChecking ? KnowledgeSectionRules.Checking : _ctrl.Notice ?? "";
        _notice.Visible = _notice.Text.Length > 0;

        var progress = _ctrl.Progress;
        var checking = _ctrl.IsChecking && !running;
        _progress.Visible = running || checking;
        _progress.Maximum = Math.Max(progress?.CallsTotal ?? 1, 1);
        _progress.Value = Math.Min(progress?.CallsDone ?? 0, _progress.Maximum);
        _progress.Style = !checking && (progress?.CallsTotal > 0 || progress?.Phase == EnumDocumentProcessPhase.Queued)
            ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee;
        _progressText.Text = _ctrl.ProgressText;
        _progressText.ForeColor = progress?.Phase == EnumDocumentProcessPhase.Failed ? Color.Firebrick : SystemColors.ControlText;
        _progressText.Visible = _progressText.Text.Length > 0;
        _cancel.Visible = running;
        _openNote.Visible = _ctrl.CanOpenNote;
        _runButtons.Visible = _cancel.Visible || _openNote.Visible;

        _candidatesSummary.Text = _ctrl.CandidatesSummary;
        _candidateButtons.Visible = _candidates.Visible = _ctrl.Candidates?.Candidates.Count > 0;
        _accept.Enabled = _ctrl.CanAcceptCandidate;
        _addToCard.Enabled = _ctrl.CanAddCandidateToCard;
        _dismiss.Enabled = _ctrl.CanDismissCandidate;
        _openSample.Enabled = _ctrl.CandidateNotes.Count > 0;
        _openExtraction.Visible = _ctrl.CanOpenExtraction;

        _reviewSummary.Text = _ctrl.Base == null ? "" : _ctrl.ReviewSummary;
        _markReviewed.Visible = _ctrl.CanMarkReviewed;
        _openCited.Visible = _ctrl.ReviewNotes.Count > 0;
        _rewriteReviewed.Visible = _keepEdited.Visible = _ctrl.CanKeepEdited;
        _rewriteReviewed.Enabled = _ctrl.CanRewriteReviewed;
        _archiveReviewed.Visible = _keep.Visible = _ctrl.CanArchiveOrKeep;
        _openReviewCard.Enabled = _ctrl.CanOpenReviewCard;
        _review.Visible = _ctrl.ReviewItems.Count > 0;
    }

    // The list as the controller has it, only if it changed (a refresh must not lose the scroll nor the selection).
    private void ShowCards()
    {
        var rows = _ctrl.Rows ?? new List<KnowledgeSectionRow>();
        if (!_cards.Items.Cast<ListViewItem>().Select(i => i.Tag).SequenceEqual(rows))
        {
            _cards.BeginUpdate();
            _cards.Items.Clear();
            foreach (var row in rows)
            {
                var card = row.Card;
                var item = new ListViewItem(row.Group) { Tag = row, ToolTipText = $"{card.Name}: {KnowledgeSectionRules.Classes(card)}" };
                item.SubItems.Add($"#{card.NoteNumber} {card.Name}");
                item.SubItems.Add(card.Sources.ToString());
                item.SubItems.Add(KnowledgeSectionRules.Written(card));
                item.SubItems.Add(KnowledgeSectionRules.Model(card));
                item.SubItems.Add(KnowledgeSectionRules.Mark(card));
                _cards.Items.Add(item);
            }
            _cards.EndUpdate();
            ListViewColumnResizer.FitToContent(_cards, 1);
        }
        // The first row of the card selected (a card is in a row per class).
        var selected = _cards.Items.Cast<ListViewItem>().FirstOrDefault(i => (i.Tag as KnowledgeSectionRow)?.Card.NoteId == _ctrl.Selected?.NoteId);
        foreach (ListViewItem item in _cards.Items)
            item.Selected = item == selected;
    }

    // «Candidates» as the controller has it, only if it changed (a refresh must not lose the scroll nor the selection).
    private void ShowCandidates()
    {
        var candidates = _ctrl.Candidates?.Candidates ?? new List<KnowledgeCandidateDto>();
        if (!_candidates.Items.Cast<ListViewItem>().Select(i => i.Tag).SequenceEqual(candidates))
        {
            _candidates.BeginUpdate();
            _candidates.Items.Clear();
            foreach (var candidate in candidates)
            {
                var row = new ListViewItem(candidate.Name)
                {
                    Tag = candidate,
                    ToolTipText = string.Join("\r\n", KnowledgeCandidateSectionRules.Samples(candidate).Select(KnowledgeCandidateSectionRules.Sample))
                };
                row.SubItems.Add(KnowledgeCandidateSectionRules.From(candidate));
                row.SubItems.Add(candidate.Notes.ToString());
                row.SubItems.Add(candidate.Folders.ToString());
                row.SubItems.Add(KnowledgeCandidateSectionRules.Examples(candidate));
                _candidates.Items.Add(row);
            }
            _candidates.EndUpdate();
            ListViewColumnResizer.FitToContent(_candidates, 4);
        }
        foreach (ListViewItem row in _candidates.Items)
            row.Selected = row.Tag == _ctrl.CandidateSelected;
    }

    // «To review» as the controller has it, only if it changed (a refresh must not lose the scroll nor the selection).
    private void ShowReview()
    {
        var items = _ctrl.ReviewItems ?? new List<KnowledgeReviewItemDto>();
        if (!_review.Items.Cast<ListViewItem>().Select(i => i.Tag).SequenceEqual(items))
        {
            _review.BeginUpdate();
            _review.Items.Clear();
            foreach (var item in items)
            {
                var detail = KnowledgeReviewRules.Detail(item);
                var row = new ListViewItem(KnowledgeReviewRules.Card(item)) { Tag = item, ToolTipText = detail };
                row.SubItems.Add(KnowledgeReviewRules.What(item));
                row.SubItems.Add(detail);
                _review.Items.Add(row);
            }
            _review.EndUpdate();
            ListViewColumnResizer.FitToContent(_review, 2);
        }
        foreach (ListViewItem row in _review.Items)
            row.Selected = row.Tag == _ctrl.ReviewSelected;
    }

    // «Open note» of a contradiction or of a candidate: its note, or a menu with them.
    private async Task OpenNoteAsync(Button button, List<(int Number, string Text)> notes)
    {
        if (notes.Count == 1)
        {
            await _ctrl.OpenNoteByNumberAsync(notes[0].Number);
            return;
        }
        var menu = new KntContextMenuStrip();
        // «&» of a topic as it is, not as the key of the menu.
        foreach (var (number, text) in notes)
            menu.Items.Add(text.Replace("&", "&&"), null, async (s, e) => await _ctrl.OpenNoteByNumberAsync(number));
        // The menu freed once its click ran (the click comes after Closed).
        menu.Closed += (s, e) => button.BeginInvoke(menu.Dispose);
        menu.Show(button, new Point(0, button.Height));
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

    private FlowLayoutPanel Buttons() =>
        new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = Pad(0, 6, 0, 4) };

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
        if (control.Margin == new Padding(3))
            control.Margin = Pad(3, 6, 3, 4);
        _table.Controls.Add(control, 1, _row);
        _row++;
    }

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

    private Label Line(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Pad(3, 4, 3, 4) };

    private Label Help(string text) =>
        new() { Text = text, AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Pad(3, 7, 3, 3) };

    // Pixels at 96 dpi to the ones of the screen.
    private int Px(int pixels) => LogicalToDeviceUnits(pixels);

    private Padding Pad(int left, int top, int right, int bottom) => new(Px(left), Px(top), Px(right), Px(bottom));

    #endregion
}
