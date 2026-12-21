using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KntIcons;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

public partial class NotesFilterParamForm : KntForm, IViewEmbeddable
{
    #region Private fields

    // Sentinel item for "no note type" (NotesFilterDto.NoteTypeId is nullable): a real NoteTypeDto
    // so comboNoteType.DisplayMember="Name" works uniformly for every item.
    private static readonly NoteTypeDto NoNoteTypeItem = new() { NoteTypeId = Guid.Empty, Name = WinTexts.AttributeEditor_None };

    private readonly NotesFilterParamCtrl _ctrl;

    private Guid? _folderId;
    private readonly List<AtrFilterDto> _attributesFilter = new();

    // Primary/growing column for ListViewColumnResizer - "Value" is the more variable-length
    // column; "Attribute" (a name picked from a fixed selector) stays at its designer width.
    private const int PrimaryColumnIndex = 1;

    private ListViewColumnSorter _sorter;
    // «Talks about…» shown (as in the Designer). Not the controls' Visible: false while the form is not shown.
    private bool _meaningTextShown = true;
    // The panel is being filled from a filter, not by the user.
    private bool _fillingPanel;
    // The panel has changes that the filter chosen doesn't have saved.
    private bool _savedFilterChanged;

    private readonly ToolTip _toolTip = new();
    private readonly Panel _scrollPanel = new() { Name = "panelScroll", Dock = DockStyle.Fill, AutoScroll = true };
    // The second date is in a line of its own.
    private bool _datesInTwoLines;

    #endregion

    #region Constructor

    public NotesFilterParamForm(NotesFilterParamCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();
        FitTexts();

        buttonMoreFilter.AlignToTextBox(comboSavedFilters);
        buttonFolderClear.AlignToTextBox(textFolder);
        buttonFolderSelect.AlignToTextBox(textFolder);
        buttonModifiedFrom.AlignToTextBox(textModifiedFrom);
        buttonModifiedTo.AlignToTextBox(textModifiedTo);

        buttonAddAttribute.SetKntIcon(KntIcon.Add);
        buttonRemoveAttribute.SetKntIcon(KntIcon.Remove);

        _ctrl = ctrl;

        _sorter = ListViewSortHelper.Attach(listViewAttributes);
        listViewAttributes.Resize += (s, e) => ListViewColumnResizer.Resize(listViewAttributes, PrimaryColumnIndex);

        // Until the repository is known to search by meaning (RefreshMeaningTextAsync).
        SetMeaningTextVisible(false);

        ConfigureSavedFilters();

        // In a low window, the panel scrolls: the fields anchored to the bottom went up over the others. Inside another panel, which is
        // the one that scrolls: the controls anchored to the right of a panel that scrolls don't follow its width.
        Controls.Remove(panelForm);
        panelForm.Dock = DockStyle.None;
        panelForm.Location = Point.Empty;
        _scrollPanel.Controls.Add(panelForm);
        _scrollPanel.SizeChanged += (_, _) => FitPanel();
        Controls.Add(_scrollPanel);
        _scrollPanel.BringToFront();
        FitPanel();
    }

    #endregion

    #region IViewEmbeddable implementation

    public Control PanelView()
    {
        return _scrollPanel;
    }

    public override void RefreshView()
    {
        PersonalizeControls();
    }

    public override void ConfigureEmbededMode()
    {
        TopLevel = false;
        Dock = DockStyle.Fill;
        FormBorderStyle = FormBorderStyle.None;
        panelBottom.Visible = false;
    }

    public override void ConfigureWindowMode()
    {
        TopLevel = true;
        Dock = DockStyle.None;
        FormBorderStyle = FormBorderStyle.Sizable;
        panelBottom.Visible = true;
        StartPosition = FormStartPosition.CenterScreen;
    }

    #endregion

    #region Form events handlers

    protected override void OnUserClosing(FormClosingEventArgs e)
        => _ctrl.Finalize();

