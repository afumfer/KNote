using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Service.Core;

/// <summary>
/// The notes of an extraction of knowledge and what the AI reads of them (KNote Atlas, stage 5, K26), without the AI: of each concept
/// given, the notes found by meaning (the phrases, in the semantic index) and by words (the search of always, in the text, the tasks
/// and the resources), within the folder and the period asked for; from the first ones of each concept, one level out, wherever they
/// are: the relations of the people, the suggested ones and the notes cited in their text (ExtractionSourceRules). Each one decided by
/// the selection of the summaries (noise policy, tags, corrections and answers of «Note relevance», signals): KNote's own notes only
/// counted. Of the ones read: their data, the path of their folder, their cleaned text, all their tasks, the descriptions of their
/// resources and the fragments of their documents about the concepts. Nothing is written.
/// </summary>
internal static class KntExtractionSources
{
    // The «period» of the reading of notes by their ids only (GetSelectionSourcesAsync from == to: no note of a period).
    private static readonly DateTime NoPeriod = new(2000, 1, 1);
    // The notes found by a keyword whose words are checked at a time (KeywordsAsync).
    private const int KeywordCheckPage = 50;

    // maxSources: the most notes read (a card of the knowledge base reads fewer, K36); startNoteIds: the notes a card starts from (K4),
    // found and read before any other, and widened from as the first ones of a concept.
    // cardTerms: a card of the knowledge base (KnowledgeReadingRules): the notes found only by words last, of each note its beginning and the
    // paragraphs that name these terms, and at most PerCard characters in all.
    // searchOnly: only the search, the notes found decided and the ones to read marked, without reading them (the maintenance of the cards).
    public static async Task<ExtractionPreparedDto> PrepareAsync(IKntService service, ExtractionRequestDto request,
        CancellationToken cancellationToken, ResultBase result, int maxSources = ExtractionSourceRules.MaxSources, IReadOnlyList<Guid> startNoteIds = null,
        IReadOnlyList<string> cardTerms = null, bool searchOnly = false)
    {
        var concepts = request.Concepts.Where(c => !string.IsNullOrWhiteSpace(c?.Name)).Take(ExtractionPlanRules.MaxConcepts).ToList();
        var prepared = new ExtractionPreparedDto { Concepts = concepts, CitationMark = await KntCitationMark.ReadAsync(service) };

        var classifications = await service.Repository.Notes.GetClassificationsAsync();
        if (!classifications.IsValid)
        {
            result.AddListErrorMessage(classifications.ListErrorMessage);
            return null;
        }
        var notes = classifications.Entity.GroupBy(n => n.NoteId).ToDictionary(g => g.Key, g => g.First());
        var byNumber = notes.Values.GroupBy(n => n.NoteNumber).ToDictionary(g => g.Key, g => g.First().NoteId);
        var context = await KntNoisePolicy.LoadContextAsync(service);
        bool IsKNotes(Guid noteId) => notes.TryGetValue(noteId, out var n)
            && (context.KNoteFolderIds.Contains(n.FolderId) || (n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)));

        var resFolders = await service.Repository.Folders.GetAllAsync();
        var folders = (resFolders.IsValid ? resFolders.Entity : null) ?? new List<FolderInfoDto>();
        var scope = await ScopeAsync(service, request, notes, folders, result);
        if (scope == null)
            return null;

