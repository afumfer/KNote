using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>What a person writes in «Edit…» of a proposed term, as it was written (the other ways, separated by commas).</summary>
public sealed record GlossaryTermInput(string Term, string Meaning, string AlsoWrittenAs);

/// <summary>
/// «Proposed terms» of the glossary in «AI personalization» (KNote Atlas, stage 5, 5.6b, K23), common to both apps: their texts, how a
/// proposal is shown, what «Edit…» asks for and what accepting it gives.
/// </summary>
public static class GlossaryProposalSectionRules
{
    public static string Title => KntTexts.GlossaryProposalSection_ProposedTerms;
    public static string Help => KntTexts.GlossaryProposalSection_TermsTheAIFoundInThe;
    public static string None => KntTexts.GlossaryProposalSection_ThereAreNoProposedTermsNow;
    public static string Accept => KntTexts.GlossaryProposalSection_Accept;
    public static string Edit => KntTexts.GlossaryProposalSection_Edit;
    public static string EditTitle => KntTexts.GlossaryProposalSection_EditAndAccept;
    public static string Dismiss => KntTexts.KnowledgeCandidateSection_Dismiss;
    public static string OpenNote => KntTexts.KnowledgeCandidateSection_OpenNote;
    public static string DecideAction => KntTexts.GlossaryProposalSection_DecidingTheProposedTerms;

    public static string TermLabel => KntTexts.GlossaryProposalSection_Term;
    public static string VariantLabel => KntTexts.GlossaryProposalSection_OtherWayOfWritingIt;
    public static string MeaningLabel => KntTexts.GlossaryProposalSection_Meaning;
    public static string OthersLabel => KntTexts.GlossaryProposalSection_AlsoWrittenAs;
    public static string OthersHelp => KntTexts.GlossaryProposalSection_SeparatedByCommas;

    // The notes shown of a proposal, besides its card.
    private const int MaxSamples = 3;

    /// <summary>The title with how many there are.</summary>
    public static string TitleWith(IReadOnlyCollection<GlossaryProposalDto> proposals) =>
        proposals?.Count > 0 ? $"{Title} ({proposals.Count:N0})" : Title;

    /// <summary>The meaning in the list; of another name of a card, the term it goes with.</summary>
    public static string What(GlossaryProposalDto proposal) => proposal?.VariantOf == null ? proposal?.Meaning ?? ""
        : string.Format(KntTexts.GlossaryProposalSection_AnotherWayOfWriting, proposal.VariantOf) + (proposal.NeedsMeaning ? KntTexts.GlossaryProposalSection_ThatIsNotInTheGlossary : "");

    public static string Others(GlossaryProposalDto proposal) => string.Join(", ", proposal?.AlsoWrittenAs ?? new List<string>());

    /// <summary>Where it comes from: the card, the notes that write it and, if a person proposed it, who.</summary>
    public static string From(GlossaryProposalDto proposal)
    {
        var parts = new List<string>();
        if (proposal?.Card != null)
            parts.Add(string.Format(KntTexts.GlossaryProposalSection_Card, proposal.Card.Topic));
        if (proposal?.Notes?.Count > 0)
            parts.Add(string.Join(", ", proposal.Notes.Select(n => $"#{n.NoteNumber}")));
        if (!string.IsNullOrWhiteSpace(proposal?.ProposedBy))
            parts.Add(proposal.ProposedBy);
        return string.Join(" · ", parts);
    }

    /// <summary>The notes to open of a proposal: some of the ones that write it, and its card.</summary>
    public static List<AtlasNoteRefDto> Samples(GlossaryProposalDto proposal) =>
        (proposal?.Notes ?? new List<AtlasNoteRefDto>()).Take(MaxSamples).Append(proposal?.Card).Where(n => n != null)
            .GroupBy(n => n.NoteId).Select(g => g.First()).ToList();

    public static string Sample(AtlasNoteRefDto note) => $"#{note.NoteNumber} {note.Topic}";

    /// <summary>«Edit…» asks for the meaning of the term and its other ways; of another name of a card, only for what is missing.</summary>
    public static bool AsksMeaning(GlossaryProposalDto proposal) => proposal != null && (proposal.VariantOf == null || proposal.NeedsMeaning);

    public static bool AsksOthers(GlossaryProposalDto proposal) => AsksMeaning(proposal);

    /// <summary>The label of the meaning: of another name of a card, the meaning of the term.</summary>
    public static string MeaningLabelOf(GlossaryProposalDto proposal) =>
        proposal?.VariantOf == null ? MeaningLabel : string.Format(KntTexts.GlossaryProposalSection_Of, MeaningLabel, proposal.VariantOf);

    /// <summary>The fields of «Edit…» when it opens: as proposed.</summary>
    public static GlossaryTermInput Input(GlossaryProposalDto proposal) =>
        new(proposal?.Term ?? "", proposal?.Meaning ?? "", Others(proposal));

    /// <summary>What accepting with these fields asks for, or why it can't be (error).</summary>
    public static GlossaryProposalAcceptDto Request(GlossaryProposalDto proposal, GlossaryTermInput input, out string error)
    {
        var others = (input?.AlsoWrittenAs ?? "").Split(',').Select(GlossaryProposalRules.Clean).Where(v => v.Length > 0).ToList();
        error = GlossaryProposalRules.TermError(input?.Term);
        if (error == null && AsksMeaning(proposal) && GlossaryProposalRules.Meaning(input.Meaning).Length == 0)
            error = MeaningRequired(proposal.VariantOf ?? GlossaryProposalRules.Clean(input.Term));
        if (error == null && AsksOthers(proposal) && others.FirstOrDefault(v => GlossaryProposalRules.TermError(v) != null) is { } wrong)
            error = string.Format(KntTexts.GlossaryProposalSection_CanTBeAnotherWayOf, wrong, GlossaryProposalRules.TermError(wrong));
        if (error != null)
            return null;
        return new GlossaryProposalAcceptDto
        {
            Key = proposal.Key, Term = GlossaryProposalRules.Clean(input.Term),
            Meaning = AsksMeaning(proposal) ? GlossaryProposalRules.Meaning(input.Meaning) : null,
            AlsoWrittenAs = AsksOthers(proposal) ? others : null
        };
    }

    public static string MeaningRequired(string term) => string.Format(KntTexts.GlossaryProposalSection_NeedsAMeaningToBeAdded, term);

    /// <summary>What was done, in the line under the list.</summary>
    public static string Accepted(GlossaryProposalDto proposal, GlossaryProposalAcceptDto accepted)
    {
        var term = GlossaryProposalRules.Clean(accepted?.Term ?? proposal?.Term);
        return proposal?.VariantOf == null ? string.Format(KntTexts.GlossaryProposalSection_IsInTheGlossaryNow, term)
            : string.Format(KntTexts.GlossaryProposalSection_IsInTheGlossaryNowAs, term, proposal.VariantOf);
    }

    public static string Dismissed(GlossaryProposalDto proposal) =>
        string.Format(KntTexts.GlossaryProposalSection_DismissedTheAIDoesnTPropose, proposal?.Term);

    /// <summary>The one selected in a list read again: the same one or, if it was decided (index, its place), the one that took its place.</summary>
    public static GlossaryProposalDto Next(IReadOnlyList<GlossaryProposalDto> proposals, GlossaryProposalDto selected, int index)
    {
        if (selected == null || proposals == null || proposals.Count == 0)
            return null;
        return proposals.FirstOrDefault(p => p.Key == selected.Key) ?? proposals[Math.Clamp(index, 0, proposals.Count - 1)];
    }
}
