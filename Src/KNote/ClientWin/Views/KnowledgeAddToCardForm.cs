using KNote.ClientWin.Core;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// «Add to a card…» of a candidate (RepositoryKnowledgeForm) or of a saved extraction (RepositoryExtractionForm), stage 5, 5.5c, built here:
// what is added, the active cards (the one it looks like, chosen already), what it will do with the one chosen and, of a candidate, the box
// that proposes its name for the glossary (5.6b, off until it is checked). It only gives the choice (Choice); the controllers add the notes. Sizes at 96 dpi, scaled with the form (AutoScaleMode.Font, as KnowledgeProposeForm).
internal class KnowledgeAddToCardForm : KntForm
{
    private readonly KnowledgeAddToCardInput _input;
    private readonly List<KnowledgeCardInfoDto> _options;
    private readonly ComboBox _cards;
    private readonly Label _preview;
    private readonly CheckBox _variant;
    private readonly Button _add;

    public KnowledgeAddToCardForm(KnowledgeAddToCardInput input)
    {
        _input = input;
        _options = KnowledgeAddRules.Cards(input.Cards);
        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 290);
        MinimumSize = new Size(440, 310);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        Text = KnowledgeAddRules.AddTitle;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 4) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.Controls.Add(new Label { Text = input.From, AutoSize = true, MaximumSize = new Size(480, 0), UseMnemonic = false,
            Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 4, 3, 4) });
        table.Controls.Add(new Label { Text = KnowledgeAddRules.CardLabel, AutoSize = true, Margin = new Padding(3, 8, 3, 2) });
        _cards = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 2, 3, 2) };
        foreach (var card in _options)
            _cards.Items.Add(KnowledgeAddRules.Card(card));
        _cards.SelectedIndexChanged += (s, e) => ShowPreview();
        table.Controls.Add(_cards);
        table.Controls.Add(new Label { Text = KnowledgeAddRules.AddHelp, AutoSize = true, MaximumSize = new Size(480, 0),
            ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) });
        _preview = new Label { AutoSize = true, MaximumSize = new Size(480, 0), UseMnemonic = false, Margin = new Padding(3, 4, 3, 6) };
        table.Controls.Add(_preview);
        // Three lines: both names can be long, and a CheckBox doesn't grow with a text that wraps.
        _variant = new CheckBox { Dock = DockStyle.Top, Height = 54, CheckAlign = ContentAlignment.TopLeft, TextAlign = ContentAlignment.TopLeft,
            UseMnemonic = false, Margin = new Padding(3, 4, 3, 6) };
        table.Controls.Add(_variant);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create(WinTexts.LongDocumentSummaryForm_ButtonCancelRun);
        cancel.DialogResult = DialogResult.Cancel;
        _add = FooterButtons.Create(KnowledgeAddRules.AddAction);
        _add.DialogResult = DialogResult.OK;
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(_add);
        AcceptButton = _add;
        CancelButton = cancel;

        Controls.Add(table);
        Controls.Add(buttons);
        var proposed = KnowledgeAddRules.ProposedCard(input.Name, input.NoteIds, input.Cards);
        _cards.SelectedIndex = proposed == null ? -1 : _options.FindIndex(c => c.NoteId == proposed.NoteId);
        ShowPreview();
        ResumeLayout(true);
    }

    // What was chosen (null: no card yet).
    public KnowledgeAddToCardChoice Choice =>
        Card is { } card ? new KnowledgeAddToCardChoice(card.NoteId, _variant.Checked && VariantText != null) : null;

    private string VariantText => _input.OffersVariant ? KnowledgeAddRules.VariantText(_input.Name, Card) : null;

    private KnowledgeCardInfoDto Card => _cards.SelectedIndex < 0 ? null : _options[_cards.SelectedIndex];

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        _cards.Select();
    }

    private void ShowPreview()
    {
        _preview.Text = KnowledgeAddRules.Preview(Card, _input.NoteIds);
        _variant.Text = VariantText ?? "";
        _variant.Visible = VariantText != null;
        _add.Enabled = Card != null;
    }
}