    private void buttonClean_Click(object sender, EventArgs e)
    {
        _ctrl.ChooseSavedFilter(null);
        FillPanel(CleanView);
    }

    private void buttonFilter_Click(object sender, EventArgs e)
    {
        if (!CheckDate(textModifiedFrom) || !CheckDate(textModifiedTo))
            return;

        var notesFilter = GetCriteria();
        if (!_meaningTextShown)
            notesFilter.MeaningText = null;

        var filter = new SelectedNotesInServiceRef
        {
            ServiceRef = comboRepositories.SelectedItem as ServiceRef,
            NotesFilter = notesFilter
        };

        _ctrl.NotifyFilterApplied(filter);
    }

    // The criteria of the panel. A text that is not a date counts as none (CheckDate tells it before using them).
    private NotesFilterDto GetCriteria()
    {
        var selectedNoteType = comboNoteType.SelectedItem as NoteTypeDto;

        return new NotesFilterDto
        {
            Topic = string.IsNullOrWhiteSpace(textTopic.Text) ? null : textTopic.Text,
            Description = string.IsNullOrWhiteSpace(textDescription.Text) ? null : textDescription.Text,
            // KNote Atlas 4.6a: its text also in the note's tasks and resources.
            SearchInNoteTasks = checkDescriptionInTasks.Checked,
            SearchInResources = checkDescriptionInResources.Checked,
            Tags = string.IsNullOrWhiteSpace(textTags.Text) ? null : textTags.Text,
            NoteTypeId = selectedNoteType == null || selectedNoteType.NoteTypeId == Guid.Empty ? null : selectedNoteType.NoteTypeId,
            FolderId = _folderId,
            IncludeChildFolders = _folderId != null && checkIncludeChildFolders.Checked,
            AttributesFilter = new List<AtrFilterDto>(_attributesFilter),
            ModifiedFrom = _ctrl.Store.KntTextUtils.TextToDateTime(textModifiedFrom.Text),
            ModifiedTo = _ctrl.Store.KntTextUtils.TextToDateTime(textModifiedTo.Text),
            // Not shown (the repository can't search by meaning now), the one of the filter chosen: it is not lost when saving it.
            MeaningText = !_meaningTextShown ? _ctrl.SavedFilter?.Filter.MeaningText
                : string.IsNullOrWhiteSpace(textMeaningText.Text) ? null : textMeaningText.Text.Trim()
        };
    }

    private async void comboRepositories_SelectedIndexChanged(object sender, EventArgs e)
    {
        var serviceRef = comboRepositories.SelectedItem as ServiceRef;

        // The filters are of each repository.
        await _ctrl.LoadSavedFiltersAsync(null);
        ShowSavedFilters();

        await _ctrl.LoadNoteTypes(serviceRef?.Service);
        await _ctrl.LoadKAttributes(serviceRef?.Service);

        PopulateNoteTypes();

        ClearFolderSelection();
        _attributesFilter.Clear();
        listViewAttributes.Items.Clear();

        await RefreshMeaningTextAsync(serviceRef);
        // Not shown, they are read when it is (PanelForm_VisibleChanged).
        if (panelForm.Visible)
            await LoadSavedFiltersAsync();
    }

    private void buttonFolderSelect_Click(object sender, EventArgs e)
    {
        var serviceRef = comboRepositories.SelectedItem as ServiceRef;
        if (serviceRef == null)
            return;

        var folderSelector = new FoldersSelectorCtrl(_ctrl.Store);
        folderSelector.ServicesRef = new List<ServiceRef> { serviceRef };
        var res = folderSelector.RunModal();
        if (res.Entity == EControllerResult.Executed && folderSelector.SelectedEntity?.FolderInfo != null)
        {
            _folderId = folderSelector.SelectedEntity.FolderInfo.FolderId;
            textFolder.Text = folderSelector.SelectedEntity.FolderInfo.Name;
            checkIncludeChildFolders.Enabled = true;
            RefreshSavedFiltersState();
        }
    }

