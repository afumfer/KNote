using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The candidates of the knowledge base (KNote Atlas, stage 5, K10), without the AI: the terms of the glossary, the names repeated in the
/// notes and the groups of similar notes that have enough notes in enough folders; without what has a card or was dismissed. The notes are
/// given by their index in the list of notes read (the detection reads them by pages and keeps no text).
/// </summary>
public static class KnowledgeCandidateRules
{
    public const int MinTermNotes = 8;
    public const int MinTermFolders = 2;
    public const int MinNameNotes = 8;
    public const int MinNameFolders = 3;
    // A name is the subject of some notes if it is in their topic: units, acronyms and countries are in many texts and in no topic (measured).
    public const int MinNameTopics = 2;
    // The folders of the names are the ones of the first or second level (the subfolders of a subject are not different folders).
    public const int NameFolderLevel = 2;
    public const double MinSimilarity = 0.75;
    public const int MinGroupNotes = 5;
    public const int MinGroupFolders = 2;
    // A group with more notes than a card can read is not one subject (A like B, B like C…): split, asking for more similarity each time.
    public const int MaxGroupNotes = KnowledgeSettingsDto.MaxSourcesLimit;
    public const double SimilarityStep = 0.05;

    public const int MaxCandidates = 30;
    // The names repeated, the most doubtful ones, at most half: they don't push out the glossary and the groups.
    public const int MaxNames = 15;
    public const int MaxStartNotes = 20;

    /// <summary>Whether a person proposed it (K13, L9): a detection keeps it.</summary>
    public static bool IsProposed(KnowledgeCandidateDto candidate) =>
        candidate?.Source is EnumKnowledgeCandidateSource.Extraction or EnumKnowledgeCandidateSource.Assistant;
    public const int MaxSamples = 5;
    public const int MaxDismissed = 1000;
    // The notes kept of a candidate: enough to recognize a group dismissed.
    public const int MaxNoteIds = 200;

    /// <summary>A note read: Folder is its own folder, Branch its ancestor of the level NameFolderLevel (or itself, if it is above).</summary>
    public sealed record Note(Guid NoteId, int NoteNumber, string Topic, Guid Folder, Guid Branch)
    {
        internal string TopicKey { get; } = GlossaryTable.Normalize(Topic);
    }

    /// <summary>A subject found: its name, the names it is also known by and its notes (their indexes), the best ones first.</summary>
    public sealed record Found(string Name, IReadOnlyList<string> AlsoNames, EnumKnowledgeCandidateSource Source, IReadOnlyList<int> Notes, int Folders)
    {
        public string Key { get; } = KnowledgeCandidateRules.Key(Name);
        public long Order => (long)Notes.Count * Folders;
    }

    /// <summary>The name of a candidate as it is compared: in one line, without case or accents.</summary>
    public static string Key(string name) => GlossaryTable.Normalize(KnowledgeRules.Name(name));

    /// <summary>The ancestor of a folder at most at this level (1: a folder without a parent), or the folder itself.</summary>
    public static Guid Branch(Guid folderId, IReadOnlyDictionary<Guid, Guid?> parents, int level = NameFolderLevel)
    {
        var path = new List<Guid>();
        Guid? at = folderId;
        while (at is Guid id && !path.Contains(id))
        {
            path.Add(id);
            at = parents.TryGetValue(id, out var parent) ? parent : null;
        }
        return path[Math.Max(0, path.Count - level)];
    }

    /// <summary>K10 a: the terms of the glossary (the notes of each one found by GlossaryTable.KeysPerTerm) in enough notes and folders.</summary>
    public static List<Found> Terms(IEnumerable<(GlossaryTermDto Term, IReadOnlyCollection<int> Notes)> terms, IReadOnlyList<Note> notes) =>
        (terms ?? Enumerable.Empty<(GlossaryTermDto, IReadOnlyCollection<int>)>())
            .Select(t => new Found(KnowledgeRules.Name(t.Term.Term), t.Term.AlsoWrittenAs ?? new List<string>(), EnumKnowledgeCandidateSource.Glossary,
                BestFirst(t.Term.Term, t.Notes, notes), Folders(t.Notes, n => notes[n].Folder)))
            .Where(f => f.Notes.Count >= MinTermNotes && f.Folders >= MinTermFolders)
            .ToList();

