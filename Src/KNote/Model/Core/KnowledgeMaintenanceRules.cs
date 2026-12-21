using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The maintenance of the knowledge base (KNote Atlas, stage 5, K14, K16, K19), without the AI: which cards it takes and in what order,
/// why each one is due, and the line of its run in the panel of the jobs. A card edited by hand (K7) or archived (K19) is never taken; one
/// never written is taken first; a written one, when a source was deleted or changed (its fingerprint, not its date: saving it without
/// changing anything does not count), when «People's notes» changed, or when the search of the card finds notes new or changed since it
/// was written. With no source left, it is archived (without the AI).
/// </summary>
public static class KnowledgeMaintenanceRules
{
    /// <summary>The cards in the order the maintenance looks at them: the ones never written first (by number), then the oldest written; the ones
    /// of last (they failed before), after all the others.</summary>
    public static List<KnowledgeCardInfoDto> Ordered(IEnumerable<KnowledgeCardInfoDto> cards, IEnumerable<Guid> skip = null, IEnumerable<Guid> last = null)
    {
        var skipped = (skip ?? Enumerable.Empty<Guid>()).ToHashSet();
        var failed = (last ?? Enumerable.Empty<Guid>()).ToHashSet();
        return (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>())
            .Where(c => c != null && !c.IsArchived && !c.EditedByHand && c.Header != null && !skipped.Contains(c.NoteId))
            .OrderBy(c => failed.Contains(c.NoteId))
            .ThenBy(c => c.IsWritten)
            .ThenBy(c => c.Header.Date ?? DateTime.MinValue)
            .ThenBy(c => c.NoteNumber)
            .ToList();
    }

    /// <summary>The notes of a written card that could have changed since: the ones of its sources with a change since it was written.</summary>
    public static List<Guid> Candidates(KnowledgeCardInfoDto card, IReadOnlySet<Guid> changedSince, IReadOnlyDictionary<Guid, DateTime> modified)
    {
        var date = card?.Header?.ReadSince ?? DateTime.MinValue;
        return (card?.Header?.Sources ?? new List<ExtractionHeaderSourceDto>())
            .Where(s => changedSince?.Contains(s.NoteId) == true || (modified != null && modified.TryGetValue(s.NoteId, out var at) && at > date))
            .Select(s => s.NoteId).Distinct().ToList();
    }

    /// <summary>
    /// Why a card is due without searching (K16 1, 2 and 4; K19): never written; no source left (to archive); a source deleted; a source
    /// whose fingerprint is not the one it was read with (current: the fingerprints of its candidates now); notes a person added not read
    /// yet (5.5c); «People's notes» changed (a card of 5.3a, without its fingerprint, not). None: only the search can say whether there are
    /// new notes.
    /// </summary>
    public static KnowledgeCardDueDto Due(KnowledgeCardInfoDto card, IReadOnlySet<Guid> existing, IReadOnlyDictionary<Guid, string> current,
        string peopleNotesHash)
    {
        var due = new KnowledgeCardDueDto { Card = card, Reason = EnumKnowledgeDueReason.None };
        if (card?.Header == null)
            return due;
        if (!card.IsWritten)
        {
            due.Reason = EnumKnowledgeDueReason.NotWritten;
            return due;
        }
        var sources = card.Header.Sources ?? new List<ExtractionHeaderSourceDto>();
        var deleted = sources.Where(s => existing?.Contains(s.NoteId) != true).ToList();
        if (sources.Count > 0 && deleted.Count == sources.Count)
        {
            due.Reason = EnumKnowledgeDueReason.Archived;
            due.Notes = deleted.Select(s => s.NoteNumber).ToList();
            return due;
        }
        if (deleted.Count > 0)
        {
            due.Reason = EnumKnowledgeDueReason.SourceDeleted;
            due.Notes = deleted.Select(s => s.NoteNumber).ToList();
            return due;
        }
        var changed = sources.Where(s => current != null && current.TryGetValue(s.NoteId, out var hash) && hash != s.Hash).ToList();
        if (changed.Count > 0)
        {
            due.Reason = EnumKnowledgeDueReason.SourceChanged;
            due.Notes = changed.Select(s => s.NoteNumber).ToList();
            return due;
        }
        if (KnowledgeAddRules.Pending(card.Header).Any(id => existing?.Contains(id) == true))
        {
            due.Reason = EnumKnowledgeDueReason.NotesAdded;
            return due;
        }
        if (card.Header.PeopleNotesHash != null && peopleNotesHash != null && card.Header.PeopleNotesHash != peopleNotesHash)
            due.Reason = EnumKnowledgeDueReason.PeopleNotesChanged;
        return due;
    }

