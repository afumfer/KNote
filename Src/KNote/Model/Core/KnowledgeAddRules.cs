using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// «Add to a card…» (KNote Atlas, stage 5, 5.5c): the notes of a candidate or of a saved extraction added to a card that exists, which of
/// them are new for it and how many it can read; and the cards whose name or notes look like the ones of a new one, to warn before
/// creating it. With the texts of both, common to both apps.
/// </summary>
public static class KnowledgeAddRules
{
    // The most notes added each time (as the ones a candidate accepted starts from), and the most a card has chosen by people.
    public const int MaxPerAdd = KnowledgeCandidateRules.MaxStartNotes;
    public const int MaxCardNotes = ExtractionSourceRules.MaxSources;
    // The most facts of a card with notes added: more than the others, so that bringing sources together doesn't cost it what it knew.
    public const int MaxCardFacts = 60;

    public static string Add => KntTexts.KnowledgeAdd_AddToACard;
    public static string AddTitle => KntTexts.KnowledgeAdd_AddToACard2;
    public static string AddAction => KntTexts.KnowledgeAdd_Add;
    public static string CardLabel => KntTexts.KnowledgeAdd_Card;
    public static string AddHelp => KntTexts.KnowledgeAdd_TheCardReadsTheseNotesBesides;
    public static string NoCards => KntTexts.KnowledgeAdd_ThereIsNoActiveCardTo;

    /// <summary>What adding notes to a card does: the ones added, how many it has already and how many are left out by the limits.</summary>
    public sealed record Plan(List<Guid> ToAdd, int AlreadyThere, int LeftOut);

    /// <summary>The notes chosen by people for a card: the ones it started from and the ones added later.</summary>
    public static List<Guid> Chosen(KnowledgeCardHeaderDto header) =>
        (header?.StartNoteIds ?? new List<Guid>()).Concat(header?.AddedNoteIds ?? new List<Guid>()).Distinct().ToList();

    /// <summary>The notes added that the card has not read yet.</summary>
    public static List<Guid> Pending(KnowledgeCardHeaderDto header)
    {
        var read = (header?.Sources ?? new List<ExtractionHeaderSourceDto>()).Select(s => s.NoteId).ToHashSet();
        return (header?.PendingNoteIds ?? new List<Guid>()).Distinct().Where(id => !read.Contains(id)).ToList();
    }

    /// <summary>The most notes a card reads written whole: the ones of the settings and, not counted in them, the ones added.</summary>
    public static int MaxSources(int settings, KnowledgeCardHeaderDto header) =>
        Math.Max(settings, Math.Min(MaxCardNotes, settings + (header?.AddedNoteIds?.Count ?? 0)));

    /// <summary>The most facts of a card: more once a person added notes to it.</summary>
    public static int MaxFacts(KnowledgeCardHeaderDto header) =>
        header?.AddedNoteIds?.Count > 0 ? MaxCardFacts : KnowledgeWritingRules.MaxFacts;

    /// <summary>What adding these notes (the best ones first) to a card does: the first MaxPerAdd new for it, with MaxCardNotes in all.</summary>
    public static Plan For(KnowledgeCardInfoDto card, IEnumerable<Guid> noteIds)
    {
        var chosen = Chosen(card?.Header);
        var there = (card?.Header?.Sources ?? new List<ExtractionHeaderSourceDto>()).Select(s => s.NoteId).Concat(chosen).ToHashSet();
        var all = (noteIds ?? Enumerable.Empty<Guid>()).Distinct().ToList();
        var news = all.Where(id => !there.Contains(id)).ToList();
        var toAdd = news.Take(Math.Clamp(MaxCardNotes - chosen.Count, 0, MaxPerAdd)).ToList();
        return new Plan(toAdd, all.Count - news.Count, news.Count - toAdd.Count);
    }

