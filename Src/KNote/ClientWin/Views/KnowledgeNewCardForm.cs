using KNote.ClientWin.Core;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «New card…» of the section «Knowledge base» (RepositoryKnowledgeForm.AskNewCard, stage 5, 5.4a, K1, K8), built here: the name, the
// classes of the profile (checked) and others written by hand, and the notes to start from by their numbers. Also «Accept…» of a candidate
// (AskAcceptCandidate, 5.5b): with its name, and a line with the notes it starts from instead of their box. The
// cards it looks like are said while the name is written (5.5c). It only gives what was written (Input); RepositoryKnowledgeCtrl checks it and asks again with it if it is not right. Sizes at 96 dpi, scaled with the form
// (AutoScaleMode.Font, as JobSettingsForm).
internal class KnowledgeNewCardForm : KntForm
{
    private readonly TextBox _name;
    private readonly CheckedListBox _classes;
    private readonly TextBox _otherClasses;
    private readonly TextBox _startNotes;

    public KnowledgeNewCardForm(IReadOnlyList<string> profileClasses, IReadOnlyList<KnowledgeCardInfoDto> cards, KnowledgeNewCardInput previous,
        KnowledgeCandidateDto candidate = null)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, profileClasses.Count > 0 ? 470 : 340);
        MinimumSize = new Size(420, 280);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        Text = candidate != null ? KnowledgeCandidateSectionRules.AcceptTitle : KnowledgeSectionRules.NewCardText.TrimEnd('…');

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 4), AutoScroll = true };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _name = new TextBox { Dock = DockStyle.Top, MaxLength = KnowledgeRules.MaxNameLength, Text = previous?.Name ?? candidate?.Name ?? "" };
        Add(table, WinTexts.AttributeEditor_Name, _name, WinTexts.KnowledgeNewCard_TheSubjectOfTheCardA);
        table.Controls.Add(KnowledgeSimilarCardLabel.Create(_name, candidate?.NoteIds, cards));
        _classes = new CheckedListBox { Dock = DockStyle.Top, Height = 110, CheckOnClick = true, IntegralHeight = false };
        foreach (var name in profileClasses)
            _classes.Items.Add(name, previous?.CheckedClasses?.Any(c => KnowledgeClasses.Same(c, name)) == true);
        if (profileClasses.Count > 0)
            Add(table, WinTexts.KnowledgeNewCard_Classes, _classes, WinTexts.KnowledgeNewCard_TheClassesOfTheProfileOf);
        _otherClasses = new TextBox { Dock = DockStyle.Top, Text = previous?.OtherClasses ?? "" };
        Add(table, WinTexts.KnowledgeNewCard_OtherClasses, _otherClasses, WinTexts.KnowledgeNewCard_SeparatedByCommas);
        _startNotes = new TextBox { Dock = DockStyle.Top, Text = previous?.StartNotes ?? "" };
        if (candidate == null)
            Add(table, WinTexts.KnowledgeNewCard_NotesToStartFrom, _startNotes, WinTexts.KnowledgeNewCard_OptionalTheNotesItStartsFrom);
        else
            table.Controls.Add(new Label { Text = KnowledgeCandidateSectionRules.StartNotesText(candidate), AutoSize = true, MaximumSize = new Size(480, 0),
                Margin = new Padding(3, 8, 3, 6) });

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create(WinTexts.LongDocumentSummaryForm_ButtonCancelRun);
        cancel.DialogResult = DialogResult.Cancel;
        var create = FooterButtons.Create(WinTexts.KnowledgeNewCard_Create);
        create.DialogResult = DialogResult.OK;
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(create);
        AcceptButton = create;
        CancelButton = cancel;

        Controls.Add(table);
        Controls.Add(buttons);
        ResumeLayout(true);
    }

    // What was written.
    public KnowledgeNewCardInput Input => new(_name.Text, _classes.CheckedItems.Cast<string>().ToList(), _otherClasses.Text, _startNotes.Text);

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        _name.Select();
    }

    private static void Add(TableLayoutPanel table, string label, Control control, string help)
    {
        table.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 3, 2) });
        control.Margin = new Padding(3, 2, 3, 2);
        table.Controls.Add(control);
        table.Controls.Add(new Label { Text = help, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) });
    }
}