        // The searches of each concept.
        var meaning = await MeaningAsync(service, request, concepts, scope, prepared, cancellationToken);
        // The data and the text of the notes, read once: by the search by words and by what comes after.
        var sources = new Dictionary<Guid, NoteSelectionSourceDto>();
        var partsTexts = new Dictionary<Guid, string>();
        var found = new List<ExtractionSourceRules.Found>();
        var widenFrom = new List<ExtractionSourceRules.Found>();
        var kNoteFound = new HashSet<Guid>();
        foreach (var concept in concepts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var byMeaning = meaning.GetValueOrDefault(concept.Name) ?? new List<(Guid, float)>();
            var byWords = await KeywordsAsync(service, concept, scope, sources, partsTexts, IsKNotes, result);
            if (byWords == null)
                return null;
            kNoteFound.UnionWith(byMeaning.Select(m => m.Item1).Concat(byWords.Select(k => k.Item1)).Where(IsKNotes));
            var ofConcept = ExtractionSourceRules.OfConcept(concept.Name, byMeaning.Where(m => !IsKNotes(m.Item1)),
                byWords.Where(k => !IsKNotes(k.Item1)));
            found.AddRange(ofConcept);
            widenFrom.AddRange(ExtractionSourceRules.WidenFrom(ofConcept));
        }

        // The notes a card starts from, of its first concept.
        foreach (var startId in (startNoteIds ?? new List<Guid>()).Distinct().Where(id => notes.ContainsKey(id) && !IsKNotes(id) && scope.Contains(id)))
        {
            var start = new ExtractionSourceRules.Found(startId, concepts.FirstOrDefault()?.Name, EnumExtractionReason.Start, ExtractionSourceRules.StartScore);
            found.Add(start);
            widenFrom.Add(start);
        }