    /// <summary>K10 b: the names repeated in the notes, in enough notes, branches of folders and topics, that are not terms of the glossary.</summary>
    public static List<Found> Names(KnowledgeNameCounter counter, IEnumerable<GlossaryTermDto> glossary, IReadOnlyList<Note> notes)
    {
        var terms = (glossary ?? Enumerable.Empty<GlossaryTermDto>()).SelectMany(Forms).Select(Key).ToHashSet();
        return counter.Names(MinNameNotes)
            .Where(n => !terms.Contains(Key(n.Name)))
            .Select(n => new Found(n.Name, Array.Empty<string>(), EnumKnowledgeCandidateSource.Name, BestFirst(n.Name, n.Notes, notes),
                Folders(n.Notes, i => notes[i].Branch)))
            .Where(f => f.Folders >= MinNameFolders && f.Notes.Count(n => GlossaryTable.HasWord(notes[n].TopicKey, f.Key)) >= MinNameTopics)
            .ToList();
    }

    /// <summary>
    /// K10 c: the groups of notes linked between them (the similar ones, with their similarity, and the ones a person related, that weigh 1),
    /// of enough notes in enough folders; the ones too big, split. Its name, the topic of the note with most links; its notes, by their links.
    /// </summary>
    public static List<Found> Groups(IEnumerable<(int A, int B, double Weight)> pairs, IReadOnlyList<Note> notes) =>
        Groups((pairs ?? Enumerable.Empty<(int, int, double)>()).Where(p => p.A != p.B).ToList(), notes, MinSimilarity);

    private static List<Found> Groups(List<(int A, int B, double Weight)> pairs, IReadOnlyList<Note> notes, double minWeight)
    {
        var links = new Dictionary<int, HashSet<int>>();
        HashSet<int> Of(int note) => links.TryGetValue(note, out var of) ? of : links[note] = new HashSet<int>();
        var strong = pairs.Where(p => p.Weight >= minWeight).ToList();
        foreach (var (a, b, _) in strong)
        {
            Of(a).Add(b);
            Of(b).Add(a);
        }

        var groups = new List<Found>();
        var seen = new HashSet<int>();
        foreach (var start in links.Keys.OrderBy(n => n))
        {
            if (!seen.Add(start))
                continue;
            var group = new List<int> { start };
            for (var i = 0; i < group.Count; i++)
                group.AddRange(links[group[i]].Where(seen.Add));
            if (group.Count > MaxGroupNotes)
            {
                // Over 1, not even the relations of the people: it can't be split more.
                var inside = group.ToHashSet();
                if (minWeight + SimilarityStep <= 1)
                    groups.AddRange(Groups(strong.Where(p => inside.Contains(p.A)).ToList(), notes, minWeight + SimilarityStep));
                continue;
            }
            var folders = Folders(group, n => notes[n].Folder);
            if (group.Count < MinGroupNotes || folders < MinGroupFolders)
                continue;
            var ordered = group.OrderByDescending(n => links[n].Count).ThenBy(n => notes[n].NoteNumber).ToList();
            groups.Add(new Found(ShortName(notes[ordered[0]].Topic), Array.Empty<string>(), EnumKnowledgeCandidateSource.Similar, ordered, folders));
        }
        return groups;
    }

    /// <summary>
    /// The candidates of what was found: without what has a card (its name or one it is also known by; half its notes are sources of the
    /// card), what was dismissed (its name; of a group, half the notes) and what is proposed already; each name once; the ones with most
    /// notes × folders first, MaxCandidates at most (MaxNames of them names repeated).
    /// </summary>
    public static List<KnowledgeCandidateDto> Candidates(IEnumerable<Found> found, IReadOnlyList<Note> notes, IEnumerable<KnowledgeCardInfoDto> cards,
        IEnumerable<KnowledgeDismissedItemDto> dismissed, IEnumerable<KnowledgeCandidateDto> proposed, int max = MaxCandidates)
    {
        var cardList = (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>()).Where(c => c != null).ToList();
        var dismissedList = (dismissed ?? Enumerable.Empty<KnowledgeDismissedItemDto>()).Where(d => d != null).ToList();
        var taken = cardList.Select(c => Key(c.Name)).Concat(dismissedList.Select(d => d.Key))
            .Concat((proposed ?? Enumerable.Empty<KnowledgeCandidateDto>()).Select(p => p.Key)).ToHashSet();
        var sources = cardList.Select(c => (c.Header?.Sources ?? new()).Select(s => s.NoteId).ToHashSet()).Where(s => s.Count > 0).ToList();
        var groups = dismissedList.Where(d => d.Source == EnumKnowledgeCandidateSource.Similar && d.NoteIds?.Count > 0)
            .Select(d => d.NoteIds.ToHashSet()).ToList();

        var candidates = new List<KnowledgeCandidateDto>();
        var names = 0;
        foreach (var f in (found ?? Enumerable.Empty<Found>()).OrderByDescending(f => f.Order).ThenBy(f => f.Source).ThenBy(f => f.Key, StringComparer.Ordinal))
        {
            if (candidates.Count >= max)
                break;
            if (f.Source == EnumKnowledgeCandidateSource.Name && names >= MaxNames)
                continue;
            if (f.Key.Length == 0 || taken.Contains(f.Key) || f.AlsoNames.Any(n => taken.Contains(Key(n))))
                continue;
            var ids = f.Notes.Select(n => notes[n].NoteId).ToList();
            if (sources.Any(s => IsHalf(ids, s)) || (f.Source == EnumKnowledgeCandidateSource.Similar && groups.Any(g => IsHalf(ids, g) || IsHalf(g, ids))))
                continue;
            taken.Add(f.Key);
            if (f.Source == EnumKnowledgeCandidateSource.Name)
                names++;
            candidates.Add(new KnowledgeCandidateDto
            {
                Key = f.Key, Name = f.Name, Source = f.Source, Notes = f.Notes.Count, Folders = f.Folders,
                NoteIds = ids.Take(MaxNoteIds).ToList(),
                Samples = f.Notes.Take(MaxSamples).Select(n => new AtlasNoteRefDto
                {
                    NoteId = notes[n].NoteId, NoteNumber = notes[n].NoteNumber, Topic = notes[n].Topic
                }).ToList()
            });
        }
        return candidates;
    }

