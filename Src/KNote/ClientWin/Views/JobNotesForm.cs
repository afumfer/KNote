using KNote.ClientWin.Utils;
using KNote.Model.Core;
using KNote.Model.Jobs;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «Open note ...» of a row of a background job with several notes (JobNotesOpener, T48): a short modal list, built here and not in the
// Designer, with the notes it touched that still exist («#123 Its topic»); «Open note» (also a double click or Enter) gives the chosen one.
public class JobNotesForm : KntForm
{
    private readonly ListView _list;
    private readonly List<JobNoteDto> _notes;

    private JobNotesForm(List<JobNoteDto> notes, string title)
    {
        _notes = notes;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, 320);
        MinimumSize = new Size(320, 220);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        Text = string.IsNullOrWhiteSpace(title) ? WinTexts.JobNotesOpener_OpenNote2 : string.Format(WinTexts.JobNotes_OpenNote, title);

        _list = new ListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.None };
        ListViewStyle.ApplyStandard(_list);
        _list.Columns.Add(WinTexts.AppInfoAlarms_Note, 400, HorizontalAlignment.Left);
        foreach (var note in notes)
            _list.Items.Add(new ListViewItem(JobLogRules.NoteText(note)) { Tag = note });
        if (_list.Items.Count > 0)
            _list.Items[0].Selected = true;
        _list.Resize += (s, e) => ListViewColumnResizer.Resize(_list, 0);
        _list.DoubleClick += (s, e) => Accept();

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var close = FooterButtons.Create(WinTexts.ReportPreviewForm_ButtonClose);
        close.DialogResult = DialogResult.Cancel;
        var open = FooterButtons.Create(WinTexts.JobNotesOpener_OpenNote2);
        open.Click += (s, e) => Accept();
        buttons.Controls.Add(close);
        buttons.Controls.Add(open);
        AcceptButton = open;
        CancelButton = close;

        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 8, 8, 0) };
        panel.Controls.Add(_list);
        Controls.Add(panel);
        Controls.Add(buttons);
        ResumeLayout(true);
    }

    /// <summary>The note chosen, or null.</summary>
    public JobNoteDto Chosen { get; private set; }

    /// <summary>Asks which note to open (modal over owner). Null if the window is closed without choosing.</summary>
    public static JobNoteDto Choose(IWin32Window owner, List<JobNoteDto> notes, string title)
    {
        if (notes == null || notes.Count == 0)
            return null;
        using var form = new JobNotesForm(notes, title);
        return form.ShowDialog(owner) == DialogResult.OK ? form.Chosen : null;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        ListViewColumnResizer.Resize(_list, 0);
    }

    private void Accept()
    {
        if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not JobNoteDto note)
            return;
        Chosen = note;
        DialogResult = DialogResult.OK;
        Close();
    }
}