    /// <summary>The header of a card with these notes added, to be read the next time it is written.</summary>
    public static void AddTo(KnowledgeCardHeaderDto header, IEnumerable<Guid> noteIds)
    {
        var ids = noteIds.ToList();
        header.AddedNoteIds = (header.AddedNoteIds ?? new List<Guid>()).Concat(ids).Distinct().ToList();
        header.PendingNoteIds = (header.PendingNoteIds ?? new List<Guid>()).Concat(ids).Distinct().ToList();
    }

    /// <summary>The cards notes can be added to, by name: the active ones.</summary>
    public static List<KnowledgeCardInfoDto> Cards(IEnumerable<KnowledgeCardInfoDto> cards) =>
        (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>()).Where(c => c?.Header != null && !c.IsArchived)
            .OrderBy(c => GlossaryTable.Normalize(c.Name), StringComparer.Ordinal).ThenBy(c => c.NoteNumber).ToList();

    /// <summary>The card already chosen: the active one that looks most like what is added, or null.</summary>
    public static KnowledgeCardInfoDto ProposedCard(string name, IEnumerable<Guid> noteIds, IEnumerable<KnowledgeCardInfoDto> cards) =>
        Similar(name, noteIds, Cards(cards)).FirstOrDefault();

    /// <summary>The notes a saved extraction read.</summary>
    public static List<Guid> NoteIds(SavedExtractionDto extraction) =>
        (extraction?.Header?.Sources ?? new List<ExtractionHeaderSourceDto>()).Select(s => s.NoteId).Distinct().ToList();

    /// <summary>A candidate or a saved extraction in the dialog, in words.</summary>
    public static string From(KnowledgeCandidateDto candidate) => string.Format(KntTexts.KnowledgeAdd_TheNotesOfTheCandidate, candidate?.Name);

    public static string From(SavedExtractionDto extraction) => string.Format(KntTexts.KnowledgeAdd_TheNotesOfTheExtraction, extraction?.NoteNumber, extraction?.Topic);

    /// <summary>A card in the list to choose from.</summary>
    public static string Card(KnowledgeCardInfoDto card) => card == null ? "" : $"#{card.NoteNumber} {card.Name}";

    /// <summary>What the choice of a card will do, before accepting it.</summary>
    public static string Preview(KnowledgeCardInfoDto card, IEnumerable<Guid> noteIds)
    {
        if (card == null)
            return "";
        var plan = For(card, noteIds);
        var text = Counts(plan.ToAdd.Count, plan.AlreadyThere, plan.LeftOut, done: false);
        return plan.ToAdd.Count == 0 ? text : $"{text} {Reads(card)}";
    }

    /// <summary>The box of a candidate added to a card (5.6b): its name proposed for the glossary as another way of writing the name of the
    /// card. Null without a card, with the same name or if one of them can't be a term: there is no box.</summary>
    public static string VariantText(string name, KnowledgeCardInfoDto card)
    {
        if (card == null || GlossaryProposalRules.TermError(name) != null || GlossaryProposalRules.TermError(card.Name) != null
            || GlossaryProposalRules.Key(name) == GlossaryProposalRules.Key(card.Name))
            return null;
        return string.Format(KntTexts.KnowledgeAdd_ProposeForTheGlossaryAsAnother, GlossaryProposalRules.Clean(name), GlossaryProposalRules.Clean(card.Name));
    }

    /// <summary>What was added, once it is done; variant: the name that was asked to be proposed for the glossary, if it was.</summary>
    public static string Added(KnowledgeAddedNotesDto added, string variant = null)
    {
        var text = $"«{added?.Card?.Name}»: {Counts(added?.Added ?? 0, added?.AlreadyThere ?? 0, added?.LeftOut ?? 0, done: true)}";
        if (added?.Added > 0)
            text += $" {Reads(added.Card)}";
        if (variant != null)
            text += added?.VariantProposed == true ? string.Format(KntTexts.KnowledgeAdd_WaitsInOfTheGlossary, variant, GlossaryProposalSectionRules.Title)
                : string.Format(KntTexts.KnowledgeAdd_WasNotProposedItIsIn, variant);
        return text;
    }