    /// <summary>The list of what was dismissed with one more, first; the oldest ones go when there are more than MaxDismissed.</summary>
    public static KnowledgeDismissedDto Dismiss(KnowledgeDismissedDto dismissed, KnowledgeCandidateDto candidate, DateTime date) => new()
    {
        Items = new[]
            {
                new KnowledgeDismissedItemDto
                {
                    Key = candidate.Key, Name = candidate.Name, Source = candidate.Source, Date = date,
                    NoteIds = candidate.Source == EnumKnowledgeCandidateSource.Similar ? candidate.NoteIds : null
                }
            }
            .Concat((dismissed?.Items ?? new()).Where(d => d != null && d.Key != candidate.Key))
            .Take(MaxDismissed).ToList()
    };

    /// <summary>The line of the candidates in the panel of the jobs; null, none new.</summary>
    public static string Outcome(int newCandidates) =>
        newCandidates <= 0 ? null : newCandidates == 1 ? KntTexts.KnowledgeCandidate_NewOne : string.Format(KntTexts.KnowledgeCandidate_NewMany, newCandidates);

    // Half of these notes or more are among the others.
    private static bool IsHalf(ICollection<Guid> notes, ICollection<Guid> others) => notes.Count > 0 && notes.Count(others.Contains) * 2 >= notes.Count;

    private static IEnumerable<string> Forms(GlossaryTermDto term) => new[] { term.Term }.Concat(term.AlsoWrittenAs ?? new List<string>());

    private static int Folders(IEnumerable<int> notes, Func<int, Guid> folder) => notes.Select(folder).Distinct().Count();

    // The notes with the name in their topic first; then, the last ones.
    private static List<int> BestFirst(string name, IEnumerable<int> notes, IReadOnlyList<Note> all)
    {
        var key = Key(name);
        return notes.OrderByDescending(n => GlossaryTable.HasWord(all[n].TopicKey, key))
            .ThenByDescending(n => all[n].NoteNumber).ToList();
    }

    private static string ShortName(string topic)
    {
        var name = KnowledgeRules.Name(topic);
        return name.Length <= KnowledgeRules.MaxNameLength ? name : name[..KnowledgeRules.MaxNameLength].TrimEnd();
    }
}

/// <summary>
/// The names of the notes (K10 b), counted note by note without keeping their texts: runs of 1 to 3 words with a capital letter that don't
/// start a sentence nor a line, without the empty words of Spanish and English at their ends. Out: the code, the addresses and the lines
/// without lower case (titles in capitals).
/// </summary>
public sealed class KnowledgeNameCounter
{
    public const int MaxWords = 3;
    // More names than this, the ones seen in one note only are dropped: a huge repository must not fill the memory.
    public const int MaxNames = 1_000_000;

    private static readonly Regex Word = new(@"\p{L}[\p{L}\p{N}]*(?:['’\-][\p{L}\p{N}]+)*", RegexOptions.Compiled);
    // The target of a link, taken out before the rest: its text is of the note.
    private static readonly Regex LinkTarget = new(@"\]\([^)\n]*\)", RegexOptions.Compiled);
    // Code, tags, addresses, mails, paths and identifiers.
    private static readonly Regex Noise = new(@"`[^`\n]*`|<[^>\n]*>|\b(?:https?://|www\.)\S+|\S+@\S+|\S*[/\\]\S*|\S+_\S+", RegexOptions.Compiled);

