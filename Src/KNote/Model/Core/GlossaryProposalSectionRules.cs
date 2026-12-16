using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>What a person writes in «Edit…» of a proposed term, as it was written (the other ways, separated by commas).</summary>
public sealed record GlossaryTermInput(string Term, string Meaning, string AlsoWrittenAs);

/// <summary>
/// «Proposed terms» of the glossary in «AI personalization» (KNote Atlas, stage 5, 5.6b, K23), common to both apps: their texts, how a
/// proposal is shown, what «Edit…» asks for and what accepting it gives.
/// </summary>
public static class GlossaryProposalSectionRules
{
    public const string Title = "Proposed terms";
    public const string Help = "Terms the AI found in the notes while it wrote the knowledge cards, and other names of a card proposed by people. " +
        "Nothing goes into the glossary until a ProjectManager accepts it; a term dismissed is not proposed again.";
    public const string None = "There are no proposed terms now.";
    public const string Accept = "Accept";
    public const string Edit = "Edit…";
    public const string EditTitle = "Edit and accept";
    public const string Dismiss = "Dismiss";
    public const string OpenNote = "Open note";
    public const string DecideAction = "Deciding the proposed terms";

    public const string TermLabel = "Term";
    public const string VariantLabel = "Other way of writing it";
    public const string MeaningLabel = "Meaning";
    public const string OthersLabel = "Also written as";
    public const string OthersHelp = "Separated by commas.";

    // The notes shown of a proposal, besides its card.
    private const int MaxSamples = 3;

    /// <summary>The title with how many there are.</summary>
    public static string TitleWith(IReadOnlyCollection<GlossaryProposalDto> proposals) =>
        proposals?.Count > 0 ? $"{Title} ({proposals.Count:N0})" : Title;

    /// <summary>The meaning in the list; of another name of a card, the term it goes with.</summary>
    public static string What(GlossaryProposalDto proposal) => proposal?.VariantOf == null ? proposal?.Meaning ?? ""
        : $"Another way of writing «{proposal.VariantOf}»" + (proposal.NeedsMeaning ? ", that is not in the glossary yet: it needs a meaning" : "");

    public static string Others(GlossaryProposalDto proposal) => string.Join(", ", proposal?.AlsoWrittenAs ?? new List<string>());

    /// <summary>Where it comes from: the card, the notes that write it and, if a person proposed it, who.</summary>
    public static string From(GlossaryProposalDto proposal)
    {
        var parts = new List<string>();
        if (proposal?.Card != null)
            parts.Add($"Card «{proposal.Card.Topic}»");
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
        proposal?.VariantOf == null ? MeaningLabel : $"{MeaningLabel} of «{proposal.VariantOf}»";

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
            error = $"«{wrong}» can't be another way of writing it. {GlossaryProposalRules.TermError(wrong)}";
        if (error != null)
            return null;
        return new GlossaryProposalAcceptDto
        {
            Key = proposal.Key, Term = GlossaryProposalRules.Clean(input.Term),
            Meaning = AsksMeaning(proposal) ? GlossaryProposalRules.Meaning(input.Meaning) : null,
            AlsoWrittenAs = AsksOthers(proposal) ? others : null
        };
    }

    public static string MeaningRequired(string term) => $"«{term}» needs a meaning to be added to the glossary.";

    /// <summary>What was done, in the line under the list.</summary>
    public static string Accepted(GlossaryProposalDto proposal, GlossaryProposalAcceptDto accepted)
    {
        var term = GlossaryProposalRules.Clean(accepted?.Term ?? proposal?.Term);
        return proposal?.VariantOf == null ? $"«{term}» is in the glossary now."
            : $"«{term}» is in the glossary now, as another way of writing «{proposal.VariantOf}».";
    }

    public static string Dismissed(GlossaryProposalDto proposal) =>
        $"«{proposal?.Term}» dismissed: the AI doesn't propose it again. It can still be written in the note of the glossary.";

    /// <summary>The one selected in a list read again: the same one or, if it was decided (index, its place), the one that took its place.</summary>
    public static GlossaryProposalDto Next(IReadOnlyList<GlossaryProposalDto> proposals, GlossaryProposalDto selected, int index)
    {
        if (selected == null || proposals == null || proposals.Count == 0)
            return null;
        return proposals.FirstOrDefault(p => p.Key == selected.Key) ?? proposals[Math.Clamp(index, 0, proposals.Count - 1)];
    }
}
