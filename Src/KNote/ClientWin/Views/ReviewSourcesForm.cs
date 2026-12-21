using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «Review sources…» (ReviewSourcesCtrl, stage 5, 5.2): a modal window built here and not in the Designer, with the notes the estimate of
// an extraction found: a box per note (checked, it is read), its number, topic, folder, concept and why it was found (and why it is not
// read). Below, how many will be read. Double click opens the note. «Accept» gives the choice to the section; «Cancel» leaves it as it was.
public class ReviewSourcesForm : KntForm, IViewReviewSources
{
    #region Private fields

    private readonly ReviewSourcesCtrl _ctrl;
    private readonly ListView _list;
    private readonly Label _count;
    private bool _filling;

    #endregion

    #region Constructor

    public ReviewSourcesForm(ReviewSourcesCtrl ctrl)
    {
        _ctrl = ctrl;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 520);
        MinimumSize = new Size(560, 320);
        ShowInTaskbar = false;
        MinimizeBox = false;
        Text = ctrl.ControllerName;

        _list = new ListView { Dock = DockStyle.Fill, View = View.Details, HideSelection = false, MultiSelect = false, ShowItemToolTips = true };
        _list.Columns.Add("#", LogicalToDeviceUnits(60), HorizontalAlignment.Right);
        _list.Columns.Add(WinTexts.DeletedNotes_Topic, LogicalToDeviceUnits(240));
        _list.Columns.Add(WinTexts.DeletedNotes_Folder, LogicalToDeviceUnits(120));
        _list.Columns.Add(WinTexts.ReviewSources_Concept, LogicalToDeviceUnits(140));
        _list.Columns.Add(WinTexts.ReviewSources_Why, LogicalToDeviceUnits(320));
        // It sets the boxes (and the full row): without checkBoxes, it would take them away.
        ListViewStyle.ApplyStandard(_list, checkBoxes: true);
        _list.ItemChecked += list_ItemChecked;
        _list.DoubleClick += list_DoubleClick;

        var footer = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 3, Padding = new Padding(6) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _count = new Label { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Right };
        var accept = FooterButtons.Create(WinTexts.ReviewSources_Accept);
        accept.Click += (s, e) =>
        {
            _ctrl.Accept();
            DialogResult = DialogResult.OK;
            Close();
        };
        var cancel = FooterButtons.Create(WinTexts.LongDocumentSummaryForm_ButtonCancelRun);
        cancel.DialogResult = DialogResult.Cancel;
        footer.Controls.Add(_count, 0, 0);
        footer.Controls.Add(accept, 1, 0);
        footer.Controls.Add(cancel, 2, 0);
        CancelButton = cancel;

        Controls.Add(_list);
        Controls.Add(footer);
        ResumeLayout(true);
    }

    #endregion

    #region IViewReviewSources implementation

    public override void RefreshView()
    {
        _filling = true;
        try
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var source in _ctrl.Sources)
            {
                var reason = _ctrl.ReasonText(source);
                var item = new ListViewItem(source.NoteNumber.ToString()) { Tag = source, Checked = _ctrl.IsChecked(source), ToolTipText = reason };
                item.SubItems.Add(source.Topic ?? "");
                item.SubItems.Add(source.FolderName ?? "");
                item.SubItems.Add(source.Concept ?? "");
                item.SubItems.Add(reason);
                if (source.Decision == EnumSelectionDecision.Out || !source.Included)
                    item.ForeColor = SystemColors.GrayText;
                _list.Items.Add(item);
            }
            _list.EndUpdate();
        }
        finally
        {
            _filling = false;
        }
        _count.Text = _ctrl.CountText;
    }

    #endregion

    #region Form event handlers

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        // Columns set in logical units: at the scale of the window.
        foreach (ColumnHeader column in _list.Columns)
            column.Width = LogicalToDeviceUnits(column.Width);
        RefreshView();
    }

    protected override void OnUserClosing(FormClosingEventArgs e) => _ctrl.Finalize();

    private void list_ItemChecked(object sender, ItemCheckedEventArgs e)
    {
        if (_filling || e.Item.Tag is not ExtractionSourceDto source)
            return;
        _ctrl.SetChecked(source.NoteId, e.Item.Checked);
        _count.Text = _ctrl.CountText;
    }

    private async void list_DoubleClick(object sender, EventArgs e)
    {
        if (_list.SelectedItems.Count > 0 && _list.SelectedItems[0].Tag is ExtractionSourceDto source)
            await _ctrl.OpenNoteAsync(source.NoteId);
    }

    #endregion
}
