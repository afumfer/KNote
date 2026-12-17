using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// The knowledge base in the assistant (KNote Atlas, stage 6, L1-L5): the cards come before the notes in what its searches give, what KNote
/// wrote says what it is, and a card is read without its hidden parts, after a line that says how far it can be trusted. All of it goes in
/// the result of the tools and not in the fixed rules: small models follow it better there, and without cards it costs nothing.
/// </summary>
public static class AssistantKnowledgeRules
{
    /// <summary>The cards that come before the notes in a search, at most.</summary>
    public const int MaxCardsFirst = 3;

    // The notes named in the line of a card, at most.
    private const int MaxNotesNamed = 10;

    public const string CardsTitle = "Knowledge cards (each one sums up what its notes say about a subject). If one is about what the user asks, " +
        "read it with get_note_details before any other note:";
    public const string NotesTitle = "Notes:";

    /// <summary>The note types of what KNote writes from the notes of the people, and what each one is for the model.</summary>
    public static IReadOnlyDictionary<string, string> Kinds { get; } = new Dictionary<string, string>
    {
        [KntConst.KnowledgeCardTag] = "Knowledge card",
        [KntConst.ExtractionTag] = "Extraction",
        [KntConst.SummaryTag] = "Summary",
        [KntConst.TranslationTag] = "Translation"
    };

    public const string ArchivedCard = "Knowledge card (archived: not brought up to date any more)";

    /// <summary>Whether a card comes before the notes (L2): written, and not archived.</summary>
    public static bool ComesFirst(KnowledgeCardInfoDto card) => card is { IsWritten: true, IsArchived: false };

    /// <summary>Whether a search by words names this card: some of its words is in the name (a card that only mentions them is one more note).</summary>
    public static bool Names(string textSearch, string cardName)
    {
        var name = GlossaryTable.Normalize(cardName);
        return GlossaryTable.Normalize(textSearch).Split(new[] { ' ', '"' }, StringSplitOptions.RemoveEmptyEntries)
            .Any(w => w.Length > 1 && w[0] != '!' && name.Contains(w, StringComparison.Ordinal));
    }

    /// <summary>
    /// Whether the text of the notes of this type has hidden parts KNote needs (its header with the sources, the marks of its facts): the
    /// assistant does not read them, and replacing the text would lose them.
    /// </summary>
    public static bool HasHiddenParts(string noteTypeName) => noteTypeName == KntConst.KnowledgeCardTag || noteTypeName == KntConst.ExtractionTag;

    /// <summary>The text of a note as the assistant reads it: without the hidden parts of what KNote writes (about half of a card).</summary>
    public static string TextToRead(string noteTypeName, string description) =>
        HasHiddenParts(noteTypeName) ? AtlasMarkdown.Clean(description) : description;

    /// <summary>Why the text of a note can't be replaced by the assistant, or null.</summary>
    public static string ReplaceError(string noteTypeName) => !HasHiddenParts(noteTypeName) ? null
        : $"the text of this note is written by KNote ({Kinds[noteTypeName].ToLowerInvariant()}) and replacing it would lose where it comes from. " +
          "Add to its end with append_to_note, or the user can edit it by hand.";

    /// <summary>
    /// What goes before the text of a card (L4): when it was written and from how many notes, the ones changed or deleted since, and whether
    /// a person edited it. What to do with it goes after the text (<see cref="CardGuidance"/>).
    /// </summary>
    public static string CardNotice(KnowledgeCardInfoDto card, KnowledgeCardSourcesDto sources, string mark = NoteCitationLinker.DefaultMark)
    {
        if (card?.Header == null)
            return null;
        if (!card.IsWritten)
            return $"[Knowledge card not written yet: it says nothing of «{card.Name}». Search the notes about it.]";

        var parts = new List<string> { $"Knowledge card written on {card.Header.Date:yyyy-MM-dd} from {(card.Sources == 1 ? "1 note" : $"{card.Sources} notes")}" };
        if (sources?.Changed?.Count > 0)
            parts.Add($"{sources.Changed.Count} of them changed since: {Notes(sources.Changed, mark)}");
        if (sources?.Deleted?.Count > 0)
            parts.Add($"{sources.Deleted.Count} of them deleted since: {Notes(sources.Deleted, mark)}");
        if (card.EditedByHand)
            parts.Add("edited by hand");
        if (card.IsArchived)
            parts.Add("archived: not brought up to date any more");

        return $"[{string.Join(" · ", parts)}.]";
    }

    /// <summary>
    /// What goes after the text of a card (L4, L5): which of its notes to read, and how to cite. Before a text so long, small models forgot
    /// it (seen with qwen3.5:9b). Null if the card says nothing yet.
    /// </summary>
    public static string CardGuidance(KnowledgeCardInfoDto card, KnowledgeCardSourcesDto sources, string mark = NoteCitationLinker.DefaultMark)
    {
        if (card?.IsWritten != true)
            return null;
        var example = card.Header.Sources.FirstOrDefault()?.NoteNumber ?? card.NoteNumber;
        return "[IMPORTANT. " +
            (sources?.Changed?.Count > 0
                ? $"{Notes(sources.Changed, mark)} changed after the card was written: if the question is about what comes from there, read it with " +
                  "get_note_details before answering. If you don't read it, end your answer saying that it changed and the card may be out of date. " +
                  "Don't read the rest of its notes"
                : "This card is enough to answer: don't read its notes only to cite them") +
            ", unless the user wants something the card does not say. If a note says something else than the card, the note is right: say so. " +
            $"In your answer, start with the card it comes from, ({mark}{card.NoteNumber}), and write next to each fact the number of the note " +
            $"that the card gives as its source, as the card does, also in lists and tables: for example ({mark}{example}).]";
    }

    private static string Notes(IReadOnlyCollection<int> numbers, string mark) =>
        string.Join(", ", numbers.Take(MaxNotesNamed).Select(n => $"{mark}{n}")) + (numbers.Count > MaxNotesNamed ? $" and {numbers.Count - MaxNotesNamed} more" : "");
}
