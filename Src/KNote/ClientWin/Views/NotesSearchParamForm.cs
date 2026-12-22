using KNote.ClientWin.Utils;
using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KntIcons;
using KNote.ClientWin.Resources;
using KNote.Model.Resources;

namespace KNote.ClientWin.Views;

public partial class NotesSearchParamForm : KntForm, IViewEmbeddable
{
    #region Private fields

    private readonly NotesSearchParamCtrl _ctrl;

    // How to search, under its link: a drop-down that closes with a click elsewhere (as the help of the web search box).
    private ToolStripDropDown _searchHelp;
    private Label _searchHelpText;

    #endregion

    #region Constructor

    public NotesSearchParamForm(NotesSearchParamCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();

        _ctrl = ctrl;

        buttonSearch.SetKntIcon(KntIcon.Search);
        // Shared with the web search box (KntTexts), as the search they explain.
        linkHowToSearch.Text = KntTexts.SearchHelp_HowToSearch;
        UpdatePlaceholder();
        TextsLayout.Fit(panelForm);
        comboRepositories.SelectedIndexChanged += async (s, e) => await RefreshSearchModeAsync();
        Disposed += (s, e) => _searchHelp?.Dispose();
    }

    #endregion

    #region IViewEmbeddable implementation

    public Control PanelView()
    {
        return panelForm;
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
        CleanView();
        buttonSearch_Click(this, e);
    }

    private void buttonSearch_Click(object sender, EventArgs e)
    {
        var search = new SelectedNotesInServiceRef
        {
            ServiceRef = (ServiceRef)comboRepositories.SelectedItem,
            NotesSearch = new NotesSearchDto
            {
                TextSearch = textTextSearch.Text,
                SearchInDescription = checkSearchInDescription.Checked,
                SearchInNoteTasks = checkSearchInNoteTasks.Checked,
                SearchInResources = checkSearchInResources.Checked,
                Mode = radioSearchMeaning.Visible && radioSearchMeaning.Checked ? EnumNotesSearchMode.Meaning : EnumNotesSearchMode.Words,
                // KNote Atlas 4.6b: by meaning, the notes, or the photos or the documents.
                ResourceKind = radioSearchMeaning.Visible && radioSearchMeaning.Checked && comboResourceKind.SelectedItem is EnumResourceKind kind
                    ? kind : EnumResourceKind.All
            }
        };

        _ctrl.NotifySearchApplied(search);
    }

    // The options of the search by words do not apply to the search by meaning (it reads the whole note).
    private void radioSearchMode_CheckedChanged(object sender, EventArgs e)
    {
        checkSearchInDescription.Enabled = radioSearchWords.Checked;
        checkSearchInNoteTasks.Enabled = radioSearchWords.Checked;
        checkSearchInResources.Enabled = radioSearchWords.Checked;
        comboResourceKind.Enabled = radioSearchMeaning.Checked;
        UpdatePlaceholder();
    }

    private void linkHowToSearch_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) => ShowSearchHelp();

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

        comboResourceKind.FormattingEnabled = true;
        comboResourceKind.Format += (s, e) => { if (e.ListItem is EnumResourceKind kind) e.Value = KntConst.ResourceKind[kind]; };
        comboResourceKind.Items.Clear();
        foreach (var kind in Enum.GetValues<EnumResourceKind>())
            comboResourceKind.Items.Add(kind);
        comboResourceKind.SelectedIndex = 0;
        comboResourceKind.Enabled = radioSearchMeaning.Checked;
    }

    // «Search by» (words or meaning) only where the repository chosen can search by meaning.
    private async Task RefreshSearchModeAsync()
    {
        var serviceRef = comboRepositories.SelectedItem as ServiceRef;
        var canSearchByMeaning = await _ctrl.Store.CanSearchByMeaningAsync(serviceRef);
        if (IsDisposed || comboRepositories.SelectedItem != serviceRef)
            return; // another repository chosen meanwhile

        labelSearchMode.Visible = canSearchByMeaning;
        radioSearchWords.Visible = canSearchByMeaning;
        radioSearchMeaning.Visible = canSearchByMeaning;
        labelResourceKind.Visible = comboResourceKind.Visible = canSearchByMeaning;
        if (!canSearchByMeaning)
            radioSearchWords.Checked = true;
        UpdatePlaceholder();
    }

    // What to write, by the mode chosen.
    private void UpdatePlaceholder() =>
        textTextSearch.PlaceholderText = radioSearchMeaning.Visible && radioSearchMeaning.Checked
            ? KntTexts.SearchHelp_MeaningPlaceholder
            : KntTexts.SearchHelp_WordsPlaceholder;

    // How the search by words is done in the repositories (ExtractNoteNumberSearch, ExtractListTokensSearch), and the search by
    // meaning only where the repository chosen has it.
    private void ShowSearchHelp()
    {
        if (_searchHelp == null)
        {
            _searchHelpText = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(LogicalToDeviceUnits(420), 0),
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.WindowText
            };
            _searchHelp = new ToolStripDropDown { Padding = new Padding(LogicalToDeviceUnits(8)), BackColor = SystemColors.Window };
            _searchHelp.Items.Add(new ToolStripControlHost(_searchHelpText) { Margin = Padding.Empty, Padding = Padding.Empty });
        }

        var lines = new List<string>
        {
            KntTexts.SearchHelp_Words, KntTexts.SearchHelp_Phrase, KntTexts.SearchHelp_Not, KntTexts.SearchHelp_Number, KntTexts.SearchHelp_Where
        };
        if (radioSearchMeaning.Visible)
            lines.Add(KntTexts.SearchHelp_Meaning);
        _searchHelpText.Text = string.Join(Environment.NewLine, lines.Select(l => "• " + l));
        _searchHelp.Show(linkHowToSearch, new Point(0, linkHowToSearch.Height));
    }

    private void CleanView()
    {
        textTextSearch.Text = "";
        checkSearchInDescription.Checked = true;
        checkSearchInNoteTasks.Checked = false;
        checkSearchInResources.Checked = false;
    }

    private void textTextSearch_KeyUp(object sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Enter:
                buttonSearch_Click(this, new EventArgs());
                break;
            case Keys.Escape:
                buttonClean_Click(this, new EventArgs());
                break;
        }
    }

    #endregion
}
