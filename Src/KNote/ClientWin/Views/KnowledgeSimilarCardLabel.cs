using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.ClientWin.Views;

// The warning under the name of a new card («New card…», «Accept…» and «Propose as knowledge card…», stage 5, 5.5c): the cards it looks
// like (KnowledgeAddRules.SimilarText), as the name is written; hidden if there is none.
internal static class KnowledgeSimilarCardLabel
{
    public static Label Create(TextBox name, IReadOnlyList<Guid> noteIds, IReadOnlyList<KnowledgeCardInfoDto> cards)
    {
        var label = new Label { AutoSize = true, MaximumSize = new Size(470, 0), UseMnemonic = false, Margin = new Padding(3, 0, 3, 6) };
        void ShowSimilar()
        {
            label.Text = KnowledgeAddRules.SimilarText(name.Text, noteIds, cards) ?? "";
            label.Visible = label.Text.Length > 0;
        }
        name.TextChanged += (s, e) => ShowSimilar();
        ShowSimilar();
        return label;
    }
}
