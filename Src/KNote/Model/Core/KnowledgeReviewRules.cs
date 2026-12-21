using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// «To review» of the section «Knowledge base» (KNote Atlas 5.4b; K7, K18, K19), the same in both apps: what asks for the attention of who
/// is responsible (IKntKnowledgeService.GetCardsToReviewAsync), its texts, the actions of each kind and their questions.
/// </summary>
public static class KnowledgeReviewRules
{
    public static string Title => KntTexts.KnowledgeReview_ToReview;
    public static string Help => KntTexts.KnowledgeReview_WhatAsksForTheAttentionOf;
    public static string NothingToReview => KntTexts.KnowledgeReview_NothingToReview;
    public static string MarkReviewed => KntTexts.KnowledgeReview_MarkAsReviewed;
    public static string KeepEdited => KntTexts.KnowledgeReview_KeepAsEdited;
    public static string Keep => KntTexts.KnowledgeReview_Keep;
    public static string OpenCard => KntTexts.KnowledgeReview_OpenCard;
    public static string OpenNote => KntTexts.KnowledgeCandidateSection_OpenNote;
    public static string Rewrite => KnowledgeSectionRules.Rewrite;
    public static string Archive => KnowledgeSectionRules.ArchiveText;
    public static string MarkReviewedHelp => KntTexts.KnowledgeReview_ItIsMarkedReviewedInThe;
    public static string CommentLabel => KntTexts.KnowledgeReview_WhyOptional;
    public static string CommentHelp => KntTexts.KnowledgeReview_WrittenInPeopleSNotesOf;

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
        Add(EnumKnowledgeReviewKind.Contradiction, KntTexts.KnowledgeReview_ContradictionOne, KntTexts.KnowledgeReview_ContradictionMany);
        Add(EnumKnowledgeReviewKind.EditedByHand, KntTexts.KnowledgeReview_CardEditedByHand, KntTexts.KnowledgeReview_CardsEditedByHand);
        Add(EnumKnowledgeReviewKind.ArchiveProposal, KntTexts.KnowledgeReview_ProposalToArchive, KntTexts.KnowledgeReview_ProposalsToArchive);
        return string.Join(" · ", parts);
    }

    /// <summary>The card of an item, as one text: «#874 Minerva».</summary>
    public static string Card(KnowledgeReviewItemDto item) => item == null ? "" : $"#{item.NoteNumber} {item.Name}";

    /// <summary>What an item is.</summary>
    public static string What(KnowledgeReviewItemDto item) => item?.Kind switch
    {
        EnumKnowledgeReviewKind.Contradiction => KntTexts.KnowledgeReview_Contradiction,
        EnumKnowledgeReviewKind.EditedByHand => KntTexts.KnowledgeSection_EditedByHand2,
        EnumKnowledgeReviewKind.ArchiveProposal => KntTexts.KnowledgeReview_ProposalToArchive2,
        _ => ""
    };

    /// <summary>The detail of an item: the contradiction itself, or what the other kinds mean and what can be done.</summary>
    public static string Detail(KnowledgeReviewItemDto item) => item?.Kind switch
    {
        EnumKnowledgeReviewKind.Contradiction => item.Text ?? "",
        EnumKnowledgeReviewKind.EditedByHand => KntTexts.KnowledgeReview_KNoteNoLongerWritesItOn,
        EnumKnowledgeReviewKind.ArchiveProposal => item.Since is DateTime since
            ? string.Format(KntTexts.KnowledgeReview_ItsNotesHavenTChangedSince, since)
            : KntTexts.KnowledgeReview_ItsNotesHavenTChangedFor,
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
        string.Format(KntTexts.KnowledgeReview_KeepAsItWasEditedKNote, item?.Name);

    /// <summary>What «Keep» asks before keeping active a card proposed to archive (K19).</summary>
    public static string KeepQuestion(KnowledgeReviewItemDto item) =>
        string.Format(KntTexts.KnowledgeReview_KeepActiveItIsNotProposed, item?.Name, KnowledgeUpdateRules.ArchiveAfterMonths);

    /// <summary>The item of the same card and kind (and contradiction) in a list read again, to keep it selected; null if it is gone.</summary>
    public static KnowledgeReviewItemDto Same(IEnumerable<KnowledgeReviewItemDto> items, KnowledgeReviewItemDto item) =>
        item == null ? null : (items ?? Enumerable.Empty<KnowledgeReviewItemDto>())
            .FirstOrDefault(i => i.NoteId == item.NoteId && i.Kind == item.Kind && i.Hash == item.Hash);
}
