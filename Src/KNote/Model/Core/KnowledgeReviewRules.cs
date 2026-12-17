using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// «To review» of the section «Knowledge base» (KNote Atlas 5.4b; K7, K18, K19), the same in both apps: what asks for the attention of who
/// is responsible (IKntKnowledgeService.GetCardsToReviewAsync), its texts, the actions of each kind and their questions.
/// </summary>
public static class KnowledgeReviewRules
{
    public const string Title = "To review";
    public const string Help = "What asks for the attention of who is responsible: the contradictions between the notes of a card, the cards " +
        "edited by hand that KNote no longer writes and the cards whose notes don't change for a long time.";
    public const string NothingToReview = "Nothing to review.";
    public const string MarkReviewed = "Mark as reviewed";
    public const string KeepEdited = "Keep as edited";
    public const string Keep = "Keep";
    public const string OpenCard = "Open card";
    public const string OpenNote = "Open note";
    public const string Rewrite = KnowledgeSectionRules.Rewrite;
    public const string Archive = KnowledgeSectionRules.ArchiveText;
    public const string MarkReviewedHelp = "It is marked «(reviewed)» in the card and leaves «To review» while its notes don't change.";
    public const string CommentLabel = "Why (optional)";
    public const string CommentHelp = "Written in «People's notes» of the card, quoting the contradiction: who reads the card sees it, and the AI " +
        "takes it into account the next time it writes it.";

    /// <summary>The line over the list: how many of each kind.</summary>
    public static string Summary(IEnumerable<KnowledgeReviewItemDto> items)
    {
        var all = (items ?? Enumerable.Empty<KnowledgeReviewItemDto>()).Where(i => i != null).ToList();
        if (all.Count == 0)
            return NothingToReview;
        var parts = new List<string>();
        void Add(EnumKnowledgeReviewKind kind, string one, string many)
        {
            var count = all.Count(i => i.Kind == kind);
            if (count > 0)
                parts.Add(count == 1 ? $"1 {one}" : $"{count:N0} {many}");
        }
        Add(EnumKnowledgeReviewKind.Contradiction, "contradiction", "contradictions");
        Add(EnumKnowledgeReviewKind.EditedByHand, "card edited by hand", "cards edited by hand");
        Add(EnumKnowledgeReviewKind.ArchiveProposal, "proposal to archive", "proposals to archive");
        return string.Join(" · ", parts);
    }

    /// <summary>The card of an item, as one text: «#874 Minerva».</summary>
    public static string Card(KnowledgeReviewItemDto item) => item == null ? "" : $"#{item.NoteNumber} {item.Name}";

    /// <summary>What an item is.</summary>
    public static string What(KnowledgeReviewItemDto item) => item?.Kind switch
    {
        EnumKnowledgeReviewKind.Contradiction => "Contradiction",
        EnumKnowledgeReviewKind.EditedByHand => "Edited by hand",
        EnumKnowledgeReviewKind.ArchiveProposal => "Proposal to archive",
        _ => ""
    };

    /// <summary>The detail of an item: the contradiction itself, or what the other kinds mean and what can be done.</summary>
    public static string Detail(KnowledgeReviewItemDto item) => item?.Kind switch
    {
        EnumKnowledgeReviewKind.Contradiction => item.Text ?? "",
        EnumKnowledgeReviewKind.EditedByHand => "KNote no longer writes it on its own: «Rewrite» writes it again, «Keep as edited» leaves it as it is.",
        EnumKnowledgeReviewKind.ArchiveProposal => item.Since is DateTime since
            ? $"Its notes haven't changed since {since:yyyy-MM-dd}: «Archive» it, or «Keep» it active."
            : "Its notes haven't changed for a long time: «Archive» it, or «Keep» it active.",
        _ => ""
    };

    /// <summary>The notes a contradiction cites, to open them («#590»), in its order.</summary>
    public static List<int> Notes(KnowledgeReviewItemDto item) =>
        item?.Kind == EnumKnowledgeReviewKind.Contradiction ? (item.Notes ?? new List<int>()).Distinct().ToList() : new List<int>();

    public static bool CanMarkReviewed(KnowledgeReviewItemDto item) => item?.Kind == EnumKnowledgeReviewKind.Contradiction;

    public static bool CanRewriteOrKeepEdited(KnowledgeReviewItemDto item) => item?.Kind == EnumKnowledgeReviewKind.EditedByHand;

    public static bool CanArchiveOrKeep(KnowledgeReviewItemDto item) => item?.Kind == EnumKnowledgeReviewKind.ArchiveProposal;

    /// <summary>What «Keep as edited» asks before keeping a card edited by hand as it is (K7).</summary>
    public static string KeepEditedQuestion(KnowledgeReviewItemDto item) =>
        $"Keep «{item?.Name}» as it was edited?\n\nKNote doesn't write it on its own and it leaves «To review». If somebody edits it again, " +
        "it comes back here; «Rewrite» makes it KNote's again.";

    /// <summary>What «Keep» asks before keeping active a card proposed to archive (K19).</summary>
    public static string KeepQuestion(KnowledgeReviewItemDto item) =>
        $"Keep «{item?.Name}» active?\n\nIt is not proposed to archive again for {KnowledgeUpdateRules.ArchiveAfterMonths} months.";

    /// <summary>The item of the same card and kind (and contradiction) in a list read again, to keep it selected; null if it is gone.</summary>
    public static KnowledgeReviewItemDto Same(IEnumerable<KnowledgeReviewItemDto> items, KnowledgeReviewItemDto item) =>
        item == null ? null : (items ?? Enumerable.Empty<KnowledgeReviewItemDto>())
            .FirstOrDefault(i => i.NoteId == item.NoteId && i.Kind == item.Kind && i.Hash == item.Hash);
}