    /// <summary>
    /// K16 3: the notes the search of the card finds that are new for it: not among the ones it read, not left out as noise, and new or
    /// changed since it was written (changedSince). Their numbers.
    /// </summary>
    public static List<int> NewNotes(KnowledgeCardInfoDto card, IEnumerable<ExtractionSourceDto> found, IReadOnlySet<Guid> changedSince)
    {
        var read = (card?.Header?.Sources ?? new List<ExtractionHeaderSourceDto>()).Select(s => s.NoteId).ToHashSet();
        return (found ?? Enumerable.Empty<ExtractionSourceDto>())
            .Where(s => s.Decision != EnumSelectionDecision.Out && !read.Contains(s.NoteId) && changedSince?.Contains(s.NoteId) == true)
            .Select(s => s.NoteNumber).Distinct().ToList();
    }

    /// <summary>The line of a run in the panel of the jobs: «2 cards written · 1 updated · 1 archived · 1 failed».</summary>
    public static string Outcome(int written, int updated, int archived, int failed, int newCandidates = 0)
    {
        var parts = new List<string>();
        if (written > 0)
            parts.Add(Count(written, KntTexts.KnowledgeMaintenance_WrittenOne, KntTexts.KnowledgeMaintenance_WrittenMany));
        if (updated > 0)
            parts.Add(parts.Count > 0 ? string.Format(KntTexts.KnowledgeMaintenance_Updated, updated)
                : Count(updated, KntTexts.KnowledgeMaintenance_UpdatedOne, KntTexts.KnowledgeMaintenance_UpdatedMany));
        if (archived > 0)
            parts.Add(parts.Count > 0 ? string.Format(KntTexts.KnowledgeMaintenance_Archived, archived)
                : Count(archived, KntTexts.KnowledgeMaintenance_ArchivedOne, KntTexts.KnowledgeMaintenance_ArchivedMany));
        if (failed > 0)
            parts.Add(parts.Count > 0 ? string.Format(KntTexts.KnowledgeMaintenance_Failed, failed)
                : Count(failed, KntTexts.KnowledgeMaintenance_FailedOne, KntTexts.KnowledgeMaintenance_FailedMany));
        if (KnowledgeCandidateRules.Outcome(newCandidates) is string candidates)
            parts.Add(candidates);
        return string.Join(" · ", parts);

        static string Count(int count, string one, string many) => count == 1 ? one : string.Format(many, count);
    }

    /// <summary>Why a card was taken, for the log and the history.</summary>
    public static string Reason(KnowledgeCardDueDto due, string mark = NoteCitationLinker.DefaultMark)
    {
        var notes = string.Join(", ", (due?.Notes ?? new List<int>()).Select(n => $"{mark}{n}"));
        return due?.Reason switch
        {
            EnumKnowledgeDueReason.NotWritten => "never written",
            EnumKnowledgeDueReason.SourceDeleted => $"sources deleted: {notes}",
            EnumKnowledgeDueReason.SourceChanged => $"sources changed: {notes}",
            EnumKnowledgeDueReason.PeopleNotesChanged => "«People's notes» changed",
            EnumKnowledgeDueReason.NewNotes => $"new notes of the subject: {notes}",
            EnumKnowledgeDueReason.NotesAdded => $"notes added by a person: {KnowledgeAddRules.Pending(due.Card?.Header).Count}",
            EnumKnowledgeDueReason.Archived => "no source left: archived",
            _ => "nothing changed"
        };
    }
}
