using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «Propose as knowledge card…» of a saved extraction (RepositoryExtractionForm.AskCardName, stage 5, 5.5b, K13), built here: the extraction
// and the name of the card, with the cards it looks like while it is written (5.5c). It only gives what was written (CardName); RepositoryExtractionCtrl checks it and asks again with it if it is
// not right. Sizes at 96 dpi, scaled with the form (AutoScaleMode.Font, as KnowledgeNewCardForm).
internal class KnowledgeProposeForm : KntForm
{
    private readonly TextBox _name;

    public KnowledgeProposeForm(SavedExtractionDto extraction, IReadOnlyList<KnowledgeCardInfoDto> cards, string previousName)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 280);
        MinimumSize = new Size(440, 300);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        Text = KnowledgeCandidateSectionRules.ProposeTitle;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 4) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.Controls.Add(new Label { Text = $"#{extraction.NoteNumber} {extraction.Topic}", AutoSize = true, MaximumSize = new Size(480, 0),
            UseMnemonic = false, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 4, 3, 4) });
        table.Controls.Add(new Label { Text = WinTexts.AttributeEditor_Name, AutoSize = true, Margin = new Padding(3, 8, 3, 2) });
        _name = new TextBox { Dock = DockStyle.Top, MaxLength = KnowledgeRules.MaxNameLength, Margin = new Padding(3, 2, 3, 2),
            Text = previousName ?? KnowledgeCandidateSectionRules.ProposedName(extraction) };
        table.Controls.Add(_name);
        table.Controls.Add(KnowledgeSimilarCardLabel.Create(_name, KnowledgeAddRules.NoteIds(extraction), cards));
        table.Controls.Add(new Label { Text = KnowledgeCandidateSectionRules.ProposeHelp, AutoSize = true, MaximumSize = new Size(480, 0),
            ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) });

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create(WinTexts.LongDocumentSummaryForm_ButtonCancelRun);
        cancel.DialogResult = DialogResult.Cancel;
        var propose = FooterButtons.Create(WinTexts.KnowledgePropose_Propose);
        propose.DialogResult = DialogResult.OK;
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(propose);
        AcceptButton = propose;
        CancelButton = cancel;

        Controls.Add(table);
        Controls.Add(buttons);
        ResumeLayout(true);
    }

    // The name, as it was written.
    public string CardName => _name.Text;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        _name.Select();
    }
}