    // Articles, prepositions, pronouns, common verbs… and the days and months: none is a name by itself.
    private static readonly HashSet<string> Empty = (
        "a al algo algun alguna algunas alguno algunos ante antes aqui asi aun aunque bajo bien cada casi como con contra cual cuales cuando cuanto " +
        "de del desde despues donde dos durante e el ella ellas ellos en entre era eran es esa esas ese eso esos esta estaba estan estas este esto estos " +
        "fue fueron ha hace hacia han hasta hay he la las le les lo los mas me mi mientras mis mismo mucho muy nada ni no nos nosotros nota nuestra nuestro " +
        "o os otra otras otro otros para pero poco por porque pues que quien se segun ser si sido sin sobre solo son su sus tal tambien tan tanto te tiene " +
        "todas todo todos tras tu tus u un una unas uno unos usted ver y ya yo " +
        "about after all also an and any are as at be because been before but by can could did do does each for from had has have her here his how i if in " +
        "into is it its just like more most my new no not now of off on one only or other our out over see she should so some such than that the their them " +
        "then there these they this those through to two under up us use was we were what when where which while who why will with would you your " +
        "enero febrero marzo abril mayo junio julio agosto septiembre setiembre octubre noviembre diciembre " +
        "lunes martes miercoles jueves viernes sabado domingo " +
        "january february march april may june july august september october november december " +
        "monday tuesday wednesday thursday friday saturday sunday " +
        "jan feb mar apr jun jul aug sep oct nov dec ene abr ago dic ok etc").Split(' ').ToHashSet(StringComparer.Ordinal);

    private sealed class Entry
    {
        public readonly List<int> Notes = new();
        public readonly Dictionary<string, int> Forms = new(StringComparer.Ordinal);
    }

    private readonly Dictionary<string, Entry> _names = new(StringComparer.Ordinal);

    /// <summary>A note read (each index once, all its text in one call).</summary>
    public void Add(int note, string text)
    {
        foreach (var name in Runs(text))
        {
            var key = KnowledgeCandidateRules.Key(name);
            if (!_names.TryGetValue(key, out var entry))
            {
                if (_names.Count >= MaxNames)
                    foreach (var once in _names.Where(n => n.Value.Notes.Count < 2).Select(n => n.Key).ToList())
                        _names.Remove(once);
                _names[key] = entry = new Entry();
            }
            if (entry.Notes.Count == 0 || entry.Notes[^1] != note)
                entry.Notes.Add(note);
            entry.Forms[name] = entry.Forms.GetValueOrDefault(name) + 1;
        }
    }

    /// <summary>The names in this many notes or more: their most frequent form and their notes.</summary>
    public List<(string Name, IReadOnlyList<int> Notes)> Names(int minNotes) =>
        _names.Where(n => n.Value.Notes.Count >= minNotes)
            .Select(n => (n.Value.Forms.OrderByDescending(f => f.Value).ThenBy(f => f.Key, StringComparer.Ordinal).First().Key, (IReadOnlyList<int>)n.Value.Notes))
            .ToList();

    /// <summary>The names of a text, in their order (repeated if they are).</summary>
    public static IEnumerable<string> Runs(string text)
    {
        var inCode = false;
        foreach (var raw in NoteTextCleaner.NormalizeLineEnds(text).Split('\n'))
        {
            if (NoteTextCleaner.IsFence(raw))
            {
                inCode = !inCode;
                continue;
            }
            if (inCode || !raw.Any(char.IsLower))
                continue;

            var line = Noise.Replace(LinkTarget.Replace(raw, "]"), " , ");
            var run = new List<string>();
            var end = 0;
            var starts = true; // the next word starts a sentence
            var runStarts = false; // the run started one
            foreach (Match word in Word.Matches(line))
            {
                var between = line.AsSpan(end, word.Index - end);
                end = word.Index + word.Length;
                var apart = between.Length == 0 || between.ContainsAnyExcept(' ');
                if (between.ContainsAny(".!?:…¿¡|;"))
                    starts = true;
                var capital = char.IsUpper(word.Value[0]) && word.Value.Length > 1;
                if (run.Count > 0 && (apart || !capital))
                {
                    if (!runStarts && Name(run) is string name)
                        yield return name;
                    run.Clear();
                }
                if (capital)
                {
                    if (run.Count == 0)
                        runStarts = starts;
                    run.Add(word.Value);
                }
                starts = false;
            }
            if (!runStarts && Name(run) is string last)
                yield return last;
        }
    }

    // A run without the empty words at its ends; null, none left or too long.
    private static string Name(List<string> run)
    {
        int from = 0, to = run.Count;
        while (from < to && Empty.Contains(GlossaryTable.Normalize(run[from])))
            from++;
        while (to > from && Empty.Contains(GlossaryTable.Normalize(run[to - 1])))
            to--;
        return to - from is > 0 and <= MaxWords ? string.Join(" ", run.GetRange(from, to - from)) : null;
    }
}
