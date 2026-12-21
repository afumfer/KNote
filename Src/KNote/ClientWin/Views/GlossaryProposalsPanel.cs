using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «Proposed terms» of the AI personalization (AtlasForm, stage 5, 5.6b, K23): the terms that wait for a person, with «Accept», «Edit…»,
// «Dismiss» and «Open note» for the one selected, and what the last decision did. Built here; AtlasCtrl decides and reads again. Everyone
// sees it; the buttons that decide are off without the role.
internal class GlossaryProposalsPanel : UserControl
{
    private readonly AtlasCtrl _ctrl;
    private readonly Label _none;
    private readonly FlowLayoutPanel _buttons;
    private readonly Button _accept;
    private readonly Button _edit;
    private readonly Button _dismiss;
    private readonly Button _open;
    private readonly KntListView _list;
    private readonly Label _notice;
    private bool _filling;

    public GlossaryProposalsPanel(AtlasCtrl ctrl)
    {
        _ctrl = ctrl;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = Pad(5, 6, 5, 5) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < 5; row++)
            table.RowStyles.Add(row == 3 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        // Each one in its row: the hidden ones, without it, leave theirs to the next one.
        table.Controls.Add(Line(GlossaryProposalSectionRules.Help), 0, 0);
        _none = Line(GlossaryProposalSectionRules.None);
        table.Controls.Add(_none, 0, 1);

        _buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = Pad(0, 4, 0, 2) };
        _accept = AddButton(GlossaryProposalSectionRules.Accept, async () => await _ctrl.AcceptProposalAsync());
        _edit = AddButton(GlossaryProposalSectionRules.Edit, async () => await _ctrl.EditProposalAsync());
        _dismiss = AddButton(GlossaryProposalSectionRules.Dismiss, async () => await _ctrl.DismissProposalAsync());
        _open = AddButton(GlossaryProposalSectionRules.OpenNote, OpenNoteAsync);
        table.Controls.Add(_buttons, 0, 2);

        _list = new KntListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, FullRowSelect = true,
            ShowItemToolTips = true, Margin = Pad(3, 4, 3, 4) };
        ListViewStyle.ApplyStandard(_list);
        _list.Columns.Add(GlossaryProposalSectionRules.TermLabel, Px(140), HorizontalAlignment.Left);
        _list.Columns.Add(GlossaryProposalSectionRules.MeaningLabel, Px(260), HorizontalAlignment.Left);
        _list.Columns.Add(GlossaryProposalSectionRules.OthersLabel, Px(100), HorizontalAlignment.Left);
        _list.Columns.Add(WinTexts.Common_Origin, Px(180), HorizontalAlignment.Left);
        _list.Resize += (s, e) => ListViewColumnResizer.FitToContent(_list, 1);
        // The first time the tab is shown the list has no vertical scroll bar yet when it is resized: fitted again once it has.
        _list.VisibleChanged += (s, e) => { if (_list.Visible && _list.IsHandleCreated) _list.BeginInvoke(() => ListViewColumnResizer.FitToContent(_list, 1)); };
        _list.SelectedIndexChanged += (s, e) =>
        {
            if (_filling)
                return;
            _ctrl.ProposalSelected = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as GlossaryProposalDto : null;
            ShowState();
        };
        _list.DoubleClick += async (s, e) => await RunAsync(_ctrl.EditProposalAsync);
        table.Controls.Add(_list, 0, 3);
        _notice = Line("");
        table.Controls.Add(_notice, 0, 4);

        Controls.Add(table);
    }

    /// <summary>The list as the controller has it, filled only if it changed (a refresh must not lose the scroll).</summary>
    public void ShowProposals()
    {
        _filling = true;
        try
        {
            var changed = !_list.Items.Cast<ListViewItem>().Select(i => i.Tag).SequenceEqual(_ctrl.Proposals);
            if (changed)
            {
                _list.BeginUpdate();
                _list.Items.Clear();
                foreach (var proposal in _ctrl.Proposals)
                {
                    var row = new ListViewItem(proposal.Term) { Tag = proposal, ToolTipText = GlossaryProposalSectionRules.What(proposal) };
                    row.SubItems.Add(GlossaryProposalSectionRules.What(proposal));
                    row.SubItems.Add(GlossaryProposalSectionRules.Others(proposal));
                    row.SubItems.Add(GlossaryProposalSectionRules.From(proposal));
                    _list.Items.Add(row);
                }
                _list.EndUpdate();
                ListViewColumnResizer.FitToContent(_list, 1);
            }
            foreach (ListViewItem row in _list.Items)
            {
                row.Selected = row.Tag == _ctrl.ProposalSelected;
                if (row.Selected && changed)
                {
                    row.Focused = true;
                    row.EnsureVisible();
                }
            }
        }
        finally
        {
            _filling = false;
        }
        ShowState();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // As wide as their texts, with the font of the window.
        FooterButtons.FitTexts(_buttons);
    }

    private void ShowState()
    {
        var any = _ctrl.Proposals.Count > 0;
        _none.Visible = !any && !_ctrl.IsReading;
        _buttons.Visible = _list.Visible = any;
        _accept.Enabled = _edit.Enabled = _dismiss.Enabled = _ctrl.CanDecideProposal;
        _open.Enabled = _ctrl.ProposalSelected != null;
        _notice.Text = _ctrl.ProposalNotice;
    }

    // Its note or, with several, a menu with them and the card.
    private async Task OpenNoteAsync()
    {
        var notes = GlossaryProposalSectionRules.Samples(_ctrl.ProposalSelected);
        if (notes.Count == 1)
            await _ctrl.OpenInEditorAsync(notes[0].NoteId);
        if (notes.Count < 2)
            return;
        var menu = new KntContextMenuStrip();
        // «&» of a topic as it is, not as the key of the menu.
        foreach (var note in notes)
            menu.Items.Add(GlossaryProposalSectionRules.Sample(note).Replace("&", "&&"), null, async (s, e) => await RunAsync(() => _ctrl.OpenInEditorAsync(note.NoteId)));
        // The menu freed once its click ran (the click comes after Closed).
        menu.Closed += (s, e) => _open.BeginInvoke(menu.Dispose);
        menu.Show(_open, new Point(0, _open.Height));
    }

    private Button AddButton(string text, Func<Task> click)
    {
        var button = FooterButtons.Create(text);
        button.Size = LogicalToDeviceUnits(button.Size);
        button.Margin = Pad(3, 3, 3, 3);
        button.Click += async (s, e) => await RunAsync(click);
        _buttons.Controls.Add(button);
        return button;
    }

    private static async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            KntMessageBox.Show(ex.Message, "KNote", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Label Line(string text) =>
        new() { Text = text, AutoSize = true, UseMnemonic = false, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Pad(3, 4, 3, 4) };

    // Pixels at 96 dpi to the ones of the screen.
    private int Px(int pixels) => LogicalToDeviceUnits(pixels);

    private Padding Pad(int left, int top, int right, int bottom) => new(Px(left), Px(top), Px(right), Px(bottom));
}
