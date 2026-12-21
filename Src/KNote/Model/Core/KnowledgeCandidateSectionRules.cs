using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The block «Candidates» of the section «Knowledge base» and «Propose as knowledge card» of «Extract knowledge» (KNote Atlas, stage 5,
/// 5.5b, K12, K13), common to both apps: their texts, how a candidate is shown, and what accepting and proposing ask for.
/// </summary>
public static class KnowledgeCandidateSectionRules
{
    public static string Title => KntTexts.KnowledgeCandidateSection_Candidates;
    public static string Help => KntTexts.KnowledgeCandidateSection_SubjectsThatCouldHaveACard;
    public static string Accept => KntTexts.KnowledgeCandidateSection_Accept;
    public static string AcceptTitle => KntTexts.KnowledgeCandidateSection_AcceptCandidate;
    public static string Dismiss => KntTexts.KnowledgeCandidateSection_Dismiss;
    public static string OpenNote => KntTexts.KnowledgeCandidateSection_OpenNote;
    public static string OpenExtraction => KntTexts.KnowledgeCandidateSection_OpenExtraction;
    public static string None => KntTexts.KnowledgeCandidateSection_ThereAreNoCandidatesNow;
    public static string NeverDetected => KntTexts.KnowledgeCandidateSection_TheNotesWereNotLookedAt;

    public static string Propose => KntTexts.KnowledgeCandidateSection_ProposeAsKnowledgeCard;
    public static string ProposeTitle => KntTexts.KnowledgeCandidateSection_ProposeAsKnowledgeCard2;
    public static string ProposeHelp => KntTexts.KnowledgeCandidateSection_TheSubjectOfTheCardThe;

    /// <summary>The line over the list: how many candidates and when the notes were last looked at.</summary>
    public static string Summary(KnowledgeCandidatesDto candidates)
    {
        if (candidates == null)
            return "";
        var count = candidates.Candidates?.Count ?? 0;
        var detected = candidates.DetectedDate is DateTime date
            ? string.Format(KntTexts.KnowledgeCandidateSection_LastSearchNotesRead, date, candidates.NotesRead) : null;
        if (count == 0)
            return detected == null ? NeverDetected : $"{None} ({detected})";
        return $"{(count == 1 ? KntTexts.KnowledgeCandidateSection_CountOne : string.Format(KntTexts.KnowledgeCandidateSection_CountMany, count))} · {detected ?? NeverDetected}";
    }

    /// <summary>Where a candidate comes from, in words: an extraction, with its note and who proposed it.</summary>
    public static string From(KnowledgeCandidateDto candidate) => candidate?.Source switch
    {
        EnumKnowledgeCandidateSource.Glossary => KntTexts.KnowledgeCandidateSection_Glossary,
        EnumKnowledgeCandidateSource.Name => KntTexts.KnowledgeCandidateSection_RepeatedName,
        EnumKnowledgeCandidateSource.Similar => KntTexts.KnowledgeCandidateSection_SimilarNotes,
        EnumKnowledgeCandidateSource.Extraction => string.Format(KntTexts.KnowledgeCandidateSection_Extraction, candidate.ExtractionNoteNumber) +
            (string.IsNullOrWhiteSpace(candidate.ProposedBy) ? "" : $" ({candidate.ProposedBy})"),
        EnumKnowledgeCandidateSource.Assistant => KntTexts.KnowledgeCandidateSection_FromTheAssistant +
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
            return KntTexts.KnowledgeCandidateSection_ItHasNoNotesToStart;
        return (start >= all ? start == 1 ? KntTexts.KnowledgeCandidateSection_ItStartsFromItsNote : string.Format(KntTexts.KnowledgeCandidateSection_ItStartsFromItsNotes, start) : string.Format(KntTexts.KnowledgeCandidateSection_ItStartsFromOfItsNotes, start, all)) +
            KntTexts.KnowledgeCandidateSection_WhenKNoteWritesItItAlso;
    }

    public static string DismissQuestion(KnowledgeCandidateDto candidate) =>
        string.Format(KntTexts.KnowledgeCandidateSection_DismissKNoteDoesnTProposeIt, candidate?.Name, KnowledgeSectionRules.NewCardText);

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
        string.Format(KntTexts.KnowledgeCandidateSection_ProposedAProjectManagerDecidesItIn, candidate?.Name);
}
