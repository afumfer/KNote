using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// The text of a card of the knowledge base (stage 5, K4, K5, K7): a hidden header (its search, its sources with their fingerprints, the
/// fingerprint of the part KNote wrote), a help comment seen only when editing, a line of data, «Current state», «Facts» (one per line,
/// with the marks of the notes it comes from: «&lt;!-- knt-fact id,id --&gt;», their ids and not their numbers), «Timeline», «Open
/// questions», «Contradictions» (each one with the mark of its fingerprint, K18), «Related» (by KNote: other cards with sources in common)
/// and «People's notes», only of the people: KNote copies it as it is, from its heading to the end. The headings in English, as KNote's
/// interface. What it doesn't understand never breaks it: a header that is missing or can't be read is a card edited by hand.
/// </summary>
public static class KnowledgeCard
{
    public const string CurrentStateHeading = "## Current state";
    public const string FactsHeading = "## Facts";
    public const string TimelineHeading = "## Timeline";
    public const string OpenQuestionsHeading = "## Open questions";
    public const string ContradictionsHeading = "## Contradictions";
    public const string RelatedHeading = "## Related";
    public const string PeopleNotesHeading = "## People's notes";

    public const string HelpComment = "<!-- KNote rewrites everything above «People's notes»; write yours there. -->";
    public const string PeopleNotesHelp =
        "<!-- What you know of the subject: KNote never changes it, and the AI reads it when it writes the card. -->";
    public const string NotWrittenYet = "Not written yet.";
    public const string None = "None.";
    // A contradiction marked as reviewed (K18, 5.4b), after its text: written by KNote, not counted in its fingerprint, not read by the AI.
    public const string ReviewedText = "*(reviewed)*";
    public const int MaxReviewCommentLength = 500;
    public const int MaxReviewedQuoteLength = 200;

    // Other cards are related with this many sources in common (K4).
    public const int MinCommonSources = 3;
    public const int MaxRelated = 10;

