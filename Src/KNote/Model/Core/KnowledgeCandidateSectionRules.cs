using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// The block «Candidates» of the section «Knowledge base» and «Propose as knowledge card» of «Extract knowledge» (KNote Atlas, stage 5,
/// 5.5b, K12, K13), common to both apps: their texts, how a candidate is shown, and what accepting and proposing ask for.
/// </summary>
public static class KnowledgeCandidateSectionRules
{
    public const string Title = "Candidates";
    public const string Help = "Subjects that could have a card, found in the notes without the AI: terms of the glossary, names repeated in " +
        "many notes and groups of similar notes; and the ones people propose from an extraction. A ProjectManager accepts them (the card is " +
        "created), adds their notes to a card that exists, or dismisses them (they are not found again).";
    public const string Accept = "Accept…";
    public const string AcceptTitle = "Accept candidate";
    public const string Dismiss = "Dismiss";
    public const string OpenNote = "Open note";
    public const string OpenExtraction = "Open extraction";
    public const string None = "There are no candidates now.";
    public const string NeverDetected = "The notes were not looked at yet: the job «Knowledge base» does it once a day, when it is on.";

    public const string Propose = "Propose as knowledge card…";
    public const string ProposeTitle = "Propose as knowledge card";
    public const string ProposeHelp = "The subject of the card. The card would start from the notes this extraction read. A ProjectManager " +
        "decides it in «Knowledge base», among the candidates.";

    /// <summary>The line over the list: how many candidates and when the notes were last looked at.</summary>
    public static string Summary(KnowledgeCandidatesDto candidates)
    {
        if (candidates == null)
            return "";
        var count = candidates.Candidates?.Count ?? 0;
        var detected = candidates.DetectedDate is DateTime date
            ? $"last search {date:yyyy-MM-dd HH:mm}, {candidates.NotesRead:N0} notes read" : null;
        if (count == 0)
            return detected == null ? NeverDetected : $"{None} ({detected})";
        return $"{(count == 1 ? "1 candidate" : $"{count:N0} candidates")} · {detected ?? NeverDetected}";
    }

    /// <summary>Where a candidate comes from, in words: an extraction, with its note and who proposed it.</summary>
    public static string From(KnowledgeCandidateDto candidate) => candidate?.Source switch
    {
        EnumKnowledgeCandidateSource.Glossary => "Glossary",
        EnumKnowledgeCandidateSource.Name => "Repeated name",
        EnumKnowledgeCandidateSource.Similar => "Similar notes",
        EnumKnowledgeCandidateSource.Extraction => $"Extraction #{candidate.ExtractionNoteNumber}" +
            (string.IsNullOrWhiteSpace(candidate.ProposedBy) ? "" : $" ({candidate.ProposedBy})"),
        EnumKnowledgeCandidateSource.Assistant => "From the assistant" +
            (string.IsNullOrWhiteSpace(candidate.ProposedBy) ? "" : $" ({candidate.ProposedBy})"),
        _ => ""
    };

    /// <summary>The notes shown of a candidate, in one line.</summary>
    public static string Examples(KnowledgeCandidateDto candidate) => string.Join(" · ", Samples(candidate).Select(Sample));

    public static List<AtlasNoteRefDto> Samples(KnowledgeCandidateDto candidate) =>
        (candidate?.Samples ?? new List<AtlasNoteRefDto>()).Where(s => s != null).ToList();

    public static string Sample(AtlasNoteRefDto note) => $"#{note.NoteNumber} {KnowledgeRules.Name(note.Topic)}";

    /// <summary>The notes the card of a candidate would start from.</summary>
    public static string StartNotesText(KnowledgeCandidateDto candidate)
    {
        var start = Math.Min(candidate?.NoteIds?.Count ?? 0, KnowledgeCandidateRules.MaxStartNotes);
        var all = candidate?.Notes ?? 0;
        if (start == 0)
            return "It has no notes to start from: KNote searches them by the name of the card.";
        return (start >= all ? start == 1 ? "It starts from its note." : $"It starts from its {start} notes." : $"It starts from {start} of its {all:N0} notes.") +
            " When KNote writes it, it also searches the others by its name.";
    }

    public static string DismissQuestion(KnowledgeCandidateDto candidate) =>
        $"Dismiss «{candidate?.Name}»?\n\nKNote doesn't propose it again, and it can't be undone here. A card with that name can still be " +
        $"created with «{KnowledgeSectionRules.NewCardText}».";

    /// <summary>What «Accept…» gives, as it was written: the name and the classes of the card (as «New card…»), or why it can't be.</summary>
    public static KnowledgeCandidateAcceptDto AcceptRequest(KnowledgeCandidateDto candidate, string name, IEnumerable<string> checkedClasses,
        string otherClasses, IEnumerable<KnowledgeCardInfoDto> cards, out string error)
    {
        var card = KnowledgeSectionRules.NewCard(name, checkedClasses, otherClasses, null, cards, out error);
        return card == null ? null : new KnowledgeCandidateAcceptDto { Key = candidate?.Key, Name = card.Name, Classes = card.Classes };
    }

    /// <summary>The same candidate in a list read again, or null.</summary>
    public static KnowledgeCandidateDto Same(IEnumerable<KnowledgeCandidateDto> candidates, KnowledgeCandidateDto candidate) =>
        candidate == null ? null : (candidates ?? Enumerable.Empty<KnowledgeCandidateDto>()).FirstOrDefault(c => c.Key == candidate.Key);

    /// <summary>A saved extraction can be proposed if KNote can read what it read (its header).</summary>
    public static bool CanPropose(SavedExtractionDto extraction) => extraction?.Header != null;

    /// <summary>The name proposed for the card of an extraction: its first concept (its topic is usually a whole question), or its topic.</summary>
    public static string ProposedName(SavedExtractionDto extraction)
    {
        var concept = (extraction?.Header?.Concepts ?? new List<ExtractionConceptDto>()).Select(c => KnowledgeRules.Name(c?.Name)).FirstOrDefault(n => n.Length > 0);
        var name = concept ?? KnowledgeRules.Name(extraction?.Topic);
        return name.Length <= KnowledgeRules.MaxNameLength ? name : name[..KnowledgeRules.MaxNameLength].TrimEnd();
    }

    public static string Proposed(KnowledgeCandidateDto candidate) =>
        $"«{candidate?.Name}» proposed: a ProjectManager decides it in «Knowledge base».";
}
