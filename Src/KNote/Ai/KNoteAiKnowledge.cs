using System.Text.Json;
using System.Text.Json.Nodes;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using Microsoft.Extensions.Logging;

namespace KNote.Ai;

// The knowledge base in the tools that only read (KNote Atlas, stage 6, L1-L5, AssistantKnowledgeRules): the cards found come before the
// notes, what KNote wrote says what it is, and a card is read without its hidden parts. If something of this fails, the tools answer as
// without a knowledge base.
public partial class KNoteAiTools
{
    // What a search found: the cards that come first, the rest in its order (without the cards not written yet), and what KNote wrote.
    private sealed record Found<T>(List<(T Note, KnowledgeCardInfoDto Card)> Cards, List<T> Others, IReadOnlyDictionary<Guid, string> Kinds)
    {
        public string Kind(NoteMinimalDto note) => Kinds.GetValueOrDefault(note.NoteId);
    }

    // comesFirst: which of the cards found can come first (a search by words, only the ones it names).
    private async Task<Found<T>> WithCardsFirstAsync<T>(IReadOnlyList<T> notes, Func<T, bool> comesFirst = null) where T : NoteMinimalDto
    {
        var (kinds, cardIds) = await GetKNoteKindsAsync(notes.Count);
        var cards = new List<(T, KnowledgeCardInfoDto)>();
        var others = new List<T>(notes.Count);
        foreach (var note in notes)
        {
            // Only the cards that can be shown are read.
            var canBeFirst = cards.Count < AssistantKnowledgeRules.MaxCardsFirst && comesFirst?.Invoke(note) != false;
            var read = cardIds.Contains(note.NoteId) && (canBeFirst || others.Count < MaxResults);
            var card = read ? await ReadCardAsync(note.NoteId) : null;
            if (card != null && !card.IsWritten)
                continue;
            if (canBeFirst && AssistantKnowledgeRules.ComesFirst(card))
            {
                cards.Add((note, card));
                continue;
            }
            if (card?.IsArchived == true)
                kinds[note.NoteId] = AssistantKnowledgeRules.ArchivedCard;
            others.Add(note);
        }
        return new Found<T>(cards, others, kinds);
    }

    // What KNote wrote from the notes of the people, by note, and which of them are cards. The lists of notes don't say their type.
    private async Task<(Dictionary<Guid, string> Kinds, HashSet<Guid> Cards)> GetKNoteKindsAsync(int notesFound)
    {
        var kinds = new Dictionary<Guid, string>();
        var cards = new HashSet<Guid>();
        if (notesFound == 0)
            return (kinds, cards);
        try
        {
            var types = await _service.NoteTypes.GetAllAsync();
            foreach (var type in (types.IsValid ? types.Entity : null) ?? new List<NoteTypeDto>())
            {
                if (type.Name == null || !AssistantKnowledgeRules.Kinds.TryGetValue(type.Name, out var kind))
                    continue;
                var written = await _service.Notes.GetFilterMinimalAsync(new NotesFilterDto { NoteTypeId = type.NoteTypeId });
                foreach (var note in (written.IsValid ? written.Entity : null) ?? new List<NoteMinimalDto>())
                {
                    kinds[note.NoteId] = kind;
                    if (type.Name == KntConst.KnowledgeCardTag)
                        cards.Add(note.NoteId);
                }
            }
        }
        catch (Exception ex)
        {
            _service.Logger?.LogWarning(ex, "KNote Atlas: the assistant could not tell the notes KNote wrote from the rest.");
        }
        return (kinds, cards);
    }

    private async Task<KnowledgeCardInfoDto> ReadCardAsync(Guid noteId)
    {
        try
        {
            var note = await _service.Notes.GetAsync(noteId);
            return note.IsValid && note.Entity != null ? KnowledgeCard.Info(note.Entity) : null;
        }
        catch (Exception ex)
        {
            _service.Logger?.LogWarning(ex, "KNote Atlas: the assistant could not read the card {noteId}.", noteId);
            return null;
        }
    }

    // What goes before and after the text of a card; nulls, of any other note.
    private async Task<(string Before, string After)> GetCardNoticesAsync(NoteDto note)
    {
        if (note.NoteTypeDto?.Name != KntConst.KnowledgeCardTag)
            return (null, null);
        KnowledgeCardSourcesDto sources = null;
        try
        {
            var changed = await _service.Knowledge.GetCardSourcesAsync(note.NoteId);
            sources = changed.IsValid ? changed.Entity : null;
        }
        catch (Exception ex)
        {
            _service.Logger?.LogWarning(ex, "KNote Atlas: the sources of the card {noteId} could not be read.", note.NoteId);
        }
        var card = KnowledgeCard.Info(note);
        var mark = _service.RepositoryRef?.CitationMark ?? NoteCitationLinker.DefaultMark;
        return (AssistantKnowledgeRules.CardNotice(card, sources, mark), AssistantKnowledgeRules.CardGuidance(card, sources, mark));
    }

    // A note of a search by words, as it is, and what it is if KNote wrote it.
    private static string NoteRow(NoteMinimalDto note, string kind)
    {
        var row = JsonSerializer.SerializeToNode(note, note.GetType(), RowOptions)!.AsObject();
        if (kind != null)
            row["Kind"] = kind;
        return row.ToJsonString(RowOptions);
    }
}