    private void buttonFolderClear_Click(object sender, EventArgs e)
    {
        ClearFolderSelection();
        RefreshSavedFiltersState();
    }

    private void buttonAddAttribute_Click(object sender, EventArgs e)
    {
        using var dlg = new NoteAttributeFilterSelectorForm(_ctrl.KAttributes, listValues: _ctrl.GetListValuesAsync);
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Result != null)
        {
            _attributesFilter.Add(dlg.Result);
            AddAttributeRow(dlg.Result);
            RefreshSavedFiltersState();
        }
    }

    private void buttonRemoveAttribute_Click(object sender, EventArgs e)
    {
        if (listViewAttributes.SelectedItems.Count == 0)
            return;

        var item = listViewAttributes.SelectedItems[0];
        if (item.Tag is AtrFilterDto atr)
            _attributesFilter.Remove(atr);

        listViewAttributes.Items.Remove(item);
        ListViewSelectionHelper.SelectFirst(listViewAttributes, _sorter);
        RefreshSavedFiltersState();
    }

    private void buttonAccept_Click(object sender, EventArgs e)
    {
        _ctrl.Finalize();
    }

    private void buttonCancel_Click(object sender, EventArgs e)
    {
        _ctrl.Finalize();
    }

    #endregion

    #region Private methods

    private void PersonalizeControls()
    {
        comboRepositories.Items.Clear();
        foreach (var serviceRef in _ctrl.Store.GetAllServiceRef())
            comboRepositories.Items.Add(serviceRef);
        comboRepositories.ValueMember = "IdServiceRef";
        comboRepositories.DisplayMember = "Name";
        comboRepositories.SelectedIndex = comboRepositories.Items.Count > 0 ? 0 : -1;

        ListViewColumnResizer.Resize(listViewAttributes, PrimaryColumnIndex);
    }

    private void PopulateNoteTypes()
    {
        comboNoteType.DisplayMember = "Name";
        comboNoteType.Items.Clear();
        comboNoteType.Items.Add(NoNoteTypeItem);
        foreach (var noteType in _ctrl.NoteTypes)
            comboNoteType.Items.Add(noteType);
        comboNoteType.SelectedIndex = 0;
    }

    private void AddAttributeRow(AtrFilterDto atr)
    {
        // AtrFilterDto is a transient filter criterion, not a persisted entity with its own id, so a
        // synthetic key is generated here purely so ListViewSelectionHelper can select this row back.
        var item = new ListViewItem(atr.AtrName) { Name = Guid.NewGuid().ToString(), Tag = atr };
        item.SubItems.Add(atr.Value);
        listViewAttributes.Items.Add(item);
        ListViewSelectionHelper.SelectByKey(listViewAttributes, item.Name, _sorter);
    }

    // «Talks about…» (KNote Atlas: by meaning among the notes of the other criteria) only where the repository chosen can
    // search by meaning. Hidden, the attributes list takes its room.
    private async Task RefreshMeaningTextAsync(ServiceRef serviceRef)
    {
        var canSearchByMeaning = await _ctrl.Store.CanSearchByMeaningAsync(serviceRef);
        if (IsDisposed || comboRepositories.SelectedItem != serviceRef)
            return; // another repository chosen meanwhile
        SetMeaningTextVisible(canSearchByMeaning);
    }

    private void SetMeaningTextVisible(bool visible)
    {
        if (_meaningTextShown == visible)
            return;
        // From where the field is (anchored to the bottom, it moves with the form): above it, or down to its bottom.
        listViewAttributes.Height = (visible ? labelMeaningText.Top - LogicalToDeviceUnits(8) : textMeaningText.Bottom) - listViewAttributes.Top;
        labelMeaningText.Visible = visible;
        textMeaningText.Visible = visible;
        _meaningTextShown = visible;
    }

    private bool IsDateOrEmpty(TextBox text) =>
        string.IsNullOrWhiteSpace(text.Text) || _ctrl.Store.KntTextUtils.TextToDateTime(text.Text) != null;

    // Empty, no date; a text that is not a date is said, not ignored: the filter would give other notes.
    private bool CheckDate(TextBox text)
    {
        if (IsDateOrEmpty(text))
            return true;

        ShowInfo(string.Format(WinTexts.NotesFilterParam_IsNotADate, text.Text));
        text.Focus();
        return false;
    }

    private void buttonModifiedFrom_Click(object sender, EventArgs e) => textModifiedFrom.Text = SelectDate(textModifiedFrom.Text);

    private void buttonModifiedTo_Click(object sender, EventArgs e) => textModifiedTo.Text = SelectDate(textModifiedTo.Text);

    // The text stays as it was if the selector is canceled.
    private string SelectDate(string text)
    {
        using var selector = new DateSelectorForm { Date = _ctrl.Store.KntTextUtils.TextToDateTime(text) ?? DateTime.Today };
        return selector.ShowDialog() == DialogResult.OK ? selector.Date.ToShortDateString() : text;
    }

    private void CleanView()
    {
        textTopic.Text = "";
        textMeaningText.Text = "";
        textDescription.Text = "";
        checkDescriptionInTasks.Checked = false;
        checkDescriptionInResources.Checked = false;
        textTags.Text = "";
        textModifiedFrom.Text = "";
        textModifiedTo.Text = "";
        comboNoteType.SelectedIndex = comboNoteType.Items.Count > 0 ? 0 : -1;
        ClearFolderSelection();
        _attributesFilter.Clear();
        listViewAttributes.Items.Clear();
    }

    // Include-subfolders only makes sense once a folder is actually selected, so it's cleared and
    // disabled whenever the folder selection itself is cleared (repository change, "X", "Clean").
    private void ClearFolderSelection()
    {
        _folderId = null;
        textFolder.Text = "";
        checkIncludeChildFolders.Checked = false;
        checkIncludeChildFolders.Enabled = false;
    }

    // The whole width, without the scroll bar if it is needed. Not from ClientSize: it depends on the bars that the size set here shows.
    private void FitPanel()
    {
        FitDates();
        panelForm.Size = new Size(PanelWidth(), Math.Max(_scrollPanel.Height, MinPanelHeight()));
        // Its bars were decided with the size of before.
        _scrollPanel.PerformLayout();
    }

    private int PanelWidth()
    {
        var barWidth = _scrollPanel.Height < MinPanelHeight() ? SystemInformation.GetVerticalScrollBarWidthForDpi(_scrollPanel.DeviceDpi) : 0;
        return Math.Max(0, _scrollPanel.Width - barWidth);
    }

    // The two dates in one line or, in a narrow panel, the second one under the first: what is below goes down.
    private void FitDates()
    {
        PlaceDates(inTwoLines: false);
        var right = buttonModifiedTo.Right + LogicalToDeviceUnits(4);
        if (right > PanelWidth())
            PlaceDates(inTwoLines: true);
    }

    private void PlaceDates(bool inTwoLines)
    {
        if (_datesInTwoLines == inTwoLines)
            return;
        _datesInTwoLines = inTwoLines;

        var line = (textModifiedFrom.Height + LogicalToDeviceUnits(5)) * (inTwoLines ? 1 : -1);
        textModifiedTo.Location = new Point(inTwoLines ? textModifiedFrom.Left : buttonModifiedFrom.Right + LogicalToDeviceUnits(12), textModifiedTo.Top + line);
        buttonModifiedTo.Left = textModifiedTo.Right + (buttonModifiedFrom.Left - textModifiedFrom.Right);
        foreach (var control in new Control[] { labelAttributes, buttonAddAttribute, buttonRemoveAttribute })
            control.Top += line;
        listViewAttributes.SetBounds(listViewAttributes.Left, listViewAttributes.Top + line, listViewAttributes.Width, listViewAttributes.Height - line);
    }

    // Down to the attributes, with room for a few, and «Talks about…».
    private int MinPanelHeight() => listViewAttributes.Top + LogicalToDeviceUnits(60 + 8) + (textMeaningText.Bottom - labelMeaningText.Top) + LogicalToDeviceUnits(12);

    #endregion

    #region Widths of the texts

    // The texts of some languages are longer than the ones of the designer: what they would cover makes room for them.
    private void FitTexts()
    {
        TextsLayout.FitButtons(buttonClean, buttonFilter);
        labelModified.CenterOnField(textModifiedFrom);

        var covered = labelModified.Left + labelModified.PreferredWidth - textModifiedFrom.Left;
        if (covered > 0)
        {
            textModifiedFrom.Left += covered;
            textModifiedFrom.Width -= covered;
            // Both the same, also in two lines (FitDates).
            textModifiedTo.Width = textModifiedFrom.Width;
            buttonModifiedTo.Left -= covered;
        }

        // The two boxes, in two lines if they don't fit in one: everything below goes down.
        if (checkDescriptionInTasks.Left + checkDescriptionInTasks.PreferredSize.Width <= checkDescriptionInResources.Left)
            return;
        var below = panelForm.Controls.Cast<Control>().Where(c => c.Top > checkDescriptionInTasks.Bottom && c.Anchor.HasFlag(AnchorStyles.Top)).ToList();
        var line = checkDescriptionInTasks.PreferredSize.Height + LogicalToDeviceUnits(2);
        checkDescriptionInResources.Location = new Point(checkDescriptionInTasks.Left, checkDescriptionInTasks.Top + line);
        foreach (var control in below)
            control.Top += line;
        listViewAttributes.Height -= line;
    }

    #endregion

    #region Saved filters

    // One of the list: its name, with a mark while the panel has changes not saved.
    private sealed record SavedFilterItem(SavedNotesFilterDto Filter, bool Changed)
    {
        public override string ToString() => SavedNotesFilterRules.ListName(Filter.Name, Changed);
    }

    private void ConfigureSavedFilters()
    {
        buttonMoreFilter.AccessibleName = WinTexts.NotesFilterParam_SavedFiltersMenu;
        _toolTip.SetToolTip(comboSavedFilters, SavedNotesFilterRules.ListHelp);
        _toolTip.SetToolTip(buttonMoreFilter, WinTexts.NotesFilterParam_SavedFiltersMenu);
        Disposed += (_, _) => _toolTip.Dispose();

        // The wheel over the list closed would choose (and apply) one filter after another.
        comboSavedFilters.MouseWheel += (_, e) =>
        {
            if (!comboSavedFilters.DroppedDown && e is HandledMouseEventArgs handled)
                handled.Handled = true;
        };

        foreach (var text in new[] { textTopic, textDescription, textTags, textModifiedFrom, textModifiedTo, textMeaningText })
            text.TextChanged += (_, _) => RefreshSavedFiltersState();
        foreach (var check in new[] { checkDescriptionInTasks, checkDescriptionInResources, checkIncludeChildFolders })
            check.CheckedChanged += (_, _) => RefreshSavedFiltersState();
        comboNoteType.SelectedIndexChanged += (_, _) => RefreshSavedFiltersState();

        panelForm.VisibleChanged += PanelForm_VisibleChanged;
        ShowSavedFilters();
    }

    // Read each time the panel is shown: the user may have saved others in the web app.
    private async void PanelForm_VisibleChanged(object sender, EventArgs e)
    {
        if (panelForm.Visible)
            await LoadSavedFiltersAsync();
    }

    private async Task LoadSavedFiltersAsync()
    {
        await _ctrl.LoadSavedFiltersAsync((comboRepositories.SelectedItem as ServiceRef)?.Service);
        if (!IsDisposed)
            ShowSavedFilters();
    }

    private void ShowSavedFilters()
    {
        comboSavedFilters.BeginUpdate();
        comboSavedFilters.Items.Clear();
        foreach (var filter in _ctrl.SavedFilters)
            comboSavedFilters.Items.Add(new SavedFilterItem(filter, false));
        comboSavedFilters.Enabled = comboSavedFilters.Items.Count > 0;
        if (!comboSavedFilters.Enabled)
            comboSavedFilters.Items.Add(SavedNotesFilterRules.NoFilters);
        comboSavedFilters.EndUpdate();
        RefreshSavedFiltersState();
    }

    // The filter chosen in the list, with its mark if it has changes.
    private void RefreshSavedFiltersState()
    {
        if (_fillingPanel)
            return;

        var chosen = _ctrl.SavedFilter;
        var changed = chosen != null && (!IsDateOrEmpty(textModifiedFrom) || !IsDateOrEmpty(textModifiedTo)
            || SavedNotesFilterRules.IsChanged(chosen, GetCriteria()));

        if (comboSavedFilters.Enabled)
        {
            var index = -1;
            for (var i = 0; i < comboSavedFilters.Items.Count; i++)
            {
                var item = (SavedFilterItem)comboSavedFilters.Items[i];
                var isChosen = item.Filter.NoteId == chosen?.NoteId;
                if (isChosen)
                    index = i;
                if (item.Changed != (isChosen && changed))
                    comboSavedFilters.Items[i] = item with { Changed = isChosen && changed };
            }
            comboSavedFilters.SelectedIndex = index;
        }
        else
            comboSavedFilters.SelectedIndex = 0;

        _savedFilterChanged = changed;
    }

    // Once the list is closed: applying it, or a notice, opens a window.
    private void comboSavedFilters_SelectionChangeCommitted(object sender, EventArgs e)
    {
        if (comboSavedFilters.SelectedItem is SavedFilterItem item)
            comboSavedFilters.BeginInvoke(() => ChooseSavedFilter(item.Filter));
    }

    private void ChooseSavedFilter(SavedNotesFilterDto saved)
    {
        _ctrl.ChooseSavedFilter(saved);
        FillPanel(() => ShowCriteria(saved));

        // It would give more notes than it should: the user decides.
        if (SavedNotesFilterRules.MissingNotice(saved) is { } missing)
        {
            ShowInfo(missing);
            return;
        }
        if (saved.Filter.HasMeaningText && !_meaningTextShown)
            ShowInfo(SavedNotesFilterRules.MeaningNotice(saved.Name));
        buttonFilter_Click(this, EventArgs.Empty);
    }

    private void FillPanel(Action fill)
    {
        _fillingPanel = true;
        try
        {
            fill();
        }
        finally
        {
            _fillingPanel = false;
        }
        RefreshSavedFiltersState();
    }

    private void ShowCriteria(SavedNotesFilterDto saved)
    {
        CleanView();

        var filter = saved.Filter;
        textTopic.Text = filter.Topic;
        textDescription.Text = filter.Description;
        checkDescriptionInTasks.Checked = filter.SearchInNoteTasks;
        checkDescriptionInResources.Checked = filter.SearchInResources;
        textTags.Text = filter.Tags;
        textModifiedFrom.Text = filter.ModifiedFrom?.ToShortDateString();
        textModifiedTo.Text = filter.ModifiedTo?.ToShortDateString();
        if (_meaningTextShown)
            textMeaningText.Text = filter.MeaningText;

        var noteType = comboNoteType.Items.OfType<NoteTypeDto>().FirstOrDefault(t => t.NoteTypeId == filter.NoteTypeId);
        if (noteType == null && filter.NoteTypeId != null)
        {
            // Created after the panel read them.
            noteType = new NoteTypeDto { NoteTypeId = filter.NoteTypeId.Value, Name = saved.NoteTypeName };
            comboNoteType.Items.Add(noteType);
        }
        if (noteType != null)
            comboNoteType.SelectedItem = noteType;

        if (filter.FolderId != null)
        {
            _folderId = filter.FolderId;
            textFolder.Text = saved.FolderName;
            checkIncludeChildFolders.Enabled = true;
            checkIncludeChildFolders.Checked = filter.IncludeChildFolders;
        }

        foreach (var attribute in SavedNotesFilterRules.Criteria(filter).AttributesFilter)
        {
            _attributesFilter.Add(attribute);
            AddAttributeRow(attribute);
        }
    }

    private async Task SaveSavedFilterAsync()
    {
        if (CheckDate(textModifiedFrom) && CheckDate(textModifiedTo) && await _ctrl.CanSaveFiltersAsync())
            await ChangeSavedFiltersAsync(() => _ctrl.SaveFilterAsync(GetCriteria()));
    }

    private async Task SaveAsNewFilterAsync()
    {
        if (!CheckDate(textModifiedFrom) || !CheckDate(textModifiedTo) || !await _ctrl.CanSaveFiltersAsync())
            return;
        using var form = new SavedFilterNameForm(SavedNotesFilterRules.NewTitle, "", _ctrl.NewFilterNameError);
        if (form.ShowDialog(this) == DialogResult.OK)
            await ChangeSavedFiltersAsync(() => _ctrl.SaveAsNewFilterAsync(form.FilterName, GetCriteria()));
    }

    private void buttonMoreFilter_Click(object sender, EventArgs e)
    {
        var menu = SavedFiltersMenu();
        // The menu freed once its click ran (the click comes after Closed).
        menu.Closed += (_, _) => buttonMoreFilter.BeginInvoke(menu.Dispose);
        menu.Show(buttonMoreFilter, new Point(0, buttonMoreFilter.Height));
    }

    // Always the four options: the ones that need a filter chosen, or changes to save, are disabled without them.
    private KntContextMenuStrip SavedFiltersMenu()
    {
        var menu = new KntContextMenuStrip();
        void Add(string text, string help, KntIcon icon, bool enabled, Func<Task> action)
        {
            var item = menu.Items.Add(text, null, async (_, _) => await action());
            item.SetKntIcon(icon);
            item.ToolTipText = help;
            item.Enabled = enabled;
        }

        var isChosen = _ctrl.SavedFilter != null;
        Add(SavedNotesFilterRules.Save, SavedNotesFilterRules.SaveHelp, KntIcon.Save, _savedFilterChanged, SaveSavedFilterAsync);
        Add(SavedNotesFilterRules.SaveAsNew, SavedNotesFilterRules.SaveAsNewHelp, KntIcon.Add, true, SaveAsNewFilterAsync);
        menu.Items.Add(new ToolStripSeparator());
        Add(SavedNotesFilterRules.Rename, null, KntIcon.Edit, isChosen, RenameSavedFilterAsync);
        Add(SavedNotesFilterRules.Delete, null, KntIcon.Delete, isChosen, DeleteSavedFilterAsync);
        return menu;
    }

    private async Task RenameSavedFilterAsync()
    {
        if (_ctrl.SavedFilter == null || !await _ctrl.CanSaveFiltersAsync())
            return;
        using var form = new SavedFilterNameForm(SavedNotesFilterRules.RenameTitle, _ctrl.SavedFilter.Name, _ctrl.RenameFilterNameError);
        if (form.ShowDialog(this) == DialogResult.OK)
            await ChangeSavedFiltersAsync(() => _ctrl.RenameFilterAsync(form.FilterName));
    }

    private async Task DeleteSavedFilterAsync()
    {
        if (_ctrl.SavedFilter == null || !await _ctrl.CanSaveFiltersAsync())
            return;
        if (ShowInfo(SavedNotesFilterRules.DeleteQuestion(_ctrl.SavedFilter.Name), KntConst.AppName, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) == DialogResult.Yes)
            await ChangeSavedFiltersAsync(_ctrl.DeleteFilterAsync);
    }

    // One at a time: the menu waits disabled.
    private async Task ChangeSavedFiltersAsync(Func<Task> change)
    {
        buttonMoreFilter.Enabled = false;
        try
        {
            await change();
        }
        catch (Exception ex)
        {
            ShowInfo(ex.Message);
        }
        finally
        {
            buttonMoreFilter.Enabled = true;
            ShowSavedFilters();
        }
    }

    #endregion
}