    private const string MarkerName = "knt-knowledge";
    private static readonly Regex Marker = new(@"<!--\s*knt-knowledge\s+(\{.*?\})\s*-->[ \t]*(\r?\n)?", RegexOptions.Compiled | RegexOptions.Singleline);
    private static readonly Regex FactMark = new(@"<!--\s*knt-fact\s+([0-9a-fA-F,\-\s]*)-->", RegexOptions.Compiled);
    private static readonly Regex ContradictionMark = new(@"<!--\s*knt-contradiction\s+([0-9a-f]+)\s*-->", RegexOptions.Compiled);
    private static readonly Regex ReviewedMark = new(@"[ \t]*\*?\(reviewed\)\*?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PeopleHeading = new(@"^[ \t]*#{1,6}[ \t]+People'?s[ \t]+notes[ \t]*#*[ \t]*$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline);
    private static readonly Regex Bullet = new(@"^\s*(?:[-*+•]|\d+[.)])\s+", RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Another card related to this one (K4): its number, its name and the sources they have in common.</summary>
    public sealed record Related(int NoteNumber, string Name, int Common);

    /// <summary>The facts as KNote keeps them, with the marks of their notes, and how many were left out (citing no note read).</summary>
    public sealed record Facts(string Text, int Kept, int LeftOut, int OverTheLimit = 0);

    /// <summary>The text of a new card (K1), not written yet: its header with its search, the headings and «People's notes» to fill.</summary>
    public static string New(string name, IReadOnlyList<Guid> startNoteIds)
    {
        var system = new StringBuilder();
        system.Append(HelpComment).Append("\n\n");
        system.Append($"> Knowledge card of KNote Atlas: «{KnowledgeRules.Name(name)}». {NotWrittenYet}\n\n");
        foreach (var heading in new[] { CurrentStateHeading, FactsHeading, TimelineHeading, OpenQuestionsHeading, ContradictionsHeading, RelatedHeading })
            system.Append(heading).Append("\n\n").Append(heading == CurrentStateHeading ? NotWrittenYet : None).Append("\n\n");
        var header = new KnowledgeCardHeaderDto
        {
            Name = KnowledgeRules.Name(name), StartNoteIds = (startNoteIds ?? new List<Guid>()).Distinct().ToList(),
            SystemHash = Hash(system.ToString())
        };
        return Header(header) + system + EmptyPeopleNotes();
    }

    /// <summary>
    /// The text of a card written by the AI (K4, K5): its parts with the citations of the notes not read without a link, the facts with the
    /// marks of their notes (a fact citing no note read is left out), the contradictions with their marks, «Related» and «People's notes» as
    /// it is now (peopleNotes: from its heading; null, the one of a new card). The header keeps what was read and the fingerprint of the part
    /// KNote wrote. Brought up to date by parts (K17, Prepared.Update): the facts and contradictions that stay are taken as they are from
    /// the card before (previousDescription), and of the AI only the ones of the notes read now; its sources, the unchanged ones and the
    /// ones read now.
    /// </summary>
    public static string Build(KnowledgeCardSaveDto card, DateTime date, string peopleNotes, IReadOnlyList<Related> related,
        IReadOnlyList<string> classes, KnowledgeCardHeaderDto previous, string previousDescription = null)
    {
        var prepared = card.Prepared ?? new KnowledgeCardPreparedDto();
        var sources = prepared.Sources ?? new ExtractionPreparedDto();
        var mark = sources.CitationMark;
        var notes = sources.Notes ?? new List<PeriodNoteDto>();
        var update = prepared.Update;
        var read = notes.GroupBy(n => n.NoteNumber).ToDictionary(g => g.Key, g => g.First().NoteId);
        var known = new Dictionary<int, Guid>(read);
        foreach (var unchanged in update?.Unchanged ?? new List<ExtractionHeaderSourceDto>())
            known.TryAdd(unchanged.NoteNumber, unchanged.NoteId);
        var knownNumbers = known.Keys.ToHashSet();
        var name = prepared.Card?.Name ?? previous?.Name;
        var maxFacts = KnowledgeAddRules.MaxFacts(previous);
        // Never a heading «People's notes» written by the AI: the one of the people is the first one of the text.
        string Checked(string text) => SummaryCitationRules.Check(PeopleHeading.Replace(text ?? "", ""), knownNumbers, mark).Text.Trim();

        Facts facts;
        string contradictions;
        if (update == null)
        {
            facts = FactsWithMarks(card.Facts, read, mark, max: maxFacts);
            contradictions = ContradictionsWithMarks(Checked(card.Contradictions));
        }
        else
        {
            var numbers = (previous?.Sources ?? new List<ExtractionHeaderSourceDto>()).GroupBy(s => s.NoteId).ToDictionary(g => g.Key, g => g.First().NoteNumber);
            var changed = (update.Changed ?? new List<Guid>()).ToHashSet();
            var deleted = (update.Deleted ?? new List<Guid>()).ToHashSet();
            var readNow = read.Keys.ToHashSet();
            facts = FactsWithMarks(card.Facts, known, mark, readNow, KnowledgeUpdateRules.Facts(previousDescription, changed, deleted, numbers, mark).Kept,
                maxFacts, keepAll: update.Added?.Count > 0);
            var kept = KnowledgeUpdateRules.Contradictions(previousDescription,
                changed.Where(numbers.ContainsKey).Select(id => numbers[id]).ToHashSet(),
                deleted.Where(numbers.ContainsKey).Select(id => numbers[id]).ToHashSet(), mark).Kept;
            var keptMarks = ContradictionMarks(string.Join("\n", kept)).ToHashSet();
            var news = ContradictionsWithMarks(Checked(card.Contradictions)).Split('\n')
                .Where(l => Bullet.IsMatch(l) && NoteCitationLinker.Citations(WithoutMarks(l), mark).Any(readNow.Contains))
                .Where(l => !keptMarks.Contains(ContradictionHash(l)));
            contradictions = string.Join("\n", kept.Concat(news));
        }

        // The contradictions reviewed that are still in the card: kept in the header and marked «(reviewed)» in its text.
        var present = ContradictionMarks(contradictions).ToHashSet();
        var reviewed = (previous?.ReviewedContradictions ?? new List<string>()).Where(present.Contains).ToList();
        contradictions = WithReviewedMarks(contradictions, reviewed.ToHashSet());

        var system = new StringBuilder();
        system.Append(HelpComment).Append("\n\n");
        system.Append(Data(name, classes, known.Count, sources.Sources?.Count ?? notes.Count, card, date, facts.LeftOut, facts.OverTheLimit, maxFacts,
            update == null ? null : notes.Count)).Append("\n\n");
        system.Append(CurrentStateHeading).Append("\n\n").Append(Or(Checked(card.CurrentState), NotWrittenYet)).Append("\n\n");
        system.Append(FactsHeading).Append("\n\n").Append(Or(facts.Text, None)).Append("\n\n");
        system.Append(TimelineHeading).Append("\n\n").Append(Or(Checked(TimelineLines(card.Timeline, mark)), None)).Append("\n\n");
        system.Append(OpenQuestionsHeading).Append("\n\n").Append(Or(Checked(ListCitationsInBrackets(card.OpenQuestions, mark)), None)).Append("\n\n");
        system.Append(ContradictionsHeading).Append("\n\n").Append(Or(contradictions, None)).Append("\n\n");
        system.Append(RelatedHeading).Append("\n\n").Append(Or(RelatedText(related, mark), None)).Append("\n\n");

        var readSources = notes.Select(n => new ExtractionHeaderSourceDto { NoteId = n.NoteId, NoteNumber = n.NoteNumber, Hash = ExtractionDocument.SourceHash(n) });
        var header = new KnowledgeCardHeaderDto
        {
            Name = name,
            StartNoteIds = previous?.StartNoteIds ?? new List<Guid>(),
            AddedNoteIds = previous?.AddedNoteIds ?? new List<Guid>(),
            PendingNoteIds = previous?.PendingNoteIds ?? new List<Guid>(),
            Sources = (update?.Unchanged ?? new List<ExtractionHeaderSourceDto>()).Concat(readSources).GroupBy(s => s.NoteId).Select(g => g.Last()).ToList(),
            SystemHash = Hash(system.ToString()),
            Model = card.Model,
            Date = date,
            ReadDate = prepared.ReadDate,
            Language = card.Language,
            ReviewedContradictions = reviewed,
            KeptDate = previous?.KeptDate
        };
        var people = string.IsNullOrWhiteSpace(peopleNotes) ? EmptyPeopleNotes() : peopleNotes.Replace("\r\n", "\n").TrimEnd() + "\n";
        // The fingerprint of what the AI read of them: what a person wrote while the card was being written brings it up to date later.
        header.PeopleNotesHash = prepared.PeopleNotes == null ? PeopleNotesHash(people) : NoteRelevanceRules.ContentHash("", prepared.PeopleNotes);
        return Header(header) + system + people;
    }

    /// <summary>A card as it is read: its name, classes and state (attributes; no state is Active), its header and whether a person edited it.</summary>
    public static KnowledgeCardInfoDto Info(NoteDto note)
    {
        string Attribute(string name) => note.KAttributesDto?.FirstOrDefault(a => a.Name == name)?.Value;
        var state = Attribute(KntConst.KnowledgeStateAttribute);
        return new KnowledgeCardInfoDto
        {
            NoteId = note.NoteId,
            NoteNumber = note.NoteNumber,
            Name = note.Topic,
            Classes = TagsValueRules.Split(Attribute(KntConst.KnowledgeClassesAttribute)),
            State = string.IsNullOrWhiteSpace(state) ? KntConst.KnowledgeActive : state.Trim(),
            Header = ReadHeader(note.Description),
            EditedByHand = !IsAsWritten(note.Description),
            EditKept = IsEditKept(note.Description)
        };
    }

    /// <summary>The header of a card; null if it has none or it can't be read.</summary>
    public static KnowledgeCardHeaderDto ReadHeader(string description)
    {
        var match = Marker.Match(description ?? "");
        if (!match.Success)
            return null;
        try
        {
            return JsonSerializer.Deserialize<KnowledgeCardHeaderDto>(match.Groups[1].Value, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The text of a card without its hidden header.</summary>
    public static string WithoutHeader(string description) => Marker.Replace(description ?? "", "", 1);

    /// <summary>The part KNote writes: the text without the header, until «People's notes» (all of it, if its heading is not there).</summary>
    public static string SystemPart(string description)
    {
        var text = WithoutHeader(description).Replace("\r\n", "\n");
        var people = PeopleHeading.Match(text);
        return people.Success ? text[..people.Index] : text;
    }

    /// <summary>«People's notes» as it is, from its heading to the end; null if its heading is not there.</summary>
    public static string PeopleNotes(string description)
    {
        var text = WithoutHeader(description).Replace("\r\n", "\n");
        var people = PeopleHeading.Match(text);
        return people.Success ? text[people.Index..] : null;
    }

    /// <summary>What people wrote in «People's notes», without its heading and its comments: what the AI reads (empty, nothing).</summary>
    public static string PeopleNotesText(string description)
    {
        var people = PeopleNotes(description);
        if (people == null)
            return "";
        var withoutHeading = PeopleHeading.Replace(people, "", 1);
        return AtlasMarkdown.Clean(withoutHeading);
    }

    /// <summary>The fingerprint of what people wrote in «People's notes» (K16): its comments, line ends and spaces not counted.</summary>
    public static string PeopleNotesHash(string description) => NoteRelevanceRules.ContentHash("", PeopleNotesText(description));

    /// <summary>The fingerprint of the part KNote wrote (K7): line ends and spaces at its ends not counted.</summary>
    public static string Hash(string systemPart) => NoteRelevanceRules.ContentHash("", systemPart ?? "");

    /// <summary>
    /// Whether the part KNote writes is still as it wrote it (K7): its fingerprint is the one of the header. Without a header that can be
    /// read, no: a card edited by hand, that KNote doesn't rewrite by itself.
    /// </summary>
    public static bool IsAsWritten(string description) =>
        ReadHeader(description) is { SystemHash: string hash } && hash == Hash(SystemPart(description));

    /// <summary>
    /// Whether a card edited by hand was kept as it is («Keep as edited», K7): the part KNote writes is the one whose fingerprint the
    /// header kept. Edited again, no.
    /// </summary>
    public static bool IsEditKept(string description) =>
        ReadHeader(description) is { KeptEditHash: string hash } && hash == Hash(SystemPart(description));

    /// <summary>The fingerprint «Keep as edited» keeps: the one of the part KNote writes, as it is now.</summary>
    public static string EditHash(string description) => Hash(SystemPart(description));

    /// <summary>
    /// The facts the AI wrote, one per line, with the marks of the notes they cite (K5). A fact that cites no note, or a note that was not
    /// read, is left out: every fact has its source. Brought up to date by parts (K17): kept, the facts that stay, first and as they are;
    /// of the AI only the ones that cite a note read now (mustCite: the others say again what stays); and over max, the last of the ones
    /// that stay leave room for the new ones, or, with notes a person added (keepAll), they all stay and the last of the new ones are left out.
    /// </summary>
    public static Facts FactsWithMarks(string facts, IReadOnlyDictionary<int, Guid> read, string mark = NoteCitationLinker.DefaultMark,
        IReadOnlySet<int> mustCite = null, IReadOnlyList<string> kept = null,
        int max = KnowledgeWritingRules.MaxFacts, bool keepAll = false)
    {
        var news = new List<string>();
        var leftOut = 0;
        foreach (var raw in (facts ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            var line = FactMark.Replace(raw, "").Trim();
            if (line.Length == 0 || Regex.IsMatch(line, @"^#{1,6}\s"))
                continue;
            line = Bullet.Replace(line, "").Trim();
            if (line.Length == 0 || IsNothing(line))
                continue;
            line = CitationsInBrackets(line, mark);
            var cited = NoteCitationLinker.Citations(line, mark).Distinct().ToList();
            if (cited.Count == 0 || cited.Any(n => !read.ContainsKey(n)))
            {
                leftOut++;
                continue;
            }
            if (mustCite != null && !cited.Any(mustCite.Contains))
                continue;
            news.Add($"- {line} <!-- knt-fact {string.Join(",", cited.Select(n => read[n]))} -->");
        }
        var stay = kept ?? new List<string>();
        var written = news.Take(keepAll ? Math.Max(0, max - stay.Count) : max).ToList();
        var all = stay.Take(Math.Max(0, max - written.Count)).Concat(written).ToList();
        return new Facts(string.Join("\n", all), all.Count, leftOut, stay.Count + news.Count - all.Count);
    }

    /// <summary>A line of the card without its marks (of a fact or a contradiction): what the AI reads of it.</summary>
    public static string WithoutMarks(string line) =>
        ReviewedMark.Replace(ContradictionMark.Replace(FactMark.Replace(line ?? "", ""), ""), "").TrimEnd();

    /// <summary>The text of a card with this header in place of the one it has (or added, if it has none): the rest as it is.</summary>
    public static string WithHeader(string description, KnowledgeCardHeaderDto header) =>
        Header(header) + WithoutHeader(description).Replace("\r\n", "\n");

    /// <summary>The contradictions of a card with their marks (K18): their fingerprint and their text without the mark.</summary>
    public static List<(string Hash, string Text)> ContradictionLines(string description) =>
        KnowledgeUpdateRules.Part(description, ContradictionsHeading).Split('\n')
            .Select(l => ContradictionMark.Match(l) is { Success: true } m ? (m.Groups[1].Value, Bullet.Replace(WithoutMarks(l), "").Trim()) : default)
            .Where(c => c.Item1 != null).ToList();

    /// <summary>The notes of the facts of a card (K5): the ids of their marks, each once.</summary>
    public static List<Guid> FactNotes(string description)
    {
        var ids = new List<Guid>();
        foreach (Match match in FactMark.Matches(description ?? ""))
            foreach (var part in match.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (Guid.TryParse(part, out var id) && !ids.Contains(id))
                    ids.Add(id);
        return ids;
    }

    /// <summary>The fingerprints of the contradictions of a card (K18), in their order.</summary>
    public static List<string> ContradictionMarks(string description) =>
        ContradictionMark.Matches(description ?? "").Select(m => m.Groups[1].Value).Distinct().ToList();

    /// <summary>
    /// The other cards related to one (K4): the ones with MinCommonSources sources or more in common with it, the most first (at most
    /// MaxRelated). Computed by KNote from the headers.
    /// </summary>
    public static List<Related> RelatedOf(Guid noteId, IEnumerable<Guid> sources, IEnumerable<KnowledgeCardInfoDto> cards)
    {
        var mine = (sources ?? Enumerable.Empty<Guid>()).ToHashSet();
        if (mine.Count == 0)
            return new List<Related>();
        return (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>())
            .Where(c => c.NoteId != noteId && c.Header?.Sources != null)
            .Select(c => new Related(c.NoteNumber, c.Name, c.Header.Sources.Select(s => s.NoteId).Distinct().Count(mine.Contains)))
            .Where(r => r.Common >= MinCommonSources)
            .OrderByDescending(r => r.Common).ThenBy(r => r.NoteNumber)
            .Take(MaxRelated)
            .ToList();
    }

    private static string Header(KnowledgeCardHeaderDto header) =>
        $"<!-- {MarkerName} {JsonSerializer.Serialize(header, JsonOptions)} -->\n";

    private static string EmptyPeopleNotes() => $"{PeopleNotesHeading}\n\n{PeopleNotesHelp}\n";

    private static string Data(string name, IReadOnlyList<string> classes, int read, int found, KnowledgeCardSaveDto card, DateTime date, int leftOut,
        int overTheLimit, int maxFacts, int? readNow = null)
    {
        var text = new StringBuilder($"> Knowledge card of KNote Atlas: «{PeriodSummaryRules.Line(name)}»");
        if (classes?.Count > 0)
            text.Append($" · {string.Join(", ", classes)}");
        if (readNow is int again)
            text.Append($"\n>\n> {PeriodSummaryRules.Notes(read)} · brought up to date: {(again == 0 ? "no note read again" : $"{PeriodSummaryRules.Notes(again)} read")} · {card.Model} · {date:yyyy-MM-dd}");
        else
            text.Append($"\n>\n> {PeriodSummaryRules.Notes(read)} read of {Math.Max(found, read):N0} found · {card.Model} · {date:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(card.Language))
            text.Append($" · {card.Language.Trim()}");
        text.Append($" · {(card.Calls == 1 ? "1 call" : $"{card.Calls:N0} calls")} to the model");
        if (leftOut > 0)
            text.Append($" · {(leftOut == 1 ? "1 fact" : $"{leftOut:N0} facts")} left out: without a note read");
        if (overTheLimit > 0)
            text.Append($" · {(overTheLimit == 1 ? "1 fact" : $"{overTheLimit:N0} facts")} left out: over the limit of {maxFacts}");
        return text.ToString();
    }

    // Each contradiction with the mark of its fingerprint (ContradictionHash).
    private static string ContradictionsWithMarks(string contradictions)
    {
        var lines = new List<string>();
        foreach (var raw in (contradictions ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            var line = ReviewedMark.Replace(ContradictionMark.Replace(raw, ""), "").TrimEnd();
            if (line.Trim().Length == 0 || IsNothing(Bullet.Replace(line, "")))
                continue;
            var isItem = Bullet.IsMatch(line);
            lines.Add(isItem ? $"{line} <!-- knt-contradiction {ContradictionHash(line)} -->" : line);
        }
        return string.Join("\n", lines);
    }

    /// <summary>The fingerprint of a contradiction (K18): its text, without its marks, list mark and spaces, without case.</summary>
    public static string ContradictionHash(string line)
    {
        var text = Bullet.Replace(ReviewedMark.Replace(ContradictionMark.Replace(line ?? "", ""), ""), "");
        text = Regex.Replace(text, @"\s+", " ").Trim().ToLowerInvariant();
        return NoteRelevanceRules.ContentHash("", text);
    }

    // The contradictions with «(reviewed)» after the ones reviewed, before their mark; any other «(reviewed)» taken away.
    private static string WithReviewedMarks(string contradictions, ISet<string> reviewed) =>
        string.Join("\n", (contradictions ?? "").Split('\n').Select(line => WithReviewedMark(line, reviewed)));

    private static string WithReviewedMark(string line, ISet<string> reviewed)
    {
        var mark = ContradictionMark.Match(line);
        if (!mark.Success)
            return line;
        var text = ReviewedMark.Replace(line[..mark.Index], "").TrimEnd();
        return reviewed.Contains(mark.Groups[1].Value) ? $"{text} {ReviewedText} {line[mark.Index..]}" : $"{text} {line[mark.Index..]}";
    }

    /// <summary>
    /// The text of a card with one of its contradictions marked as reviewed (K18, 5.4b): its fingerprint in the header and «(reviewed)»
    /// after its text; with a comment, a line in «People's notes» that quotes it («Reviewed contradiction «…» (who, date): comment»). Null
    /// if the card has no header or no such contradiction. It is KNote's writing, done for who reviews: a card as KNote wrote it (or kept as
    /// edited) stays so, and the comment is not a change of «People's notes» that brings the card up to date.
    /// </summary>
    public static string MarkReviewed(string description, string hash, string comment, string user, DateTime date)
    {
        var header = ReadHeader(description);
        var quote = ContradictionLines(description).FirstOrDefault(c => c.Hash == hash).Text;
        if (header == null || quote == null)
            return null;
        var asWritten = IsAsWritten(description);
        var kept = IsEditKept(description);
        var peopleAsTheyWere = header.PeopleNotesHash != null && header.PeopleNotesHash == PeopleNotesHash(description);
        if (!header.ReviewedContradictions.Contains(hash))
            header.ReviewedContradictions.Add(hash);
        var reviewed = header.ReviewedContradictions.ToHashSet();

        var text = string.Join("\n", WithoutHeader(description).Replace("\r\n", "\n").Split('\n')
            .Select(line => ContradictionMark.Match(line) is { Success: true } m && m.Groups[1].Value == hash ? WithReviewedMark(line, reviewed) : line));
        var said = Regex.Replace(comment ?? "", @"\s+", " ").Trim();
        if (said.Length > 0)
        {
            if (!PeopleHeading.IsMatch(text))
                text = text.TrimEnd() + "\n\n" + PeopleNotesHeading + "\n";
            var quoted = quote.Length <= MaxReviewedQuoteLength ? quote : quote[..MaxReviewedQuoteLength].TrimEnd() + "…";
            var who = string.IsNullOrWhiteSpace(user) ? "" : $"{user.Trim()}, ";
            var lastLine = text.TrimEnd().Split('\n').Last();
            text = text.TrimEnd() + (Bullet.IsMatch(lastLine) ? "\n" : "\n\n") + $"- Reviewed contradiction «{quoted}» ({who}{date:yyyy-MM-dd}): {said}\n";
        }

        var written = WithHeader(text, header);
        if (asWritten)
            header.SystemHash = Hash(SystemPart(written));
        if (kept)
            header.KeptEditHash = EditHash(written);
        if (peopleAsTheyWere)
            header.PeopleNotesHash = PeopleNotesHash(written);
        return WithHeader(written, header);
    }

    private static string RelatedText(IReadOnlyList<Related> related, string mark) =>
        string.Join("\n", (related ?? new List<Related>()).Select(r =>
            $"- {PeriodSummaryRules.Label(r.NoteNumber, mark)} {PeriodSummaryRules.Line(r.Name)} ({r.Common} notes in common)"));

    // The words after which the citations at the end of a line are part of the sentence («according to #12»): they stay as they are.
    private static readonly HashSet<string> CitingWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "según", "segun", "en", "de", "del", "por", "desde", "con", "como", "ver", "véase", "y", "o", "e", "a", "al",
        "in", "of", "by", "from", "see", "per", "cf", "and", "or", "to", "at", "on", "with", "as"
    };

    /// <summary>
    /// A line with the citations at its end in brackets before its full stop, the same in every card: «It was launched. #12, #13» and
    /// «It was launched #12» become «It was launched (#12, #13).» and «It was launched (#12)». Citations that are part of the sentence
    /// («according to #12») and the ones already in brackets stay as they are.
    /// </summary>
    public static string CitationsInBrackets(string line, string mark = NoteCitationLinker.DefaultMark)
    {
        if (string.IsNullOrWhiteSpace(line))
            return line ?? "";
        var m = Regex.Escape(mark);
        var tail = Regex.Match(line, $@"(?<cites>{m}\d+(?:\s*[,;]?\s*{m}\d+)*)\s*(?<stop>\.)?\s*$");
        if (!tail.Success)
            return line;
        var before = line[..tail.Index].TrimEnd();
        if (before.Length == 0)
            return line;
        var cites = string.Join(", ", Regex.Matches(tail.Groups["cites"].Value, $@"{m}\d+").Select(c => c.Value));
        if (before[^1] is '.' or ';' or ':')
            return $"{before[..^1].TrimEnd()} ({cites}).";
        if (Regex.Match(before, @"(\p{L}+)$") is { Success: true } word && CitingWords.Contains(word.Value))
            return line;
        if (before[^1] is ',' or '(')
            return line;
        return $"{before} ({cites}){(tail.Groups["stop"].Success ? "." : "")}";
    }

    /// <summary>The items of a list with their citations in brackets (CitationsInBrackets); the other lines as they are.</summary>
    public static string ListCitationsInBrackets(string text, string mark = NoteCitationLinker.DefaultMark) =>
        string.Join("\n", (text ?? "").Replace("\r\n", "\n").Split('\n')
            .Select(line => Bullet.IsMatch(line) ? CitationsInBrackets(line.TrimEnd(), mark) : line));

    /// <summary>
    /// The timeline of a card, one event per line as «- date: what happened (#12)»: only lines that start with a date (yyyy, yyyy-mm or
    /// yyyy-mm-dd); a date the AI wrote otherwise («1996-late») stays with what is right of it (1996); a line without a date is left out.
    /// </summary>
    public static string TimelineLines(string timeline, string mark = NoteCitationLinker.DefaultMark)
    {
        var lines = new List<string>();
        foreach (var raw in (timeline ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            var line = Bullet.Replace(raw, "").Trim();
            var dated = TimelineDate.Match(line);
            if (!dated.Success)
                continue;
            var date = dated.Groups["year"].Value;
            if (int.TryParse(dated.Groups["month"].Value, out var month) && month is >= 1 and <= 12)
            {
                date += $"-{month:00}";
                if (int.TryParse(dated.Groups["day"].Value, out var day) && day >= 1 && day <= DateTime.DaysInMonth(int.Parse(date[..4]), month))
                    date += $"-{day:00}";
            }
            var what = dated.Groups["what"].Value.Trim();
            if (what.Length > 0)
                lines.Add($"- {date}: {CitationsInBrackets(what, mark)}");
        }
        return string.Join("\n", lines);
    }

    private static readonly Regex TimelineDate = new(
        @"^\**(?<year>\d{4})(?:-(?<month>\d{2})(?:-(?<day>\d{2}))?)?[^:\s]*\**\s*:\s*(?<what>.+)$", RegexOptions.Compiled);

    private static bool IsNothing(string text) =>
        Regex.IsMatch(text.Trim(), @"^(?:none(?:\s+found)?|nothing|n/?a|no\s+contradictions?(?:\s+found)?|no\s+facts?)[\s.!]*$", RegexOptions.IgnoreCase);

    private static string Or(string text, string otherwise) => string.IsNullOrWhiteSpace(text) ? otherwise : text.Trim();
}
