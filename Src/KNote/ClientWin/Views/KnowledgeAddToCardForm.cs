using KNote.ClientWin.Core;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.ClientWin.Views;

// «Add to a card…» of a candidate (RepositoryKnowledgeForm) or of a saved extraction (RepositoryExtractionForm), stage 5, 5.5c, built here:
// what is added, the active cards (the one it looks like, chosen already) and what it will do with the one chosen. It only gives the card
// (CardNoteId); the controllers add the notes. Sizes at 96 dpi, scaled with the form (AutoScaleMode.Font, as KnowledgeProposeForm).
internal class KnowledgeAddToCardForm : KntForm
{
    private readonly KnowledgeAddToCardInput _input;
    private readonly List<KnowledgeCardInfoDto> _options;
    private readonly ComboBox _cards;
    private readonly Label _preview;
    private readonly Button _add;

    public KnowledgeAddToCardForm(KnowledgeAddToCardInput input)
    {
        _input = input;
        _options = KnowledgeAddRules.Cards(input.Cards);
        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 250);
        MinimumSize = new Size(440, 270);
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

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var cancel = FooterButtons.Create("Cancel");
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

    // The card chosen (null: none yet).
    public Guid? CardNoteId => Card?.NoteId;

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
        _add.Enabled = Card != null;
    }
}