        // One level out from the first ones of each concept (each note read once, the best way it was found).
        if (!await LoadAsync(service, widenFrom.Select(f => f.NoteId), sources, result))
            return null;
        var kNoteTypeIds = await KntRelationTypes.KNoteTypeIdsAsync(service);
        var suggestedTypeIds = await KntRelationTypes.SuggestedTypeIdsAsync(service);
        foreach (var from in widenFrom.GroupBy(f => f.NoteId).Select(g => g.OrderByDescending(f => f.Score).First()))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var widened = await WidenAsync(service, from, sources.GetValueOrDefault(from.NoteId), byNumber, kNoteTypeIds, suggestedTypeIds,
                prepared.CitationMark, result);
            if (widened == null)
                return null;
            found.AddRange(widened.Where(w => notes.ContainsKey(w.NoteId) && !IsKNotes(w.NoteId)));
        }

        var merged = ExtractionSourceRules.Merge(found, notes.ToDictionary(n => n.Key, n => n.Value.NoteNumber));
        prepared.KNoteNotes = kNoteFound.Count;
        if (!await LoadAsync(service, merged.Select(f => f.NoteId), sources, result))
            return null;
        merged = merged.Where(f => sources.ContainsKey(f.NoteId)).ToList();

        // Each one decided as in the summaries (the citations counted between the notes found).
        var policy = context.Clean(await KntNoisePolicy.ReadAsync(service));
        var (keptCorrections, keptAnswers, _) = await KntRelevanceNotes.ReadAsync(service, result);
        if (!result.IsValid)
            return null;
        var corrections = keptCorrections.ToDictionary(c => c.NoteId);
        var answers = keptAnswers.ToDictionary(a => a.NoteId);
        var texts = merged.ToDictionary(f => f.NoteId, f => KntNoteSelection.ReadingText(service, sources[f.NoteId].ContentType, sources[f.NoteId].Description));
        var citedBy = new Dictionary<int, int>();
        foreach (var f in merged)
            foreach (var number in NoteCitationLinker.CitedNumbers(texts[f.NoteId], prepared.CitationMark).Where(n => n != sources[f.NoteId].NoteNumber).Distinct())
                citedBy[number] = citedBy.GetValueOrDefault(number) + 1;

        var folderNames = folders.ToDictionary(f => f.FolderId, f => f.Name);
        foreach (var f in merged)
        {
            var source = sources[f.NoteId];
            var noise = NoiseRules.Classify(new NoteClassificationDto
            {
                NoteId = source.NoteId, NoteNumber = source.NoteNumber, FolderId = source.FolderId, NoteTypeId = source.NoteTypeId, Tags = source.Tags
            }, policy, context.KNoteNoteTypeIds, context.KNoteFolderIds);
            if (noise == EnumNoiseReason.KNoteNote)
                continue;
            var decided = new NoteSelectionDto { NoteId = source.NoteId, NoteNumber = source.NoteNumber, Topic = source.Topic };
            decided.ContentHash = NoteRelevanceRules.ContentHash(source.Topic, texts[f.NoteId]);
            var answer = answers.GetValueOrDefault(source.NoteId);
            NoteRelevanceRules.Decide(decided, noise, NoteRelevanceRules.SignalsOf(source, texts[f.NoteId], citedBy.GetValueOrDefault(source.NoteNumber)),
                corrections.GetValueOrDefault(source.NoteId), answer?.ContentHash == decided.ContentHash ? answer : null);
            prepared.Sources.Add(new ExtractionSourceDto
            {
                NoteId = source.NoteId, NoteNumber = source.NoteNumber, Topic = source.Topic, FolderName = folderNames.GetValueOrDefault(source.FolderId),
                Concept = f.Concept, Reason = f.Reason, IsDirect = f.IsDirect, Similarity = f.Similarity, Keyword = f.Keyword,
                FromNoteNumber = f.FromNoteId is Guid fromId && notes.TryGetValue(fromId, out var fromNote) ? fromNote.NoteNumber : null,
                RelationType = f.RelationType, Score = f.Score, Decision = decided.Decision, SelectionReason = decided.Reason
            });
        }
        if (cardTerms != null)
            prepared.Sources = KnowledgeReadingRules.Ordered(prepared.Sources);
        prepared.OverTheLimit = ExtractionSourceRules.Include(prepared.Sources, request.SourceNoteIds?.ToHashSet(), maxSources);
        prepared.ConceptsWithoutSources = ExtractionSourceRules.WithoutSources(concepts, prepared.Sources);
        if (searchOnly)
            return prepared;

        if (!await ReadAsync(service, prepared, sources, texts, meaning, cancellationToken, result, cardTerms))
            return null;
        return prepared;
    }

    // The notes the searches can find: all, or the ones of the folder and its subfolders, and the ones of the period (modified in it, with
    // task activity in it or changed in it according to the history, as the selection of the summaries). Null: an error.
    private static async Task<HashSet<Guid>> ScopeAsync(IKntService service, ExtractionRequestDto request, Dictionary<Guid, NoteClassificationDto> notes,
        List<FolderInfoDto> folders, ResultBase result)
    {
        var scope = notes.Keys.ToHashSet();
        if (request.SearchFolderId is Guid folderId)
        {
            var subtree = KntNoteSelection.Subtree(folders, folderId);
            scope.RemoveWhere(id => !subtree.Contains(notes[id].FolderId));
        }
        if (request.From == null && request.To == null)
            return scope;

        var from = request.From?.Date ?? NoteSelectionRequestDto.Beginning;
        // Without an end, until today (or its start, if it is later: nothing found).
        var to = (request.To?.Date ?? (from > DateTime.Today ? from : DateTime.Today)).AddDays(1);
        if (to <= from)
        {
            result.AddErrorMessage(KntNoteSelection.PeriodError);
            return null;
        }
        var changed = await service.Repository.History.GetNotesChangedBetweenAsync(from, to);
        if (!changed.IsValid)
        {
            result.AddListErrorMessage(changed.ListErrorMessage);
            return null;
        }
        var inPeriod = await service.Repository.Notes.GetSelectionSourcesAsync(from, to, changed.Entity.Select(r => r.EntityId).Distinct().ToList());
        if (!inPeriod.IsValid)
        {
            result.AddListErrorMessage(inPeriod.ListErrorMessage);
            return null;
        }
        scope.IntersectWith(inPeriod.Entity.Select(s => s.NoteId));
        return scope;
    }

    private sealed class Meaning : Dictionary<string, List<(Guid, float)>>
    {
        // The vectors of the phrases of all the concepts, for the fragments of the documents read; none without the index.
        public List<float[]> Vectors { get; } = new();
        public KntSemanticIndexCache.Snapshot Snapshot { get; set; }
    }

    // The notes of each concept by meaning: of each phrase, the ones from MinSimilarity; a note, with its best similarity. Without the
    // index (or its model), none: only by words, and it is said (MeaningNotUsed).
    private static async Task<Meaning> MeaningAsync(IKntService service, ExtractionRequestDto request, IReadOnlyList<ExtractionConceptDto> concepts,
        HashSet<Guid> scope, ExtractionPreparedDto prepared, CancellationToken cancellationToken)
    {
        var meaning = new Meaning();
        var opening = new Result();
        var index = await KntSemanticSearcher.OpenAsync(service, opening);
        if (index == null)
        {
            prepared.MeaningNotUsed = opening.ErrorMessage;
            return meaning;
        }
        (prepared.IndexBeingUpdated, prepared.IndexMaintainedBy) = await KntSemanticSearcher.RequestRefreshAsync(service, index, request.BringIndexUpToDate);
        meaning.Snapshot = await KntSemanticSearcher.VectorsAsync(service, index, cancellationToken);
        foreach (var concept in concepts)
        {
            var best = new Dictionary<Guid, float>();
            foreach (var phrase in concept.Phrases.Where(p => !string.IsNullOrWhiteSpace(p)).DefaultIfEmpty(concept.Name))
            {
                float[] query;
                try
                {
                    query = await KntQueryVectorCache.GetAsync(index.Generator, SemanticSearchRules.QueryText(index.Models.QueryInstruction, phrase),
                        index.Models.EmbeddingDimensions, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    prepared.MeaningNotUsed = $"The model {index.Models.EmbeddingModel} could not calculate the vector of «{phrase}»: {ex.Message}";
                    meaning.Clear();
                    meaning.Vectors.Clear();
                    meaning.Snapshot = null;
                    return meaning;
                }
                meaning.Vectors.Add(query);
                foreach (var match in SemanticSearchRules.Rank(meaning.Snapshot.Chunks, query, ExtractionSourceRules.MinSimilarity, scope.Contains))
                    if (!best.TryGetValue(match.NoteId, out var similarity) || match.Similarity > similarity)
                        best[match.NoteId] = match.Similarity;
            }
            meaning[concept.Name] = best.OrderByDescending(b => b.Value).ThenBy(b => b.Key).Select(b => (b.Key, b.Value)).ToList();
        }
        return meaning;
    }

    // The notes of a concept by words: each keyword searched as always (in the topic, the text, the tasks and the resources; one of several
    // words as a phrase), and kept only where it is as whole words (6.2: «Apolo» is not «apology»); the ones that have more keywords first, then
    // the most recently modified. Null: an error.
    private static async Task<List<(Guid, string)>> KeywordsAsync(IKntService service, ExtractionConceptDto concept, HashSet<Guid> scope,
        Dictionary<Guid, NoteSelectionSourceDto> sources, Dictionary<Guid, string> partsTexts, Func<Guid, bool> isKNotes, ResultBase result)
    {
        var matches = new Dictionary<Guid, (string Keyword, int Count, DateTime Modified)>();
        foreach (var keyword in (concept.Keywords ?? new List<string>()).Where(k => !string.IsNullOrWhiteSpace(k)))
        {
            var search = ExtractionSourceRules.KeywordSearch(keyword);
            if (search == null)
                continue;
            var found = await service.Notes.GetSearchMinimalAsync(new NotesSearchDto
            {
                TextSearch = search, SearchInDescription = true, SearchInNoteTasks = true, SearchInResources = true
            });
            if (!found.IsValid)
            {
                result.AddListErrorMessage(found.ListErrorMessage);
                return null;
            }
            // Checked from the most recently modified, by pages, until MaxPerSearch of this keyword are kept (KNote's own notes not
            // counted): a word that many notes have doesn't read the whole repository.
            var inScope = found.Entity.Where(n => scope.Contains(n.NoteId))
                .OrderByDescending(n => n.ModificationDateTime).ThenBy(n => n.NoteId).ToList();
            var kept = 0;
            foreach (var page in inScope.Chunk(KeywordCheckPage))
            {
                if (kept >= ExtractionSourceRules.MaxPerSearch)
                    break;
                if (!await LoadAsync(service, page.Select(n => n.NoteId), sources, result))
                    return null;
                foreach (var note in page)
                {
                    if (!await HasTheWordsAsync(service, note.NoteId, keyword, sources, partsTexts))
                        continue;
                    matches[note.NoteId] = matches.TryGetValue(note.NoteId, out var match)
                        ? (match.Keyword, match.Count + 1, match.Modified)
                        : (keyword.Trim(), 1, note.ModificationDateTime);
                    if (!isKNotes(note.NoteId))
                        kept++;
                }
            }
        }
        return matches.OrderByDescending(m => m.Value.Count).ThenByDescending(m => m.Value.Modified).ThenBy(m => m.Key)
            .Select(m => (m.Key, m.Value.Keyword)).ToList();
    }

    // Whether the keyword is as whole words in one of the parts of the note the search looks in: its topic, tags and text; else its tasks and
    // its resources (their descriptions and the text read of their documents), read once by note and only when needed.
    private static async Task<bool> HasTheWordsAsync(IKntService service, Guid noteId, string keyword, Dictionary<Guid, NoteSelectionSourceDto> sources,
        Dictionary<Guid, string> partsTexts)
    {
        if (!sources.TryGetValue(noteId, out var source))
            return false;
        if (ExtractionSourceRules.HasTheWords(source.Topic, keyword) || ExtractionSourceRules.HasTheWords(source.Tags, keyword)
            || ExtractionSourceRules.HasTheWords(source.Description, keyword))
            return true;
        if (!partsTexts.TryGetValue(noteId, out var parts))
            partsTexts[noteId] = parts = await PartsTextAsync(service, source);
        return ExtractionSourceRules.HasTheWords(parts, keyword);
    }

    // The tasks and the resources of a note as the search looks in them, in one text (a part per line).
    private static async Task<string> PartsTextAsync(IKntService service, NoteSelectionSourceDto source)
    {
        var parts = new List<string>();
        if (source.Tasks > 0)
        {
            var tasks = await service.Repository.Notes.GetNoteTasksAsync(source.NoteId);
            if (tasks.IsValid)
                parts.AddRange(tasks.Entity.SelectMany(t => new[] { t.Tags, t.Description }));
        }
        if (source.Resources > 0)
        {
            var resources = await service.Notes.GetResourcesInfoAsync(source.NoteId);
            if (resources.IsValid)
                parts.AddRange(resources.Entity.Select(r => r.Description));
            var texts = await service.Repository.Notes.GetResourceTextsAsync(source.NoteId);
            if (texts.IsValid)
                parts.AddRange(texts.Entity.Select(t => t.Text));
        }
        // A mark between the parts: the words of a phrase are never taken from two of them.
        return string.Join("\n|\n", parts.Where(p => !string.IsNullOrEmpty(p)));
    }

    // One level out from a note found: the relations of the people (not KNote's), the suggested ones and the notes cited in its text.
    private static async Task<List<ExtractionSourceRules.Found>> WidenAsync(IKntService service, ExtractionSourceRules.Found from,
        NoteSelectionSourceDto source, Dictionary<int, Guid> byNumber, List<Guid> kNoteTypeIds, List<Guid> suggestedTypeIds, string mark,
        ResultBase result)
    {
        var widened = new List<ExtractionSourceRules.Found>();
        ExtractionSourceRules.Found Way(Guid noteId, EnumExtractionReason reason, string relationType = null) =>
            new(noteId, from.Concept, reason, ExtractionSourceRules.WidenedScore(from.Score, reason), FromNoteId: from.NoteId, RelationType: relationType);

        var outgoing = await service.Repository.TraceNotes.GetAllByFromIdAsync(from.NoteId, kNoteTypeIds);
        var incoming = await service.Repository.TraceNotes.GetAllByToIdAsync(from.NoteId, kNoteTypeIds);
        if (!outgoing.IsValid || !incoming.IsValid)
        {
            result.AddListErrorMessage(outgoing.ListErrorMessage.Concat(incoming.ListErrorMessage).ToList());
            return null;
        }
        widened.AddRange((outgoing.Entity ?? new()).Select(t => t.ToId).Concat((incoming.Entity ?? new()).Select(t => t.FromId))
            .Where(id => id != from.NoteId).Distinct().Select(id => Way(id, EnumExtractionReason.Relation)));

        if (suggestedTypeIds.Count > 0)
        {
            var suggested = await service.Repository.TraceNotes.GetSuggestedAsync(from.NoteId, suggestedTypeIds);
            if (!suggested.IsValid)
            {
                result.AddListErrorMessage(suggested.ListErrorMessage);
                return null;
            }
            widened.AddRange((suggested.Entity ?? new()).Where(s => s.OtherNoteId != from.NoteId)
                .Select(s => Way(s.OtherNoteId, EnumExtractionReason.Suggested, s.TraceNoteTypeName)));
        }

        if (source != null)
            widened.AddRange(NoteCitationLinker.CitedNumbers(KntNoteSelection.ReadingText(service, source.ContentType, source.Description), mark)
                .Where(n => n != source.NoteNumber).Distinct()
                .Where(byNumber.ContainsKey).Select(n => Way(byNumber[n], EnumExtractionReason.Cited)));
        return widened;
    }

    // A card brought up to date by parts (K17): these notes read as a card reads them (KnowledgeReadingRules), without searching nor
    // the fragments of their documents, with the paragraphs changed since before (their text then, by note) read even if they don't name
    // the subject. The sources marked as read, with their fingerprints; the ones over PerCard, not. Null: an error.
    public static async Task<ExtractionPreparedDto> ReadNotesAsync(IKntService service, List<ExtractionSourceDto> toRead, IReadOnlyList<string> cardTerms,
        IReadOnlyDictionary<Guid, string> before, CancellationToken cancellationToken, ResultBase result)
    {
        var prepared = new ExtractionPreparedDto { CitationMark = await KntCitationMark.ReadAsync(service), Sources = toRead };
        var sources = new Dictionary<Guid, NoteSelectionSourceDto>();
        if (!await LoadAsync(service, toRead.Select(s => s.NoteId), sources, result))
            return null;
        prepared.Sources = toRead.Where(s => sources.ContainsKey(s.NoteId)).ToList();
        foreach (var source in prepared.Sources)
            source.Included = true;
        var texts = prepared.Sources.ToDictionary(s => s.NoteId, s => KntNoteSelection.ReadingText(service, sources[s.NoteId].ContentType, sources[s.NoteId].Description));
        if (!await ReadAsync(service, prepared, sources, texts, new Meaning(), cancellationToken, result, cardTerms ?? new List<string>(), before))
            return null;
        return prepared;
    }

    // The text of a note as it was at a date, as the AI reads it (HistoryRules.VersionAt, the copy kept by the history), or null if the
    // history can't say it exactly (then the note is read as it is now). rows: the ones of the note since that date.
    public static async Task<string> TextAtAsync(IKntService service, IEnumerable<KLogDto> rows, DateTime date)
    {
        var source = HistoryRules.VersionAt(rows, date);
        if (source.CopyRow == null || !source.Exact)
            return null;
        var content = await service.Repository.History.GetPreviousContentAsync(source.CopyRow.KLogId);
        var version = content.IsValid ? NoteVersionDto.FromJson(content.Entity) : null;
        return version == null ? null : KntNoteSelection.ReadingText(service, version.ContentType, version.Description);
    }

    // The data and the text of these notes as they are now (the ones that exist); null: an error.
    public static async Task<Dictionary<Guid, NoteSelectionSourceDto>> SourcesAsync(IKntService service, IEnumerable<Guid> noteIds, ResultBase result)
    {
        var sources = new Dictionary<Guid, NoteSelectionSourceDto>();
        return await LoadAsync(service, noteIds, sources, result) ? sources : null;
    }

    // The fingerprint of a note as it is now, the one ReadAsync takes before the fragments of its documents (its topic, text, tasks and
    // the descriptions of its resources): the maintenance of the cards compares it with the one it was read with (K16).
    public static async Task<string> HashAsync(IKntService service, NoteSelectionSourceDto source)
    {
        var note = new PeriodNoteDto { NoteId = source.NoteId, Topic = source.Topic, Text = KntNoteSelection.ReadingText(service, source.ContentType, source.Description) };
        await NotePartsAsync(service, source, note, new Dictionary<Guid, string>());
        return ExtractionSourceRules.Hash(note);
    }

    // The tasks and the descriptions of the resources of a note, as the AI reads them (and the names of its resources, for its fragments).
    private static async Task NotePartsAsync(IKntService service, NoteSelectionSourceDto source, PeriodNoteDto note, Dictionary<Guid, string> resourceNames)
    {
        if (source.Tasks > 0)
        {
            var tasks = await service.Repository.Notes.GetNoteTasksAsync(source.NoteId);
            if (tasks.IsValid)
                note.Tasks = tasks.Entity.Select(PeriodSummaryRules.TaskText).ToList();
        }
        if (source.Resources > 0)
        {
            var resources = await service.Notes.GetResourcesInfoAsync(source.NoteId);
            if (resources.IsValid)
            {
                foreach (var resource in resources.Entity)
                    resourceNames[resource.ResourceId] = resource.NameOut;
                note.Resources = resources.Entity.Where(r => !string.IsNullOrWhiteSpace(r.Description))
                    .Select(r => PeriodSummaryRules.ResourceText(r.NameOut, r.Description)).ToList();
            }
        }
    }

    // The data and the text of these notes, the ones not read yet (500 by query, the repository's way). False: an error.
    private static async Task<bool> LoadAsync(IKntService service, IEnumerable<Guid> noteIds, Dictionary<Guid, NoteSelectionSourceDto> sources, ResultBase result)
    {
        var missing = noteIds.Where(id => !sources.ContainsKey(id)).Distinct().ToList();
        if (missing.Count == 0)
            return true;
        var read = await service.Repository.Notes.GetSelectionSourcesAsync(NoPeriod, NoPeriod, missing);
        if (!read.IsValid)
        {
            result.AddListErrorMessage(read.ListErrorMessage);
            return false;
        }
        foreach (var source in read.Entity)
            sources[source.NoteId] = source;
        return true;
    }

    // What the AI reads of the notes included, in their order: as a period summary (all their tasks, not only the ones of a period), with
    // the fragments of their documents most similar to the phrases of the concepts. False: an error.
    private static async Task<bool> ReadAsync(IKntService service, ExtractionPreparedDto prepared, Dictionary<Guid, NoteSelectionSourceDto> sources,
        Dictionary<Guid, string> texts, Meaning meaning, CancellationToken cancellationToken, ResultBase result, IReadOnlyList<string> cardTerms = null,
        IReadOnlyDictionary<Guid, string> before = null)
    {
        var paths = new Dictionary<Guid, string>();
        var resourceNames = new Dictionary<Guid, string>();
        var read = 0;
        foreach (var included in prepared.Included)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = sources[included.NoteId];
            if (!paths.TryGetValue(source.FolderId, out var path))
            {
                var resPath = await service.Folders.GetPathAsync(source.FolderId);
                paths[source.FolderId] = path = resPath.IsValid ? resPath.Entity : null;
            }
            var note = new PeriodNoteDto
            {
                NoteId = source.NoteId, NoteNumber = source.NoteNumber, Topic = source.Topic, Tags = source.Tags, FolderPath = path ?? included.FolderName,
                ModificationDateTime = source.ModificationDateTime, Text = texts[source.NoteId], Score = included.Score
            };
            await NotePartsAsync(service, source, note, resourceNames);
            // Before the fragments of its documents are added: the fingerprint of the note itself, for «Update» (5.2b).
            note.SourceHash = ExtractionSourceRules.Hash(note);
            included.Hash = note.SourceHash;
            included.ModificationDateTime = source.ModificationDateTime;
            if (cardTerms != null)
            {
                // A card: the passages of a long note, and no more notes once PerCard is read (as the ones over MaxSources).
                note.Text = KnowledgeReadingRules.Passages(note.Text, cardTerms, KnowledgeReadingRules.PerNote, before?.GetValueOrDefault(note.NoteId));
                var size = KnowledgeReadingRules.Size(note);
                if (prepared.Notes.Count > 0 && read + size > KnowledgeReadingRules.PerCard)
                {
                    included.Included = false;
                    prepared.OverTheLimit++;
                    continue;
                }
                read += size;
            }
            prepared.Notes.Add(note);
        }
        return await FragmentsAsync(service, prepared, resourceNames, meaning, result);
    }

    // The fragments of the text of the documents of the notes read most similar to the phrases of the concepts: at most MaxFragmentsPerNote
    // of a note and MaxFragments in all, added to its resources.
    private static async Task<bool> FragmentsAsync(IKntService service, ExtractionPreparedDto prepared, Dictionary<Guid, string> resourceNames,
        Meaning meaning, ResultBase result)
    {
        var vectors = meaning.Vectors;
        var snapshot = meaning.Snapshot;
        if (vectors.Count == 0 || snapshot == null || resourceNames.Count == 0)
            return true;
        var read = prepared.Notes.ToDictionary(n => n.NoteId);
        var textChunks = snapshot.Chunks.Where(c => c.SourceType == NoteChunkSourceType.ResourceText && read.ContainsKey(c.NoteId)).ToList();
        if (textChunks.Count == 0)
            return true;

        var best = new Dictionary<Guid, (Guid NoteId, float Similarity)>();
        foreach (var vector in vectors)
            foreach (var chunk in textChunks)
            {
                if (chunk.Vector == null || chunk.Vector.Length != vector.Length)
                    continue;
                var similarity = EmbeddingVector.Dot(chunk.Vector, vector);
                if (similarity >= ExtractionSourceRules.MinSimilarity && (!best.TryGetValue(chunk.NoteChunkId, out var current) || similarity > current.Similarity))
                    best[chunk.NoteChunkId] = (chunk.NoteId, similarity);
            }
        var chosen = best.OrderByDescending(b => b.Value.Similarity).ThenBy(b => b.Key)
            .GroupBy(b => b.Value.NoteId).SelectMany(g => g.Take(ExtractionSourceRules.MaxFragmentsPerNote))
            .OrderByDescending(b => b.Value.Similarity).ThenBy(b => b.Key)
            .Take(ExtractionSourceRules.MaxFragments).Select(b => b.Key).ToList();
        if (chosen.Count == 0)
            return true;

        var contents = await service.Repository.SemanticIndex.GetChunkContentsAsync(chosen);
        if (!contents.IsValid)
        {
            result.AddListErrorMessage(contents.ListErrorMessage);
            return false;
        }
        var byId = contents.Entity.ToDictionary(c => c.NoteChunkId);
        foreach (var chunkId in chosen)
            if (byId.TryGetValue(chunkId, out var chunk) && read.TryGetValue(chunk.NoteId, out var note))
                note.Resources.Add(ExtractionSourceRules.FragmentText(resourceNames.GetValueOrDefault(chunk.SourceId) ?? "a document", chunk.Page, chunk.Content));
        return true;
    }
}
