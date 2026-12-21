using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «Mark as reviewed» of «To review» (RepositoryKnowledgeForm.AskReviewComment, stage 5, 5.4b, K18), built here: the contradiction and,
// optionally, why it was reviewed (it goes to «People's notes» of the card). Sizes at 96 dpi, scaled with the form (AutoScaleMode.Font, as
// KnowledgeNewCardForm).
internal class KnowledgeReviewedForm : KntForm
{
    private readonly TextBox _comment;

    public KnowledgeReviewedForm(KnowledgeReviewItemDto item)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(560, 330);
        MinimumSize = new Size(440, 300);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        Text = KnowledgeReviewRules.MarkReviewed;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 4) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.Controls.Add(new Label { Text = KnowledgeReviewRules.Card(item), AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 4, 3, 2) });
        table.Controls.Add(new Label { Text = item?.Text ?? "", AutoSize = true, MaximumSize = new Size(520, 0), Margin = new Padding(3, 2, 3, 4) });
        table.Controls.Add(new Label { Text = KnowledgeReviewRules.MarkReviewedHelp, AutoSize = true, MaximumSize = new Size(520, 0),
            ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) });
        table.Controls.Add(new Label { Text = KnowledgeReviewRules.CommentLabel, AutoSize = true, Margin = new Padding(3, 8, 3, 2) });
        _comment = new TextBox { Dock = DockStyle.Top, Multiline = true, Height = 70, ScrollBars = ScrollBars.Vertical, MaxLength = KnowledgeCard.MaxReviewCommentLength,
            Margin = new Padding(3, 2, 3, 2) };
        table.Controls.Add(_comment);
        table.Controls.Add(new Label { Text = KnowledgeReviewRules.CommentHelp, AutoSize = true, MaximumSize = new Size(520, 0),
            ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) });

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create(WinTexts.LongDocumentSummaryForm_ButtonCancelRun);
        cancel.DialogResult = DialogResult.Cancel;
        var mark = FooterButtons.Create(KnowledgeReviewRules.MarkReviewed);
        mark.DialogResult = DialogResult.OK;
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(mark);
        CancelButton = cancel;

        Controls.Add(table);
        Controls.Add(buttons);
        ResumeLayout(true);
    }

    // Why it was reviewed, as it was written (empty: nothing).
    public string Comment => _comment.Text;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        _comment.Select();
    }
}
