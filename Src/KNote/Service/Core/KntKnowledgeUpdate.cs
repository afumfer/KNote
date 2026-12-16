using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.ServicesCommands;

namespace KNote.Service.Core;

/// <summary>
/// A card of the knowledge base brought up to date by parts (KNote Atlas, stage 5, K17), without the AI: what changed since it was
/// written (its sources changed by their fingerprints, deleted, the notes a person added, the new ones of its subject and «People's
/// notes»), only the notes changed and new read (of a long one changed, also the paragraphs changed since then, from the history) and what
/// the AI receives of the card (KnowledgeUpdateRules). Written whole instead (null) when it was never written, when more than half of its sources changed, or when a note
/// changed or new doesn't fit in what a card reads. With nothing changed, an error: the card is up to date (only «Rewrite» writes it again).
/// </summary>
internal static class KntKnowledgeUpdate
{
    public static async Task<KnowledgeCardPreparedDto> PrepareAsync(IKntService service, NoteDto note, KnowledgeCardInfoDto card,
        KnowledgeSettingsDto settings, CancellationToken cancellationToken, ResultBase result)
    {
        var header = card.Header;
        if (header?.Date == null || header.Sources == null || header.Sources.Count == 0)
            return null;
        var since = header.ReadSince.Value;
        var existing = await KntKnowledgeCommandsCommon.UsableNotesAsync(service, result);
        if (existing == null)
            return null;

        // Its sources: deleted, and changed by their fingerprints (only the ones with a change since it was written are read).
        var sources = header.Sources.GroupBy(s => s.NoteId).Select(g => g.First()).ToList();
        var deleted = sources.Where(s => !existing.Contains(s.NoteId)).ToList();
        var rows = await service.Repository.History.GetNotesChangedBetweenAsync(since, null);
        if (!rows.IsValid)
        {
            result.AddListErrorMessage(rows.ListErrorMessage);
            return null;
        }
        var rowsByNote = rows.Entity.GroupBy(r => r.EntityId).ToDictionary(g => g.Key, g => g.ToList());
        var changedSince = rowsByNote.Keys.Where(existing.Contains).ToHashSet();
        var current = await KntExtractionSources.SourcesAsync(service, sources.Select(s => s.NoteId).Where(existing.Contains), result);
        if (current == null)
            return null;
        var modified = current.ToDictionary(s => s.Key, s => s.Value.ModificationDateTime);
        var changed = new List<ExtractionHeaderSourceDto>();
        foreach (var noteId in KnowledgeMaintenanceRules.Candidates(card, changedSince, modified))
            if (current.TryGetValue(noteId, out var source) && await KntExtractionSources.HashAsync(service, source) != sources.First(s => s.NoteId == noteId).Hash)
                changed.Add(sources.First(s => s.NoteId == noteId));
        if (KnowledgeUpdateRules.WriteWhole(sources.Count, changed.Count + deleted.Count))
            return null;

        // The notes a person added («Add to a card…», 5.5c) not read yet.
        var addedIds = KnowledgeAddRules.Pending(header).Where(existing.Contains).ToList();
        var addedSources = addedIds.Count == 0 ? new() : await KntExtractionSources.SourcesAsync(service, addedIds, result);
        if (addedSources == null)
            return null;

        // The new notes of its subject: the ones its search finds, new or changed since it was written.
        var read = sources.Select(s => s.NoteId).ToHashSet();
        var concepts = await KntKnowledgeCommandsCommon.ConceptsAsync(service, card);
        var news = new List<ExtractionSourceDto>();
        if (changedSince.Any(id => !read.Contains(id)))
        {
            var found = await KntKnowledgeCommandsCommon.SearchAsync(service, card, settings, cancellationToken, result, searchOnly: true);
            if (found == null || !result.IsValid)
                return null;
            news = found.Sources.Where(s => s.Decision != EnumSelectionDecision.Out && !read.Contains(s.NoteId) && changedSince.Contains(s.NoteId)
                    && !addedSources.ContainsKey(s.NoteId))
                .GroupBy(s => s.NoteId).Select(g => g.First()).Take(settings.MaxSources).ToList();
        }
        var peopleNotesChanged = header.PeopleNotesHash != null && header.PeopleNotesHash != KnowledgeCard.PeopleNotesHash(note.Description);
        if (changed.Count == 0 && deleted.Count == 0 && news.Count == 0 && addedSources.Count == 0 && !peopleNotesChanged)
        {
            // Nothing to bring up to date: nothing is written (only «Rewrite» writes it again, from all its notes).
            result.AddErrorMessage(KntKnowledgeTexts.UpToDate(card.Name, header.Date.Value));
            return null;
        }

        // The notes changed (with their text when it was written, to read what changed) and the new ones.
        var before = new Dictionary<Guid, string>();
        foreach (var source in changed)
            if (rowsByNote.TryGetValue(source.NoteId, out var noteRows) && await KntExtractionSources.TextAtAsync(service, noteRows, since) is string text)
                before[source.NoteId] = text;
        var toRead = changed.Select(s => new ExtractionSourceDto
        {
            NoteId = s.NoteId, NoteNumber = s.NoteNumber, Topic = current[s.NoteId].Topic, Concept = concepts.FirstOrDefault()?.Name,
            Reason = EnumExtractionReason.Changed, IsDirect = true, Score = 1, Decision = EnumSelectionDecision.In
        }).Concat(addedIds.Where(addedSources.ContainsKey).Select(id => new ExtractionSourceDto
        {
            NoteId = id, NoteNumber = addedSources[id].NoteNumber, Topic = addedSources[id].Topic, Concept = concepts.FirstOrDefault()?.Name,
            Reason = EnumExtractionReason.Start, IsDirect = true, Score = 1, Decision = EnumSelectionDecision.In
        })).Concat(news).ToList();
        var prepared = await KntExtractionSources.ReadNotesAsync(service, toRead, KntKnowledgeCommandsCommon.Terms(concepts), before, cancellationToken, result);
        if (prepared == null)
            return null;
        if (prepared.Notes.Count < toRead.Count)
            return null;
        prepared.Concepts = concepts;

        // What the AI receives of the card as it is.
        var mark = prepared.CitationMark;
        var numbers = sources.ToDictionary(s => s.NoteId, s => s.NoteNumber);
        var changedIds = changed.Select(s => s.NoteId).ToHashSet();
        var deletedIds = deleted.Select(s => s.NoteId).ToHashSet();
        var facts = KnowledgeUpdateRules.Facts(note.Description, changedIds, deletedIds, numbers, mark);
        var contradictions = KnowledgeUpdateRules.Contradictions(note.Description, changed.Select(s => s.NoteNumber).ToHashSet(),
            deleted.Select(s => s.NoteNumber).ToHashSet(), mark);
        var update = new KnowledgeCardUpdateDto
        {
            Since = header.Date.Value,
            Changed = changedIds.ToList(),
            New = addedSources.Keys.Concat(news.Select(s => s.NoteId)).ToList(),
            Added = addedSources.Keys.ToList(),
            Deleted = deletedIds.ToList(),
            Unchanged = sources.Where(s => existing.Contains(s.NoteId) && !changedIds.Contains(s.NoteId)).ToList(),
            CurrentState = KnowledgeUpdateRules.Part(note.Description, KnowledgeCard.CurrentStateHeading),
            KeptFacts = string.Join("\n", facts.Kept.Select(KnowledgeCard.WithoutMarks)),
            FactsToReview = string.Join("\n", facts.ToReview),
            Timeline = KnowledgeUpdateRules.Part(note.Description, KnowledgeCard.TimelineHeading),
            OpenQuestions = KnowledgeUpdateRules.Part(note.Description, KnowledgeCard.OpenQuestionsHeading),
            KeptContradictions = string.Join("\n", contradictions.Kept.Select(KnowledgeCard.WithoutMarks)),
            ContradictionsToReview = string.Join("\n", contradictions.ToReview)
        };
        return new KnowledgeCardPreparedDto
        {
            Card = card,
            Settings = settings,
            PeopleNotes = KnowledgeCard.PeopleNotesText(note.Description),
            Sources = prepared,
            Update = update
        };
    }
}
