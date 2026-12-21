using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «Edit…» of a proposed term (AtlasForm.AskGlossaryTerm, stage 5, 5.6b, K23), built here: the term, its meaning and its other ways; of
// another name of a card, the name and, if its term is not in the glossary, the meaning of the term. It only gives what was written (Input);
// AtlasCtrl checks it and asks again with it if it is not right. Sizes at 96 dpi, scaled with the form (AutoScaleMode.Font).
internal class GlossaryTermForm : KntForm
{
    private readonly GlossaryTermInput _previous;
    private readonly TextBox _term;
    private readonly TextBox _meaning;
    private readonly TextBox _others;

    public GlossaryTermForm(GlossaryProposalDto proposal, GlossaryTermInput previous)
    {
        _previous = previous;
        var variant = proposal.VariantOf != null;
        var asksMeaning = GlossaryProposalSectionRules.AsksMeaning(proposal);
        var asksOthers = GlossaryProposalSectionRules.AsksOthers(proposal);
        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, asksMeaning ? 350 : 190);
        MinimumSize = new Size(440, asksMeaning ? 370 : 210);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        Text = GlossaryProposalSectionRules.EditTitle;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 4) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.Controls.Add(new Label { Text = variant ? GlossaryProposalSectionRules.What(proposal) : GlossaryProposalSectionRules.From(proposal), AutoSize = true,
            MaximumSize = new Size(480, 0), UseMnemonic = false, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 4, 3, 4) });
        _term = AddText(table, variant ? GlossaryProposalSectionRules.VariantLabel : GlossaryProposalSectionRules.TermLabel, previous.Term, GlossaryProposalRules.MaxTermLength);
        if (asksMeaning)
        {
            _meaning = AddText(table, GlossaryProposalSectionRules.MeaningLabelOf(proposal), previous.Meaning, GlossaryProposalRules.MaxMeaningLength);
            _meaning.Multiline = true;
            _meaning.AcceptsReturn = false;
            _meaning.ScrollBars = ScrollBars.Vertical;
            _meaning.Height = 80;
        }
        if (asksOthers)
        {
            _others = AddText(table, GlossaryProposalSectionRules.OthersLabel, previous.AlsoWrittenAs, 0);
            table.Controls.Add(new Label { Text = GlossaryProposalSectionRules.OthersHelp, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) });
        }

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create(WinTexts.LongDocumentSummaryForm_ButtonCancelRun);
        cancel.DialogResult = DialogResult.Cancel;
        var accept = FooterButtons.Create(GlossaryProposalSectionRules.Accept);
        accept.DialogResult = DialogResult.OK;
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(accept);
        AcceptButton = accept;
        CancelButton = cancel;

        Controls.Add(table);
        Controls.Add(buttons);
        ResumeLayout(true);
    }

    // What was written, as it was.
    public GlossaryTermInput Input => new(_term.Text, _meaning?.Text ?? _previous.Meaning, _others?.Text ?? _previous.AlsoWrittenAs);

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        // The meaning is what is usually corrected, or missing.
        var first = _meaning ?? _term;
        first.Select();
        first.SelectionStart = first.TextLength;
    }

    // maxLength 0: the one of the control.
    private static TextBox AddText(TableLayoutPanel table, string label, string text, int maxLength)
    {
        table.Controls.Add(new Label { Text = label, AutoSize = true, UseMnemonic = false, Margin = new Padding(3, 8, 3, 2) });
        var box = new TextBox { Dock = DockStyle.Top, Margin = new Padding(3, 2, 3, 2) };
        if (maxLength > 0)
            box.MaxLength = maxLength;
        box.Text = text;
        table.Controls.Add(box);
        return box;
    }
}