    private static string Counts(int added, int there, int leftOut, bool done)
    {
        var parts = new List<string>
        {
            done ? (added == 0 ? KntTexts.KnowledgeAdd_NoNoteAdded : added == 1 ? KntTexts.KnowledgeAdd_1NoteAdded : string.Format(KntTexts.KnowledgeAdd_NotesAdded, added))
                : added == 0 ? KntTexts.KnowledgeAdd_NoNoteToAdd : added == 1 ? KntTexts.KnowledgeAdd_1NoteToAdd : string.Format(KntTexts.KnowledgeAdd_NotesToAdd, added)
        };
        if (there > 0)
            parts.Add(string.Format(KntTexts.KnowledgeAdd_ItHasAlready, there));
        if (leftOut > 0)
            parts.Add(string.Format(KntTexts.KnowledgeAdd_LeftOutAtMostEachTime, leftOut, MaxPerAdd, MaxCardNotes));
        return string.Join(" · ", parts) + ".";
    }

    private static string Reads(KnowledgeCardInfoDto card) =>
        card.IsWritten && card.EditedByHand ? string.Format(KntTexts.KnowledgeAdd_TheCardWasEditedByHand, KnowledgeSectionRules.Rewrite)
            : string.Format(KntTexts.KnowledgeAdd_ReadsThemOrTheJobKnowledge, KnowledgeSectionRules.WriteLabel(card));

    /// <summary>
    /// The cards that look like a new one, the most alike first: the same name, or one name inside the other as whole words (without case
    /// nor accents), or at least half of its notes (noteIds) read by the card. Only to warn: «Sinclair» and «Sinclair QL» can be two subjects.
    /// </summary>
    public static List<KnowledgeCardInfoDto> Similar(string name, IEnumerable<Guid> noteIds, IEnumerable<KnowledgeCardInfoDto> cards)
    {
        var wanted = GlossaryTable.Normalize(KnowledgeRules.Name(name));
        var ids = (noteIds ?? Enumerable.Empty<Guid>()).Distinct().ToList();
        int Likeness(KnowledgeCardInfoDto card)
        {
            var other = GlossaryTable.Normalize(KnowledgeRules.Name(card.Name));
            if (wanted.Length > 0 && wanted == other)
                return 3;
            var read = (card.Header?.Sources ?? new List<ExtractionHeaderSourceDto>()).Select(s => s.NoteId).ToHashSet();
            if (ids.Count > 0 && ids.Count(read.Contains) * 2 >= ids.Count)
                return 2;
            return wanted.Length > 1 && other.Length > 1 && (GlossaryTable.HasWord(wanted, other) || GlossaryTable.HasWord(other, wanted)) ? 1 : 0;
        }
        return (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>()).Where(c => c != null)
            .Select(c => (Card: c, Likeness: Likeness(c))).Where(c => c.Likeness > 0)
            .OrderByDescending(c => c.Likeness).ThenBy(c => c.Card.IsArchived).ThenBy(c => c.Card.NoteNumber).Select(c => c.Card).ToList();
    }

    /// <summary>The warning under the name of a new card, or null: the cards it looks like (three at most). With notes (noteIds, of a
    /// candidate or an extraction) it says how to add them to that card.</summary>
    public static string SimilarText(string name, IEnumerable<Guid> noteIds, IEnumerable<KnowledgeCardInfoDto> cards)
    {
        var similar = Similar(name, noteIds, cards).Take(3).Select(c => Card(c) + (c.IsArchived ? KntTexts.KnowledgeAdd_Archived : "")).ToList();
        var names = string.Join(", ", similar);
        return similar.Count == 0 ? null : string.Format(KntTexts.KnowledgeAdd_ItLooksLike, names) + (noteIds == null
            ? KntTexts.KnowledgeAdd_IfItIsTheSameSubject
            : string.Format(KntTexts.KnowledgeAdd_IfItIsTheSameSubject2, Add));
    }
}
