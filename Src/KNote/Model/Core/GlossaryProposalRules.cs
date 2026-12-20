using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The terms KNote proposes for the glossary (KNote Atlas, stage 5, K21-K23): the ones the AI gives when it writes a card, read with
/// tolerance («term | meaning | other ways | (#12)») and checked without the AI (written in a note it cites, not in the glossary, not
/// waiting nor dismissed), and the other names of a card a person proposes. They wait apart: only a person puts them in the glossary.
/// </summary>
public static class GlossaryProposalRules
{
    public const int MaxPerCard = 5;
    // The ones the AI is asked for: small models repeat some already known, that are left out.
    public const int MaxAsked = 8;
    public const int MaxWaiting = 50;
    public const int MaxDismissed = 1000;
    public const int MaxTermLength = 60;
    public const int MaxTermWords = 6;
    public const int MaxMeaningLength = 300;
    public const int MaxVariants = 5;
    public const int MaxNotes = 10;
    // The terms the AI is told not to propose: the ones known that the notes it reads write.
    public const int MaxKnown = 60;

    private static readonly Regex Bullet = new(@"^\s*(?:[-*+•]|\d+[.)])\s+", RegexOptions.Compiled);
    private static readonly Regex Separator = new(@"^[\s|:\-]+$", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex Nothing = new(@"^\(?(?:none|nothing|n/?a|no|-|–|—)\)?\.?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>What identifies a term: without case, accents or repeated spaces.</summary>
    public static string Key(string term) => Spaces.Replace(GlossaryTable.Normalize(term), " ");

    /// <summary>The keys of the terms of the glossary and of their variants.</summary>
    public static HashSet<string> Forms(IEnumerable<GlossaryTermDto> terms) =>
        (terms ?? Enumerable.Empty<GlossaryTermDto>()).SelectMany(t => new[] { t.Term }.Concat(t.AlsoWrittenAs ?? new List<string>()))
            .Select(Key).Where(k => k.Length > 0).ToHashSet();

    /// <summary>The terms not to propose again that these texts write: in the glossary, waiting or dismissed (MaxKnown at most).</summary>
    public static List<string> KnownIn(IEnumerable<string> texts, IEnumerable<GlossaryTermDto> glossary, GlossaryProposalsDto stored)
    {
        var text = GlossaryTable.Normalize(string.Join("\n", texts ?? Enumerable.Empty<string>()));
        return (glossary ?? Enumerable.Empty<GlossaryTermDto>()).Select(t => t.Term)
            .Concat((stored?.Proposals ?? new()).Select(p => p.Term))
            .Concat((stored?.Dismissed ?? new()).Select(d => d.Term))
            .Where(t => GlossaryTable.HasWord(text, GlossaryTable.Normalize(t)))
            .GroupBy(Key).Select(g => g.First()).Take(MaxKnown).ToList();
    }

    /// <summary>
    /// The terms the AI gave when it wrote a card, one per line as «- term | meaning | other ways | (#12)» (also «term: meaning (#12)»): only
    /// the ones with a meaning, that the text of a note they cite, of the ones read, writes as a whole word, and that are not known
    /// (known: the keys of the glossary and of what was dismissed). A variant no note writes, or known, is left out.
    /// </summary>
    public static List<GlossaryProposalDto> Read(string answer, IReadOnlyList<PeriodNoteDto> notes, IReadOnlySet<string> known,
        string mark = NoteCitationLinker.DefaultMark)
    {
        var read = (notes ?? new List<PeriodNoteDto>()).GroupBy(n => n.NoteNumber).ToDictionary(g => g.Key, g => g.First());
        var texts = new Dictionary<int, string>();
        string TextOf(int number)
        {
            if (!texts.TryGetValue(number, out var text))
            {
                var note = read[number];
                texts[number] = text = GlossaryTable.Normalize(string.Join("\n",
                    new[] { note.Topic, note.Text }.Concat(note.Tasks ?? new()).Concat(note.Resources ?? new())));
            }
            return text;
        }
        bool Writes(int number, string form) => GlossaryTable.HasWord(TextOf(number), GlossaryTable.Normalize(form));

        var proposals = new List<GlossaryProposalDto>();
        var taken = new HashSet<string>(known ?? new HashSet<string>());
        foreach (var raw in (answer ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (proposals.Count == MaxPerCard)
                break;
            if (raw.Trim().Length == 0 || Separator.IsMatch(raw))
                continue;
            var cited = NoteCitationLinker.Citations(raw, mark).Distinct().Where(read.ContainsKey).ToList();
            var cells = Cells(WithoutCitations(Bullet.Replace(raw, ""), mark));
            var term = Clean(cells.ElementAtOrDefault(0));
            var meaning = Meaning(cells.ElementAtOrDefault(1));
            if (TermError(term) != null || meaning.Length == 0 || Key(meaning) == Key(term) || taken.Contains(Key(term)))
                continue;
            var sources = cited.Where(n => Writes(n, term)).ToList();
            if (sources.Count == 0)
                continue;
            taken.Add(Key(term));
            var variants = new List<string>();
            foreach (var variant in Variants(cells.ElementAtOrDefault(2)))
                if (variants.Count < MaxVariants && !taken.Contains(Key(variant)) && read.Keys.Any(n => Writes(n, variant)) && taken.Add(Key(variant)))
                    variants.Add(variant);
            proposals.Add(new GlossaryProposalDto
            {
                Key = Key(term), Term = term, Meaning = meaning, AlsoWrittenAs = variants,
                Notes = sources.Take(MaxNotes).Select(n => new AtlasNoteRefDto
                {
                    NoteId = read[n].NoteId, NoteNumber = n, Topic = read[n].Topic, ModificationDateTime = read[n].ModificationDateTime
                }).ToList()
            });
        }
        return proposals;
    }

    /// <summary>
    /// What waits with these proposals added: one that waits already only gets the notes (its meaning, the first one); what is in the
    /// glossary (forms) now goes out; with MaxWaiting, no more until people decide. How many are new.
    /// </summary>
    public static int Add(GlossaryProposalsDto stored, IEnumerable<GlossaryProposalDto> news, IReadOnlySet<string> forms)
    {
        stored.Proposals = Waiting(stored, forms);
        var dismissed = stored.Dismissed.Select(d => d.Key).ToHashSet();
        var added = 0;
        foreach (var proposal in news ?? Enumerable.Empty<GlossaryProposalDto>())
        {
            if (forms.Contains(proposal.Key) || dismissed.Contains(proposal.Key))
                continue;
            if (stored.Proposals.FirstOrDefault(p => p.Key == proposal.Key) is { } waiting)
            {
                waiting.Notes = waiting.Notes.Concat(proposal.Notes).GroupBy(n => n.NoteId).Select(g => g.First()).Take(MaxNotes).ToList();
                continue;
            }
            if (stored.Proposals.Count >= MaxWaiting)
                continue;
            stored.Proposals.Add(proposal);
            added++;
        }
        return added;
    }

    /// <summary>Another name of a card a person proposes, in place of the one that waits with that name; also if it was dismissed before.</summary>
    public static void AddVariant(GlossaryProposalsDto stored, GlossaryProposalDto variant)
    {
        stored.Dismissed.RemoveAll(d => d.Key == variant.Key);
        stored.Proposals.RemoveAll(p => p.Key == variant.Key);
        stored.Proposals.Insert(0, variant);
    }

    /// <summary>The proposals that wait: without what is in the glossary (forms) now.</summary>
    public static List<GlossaryProposalDto> Waiting(GlossaryProposalsDto stored, IReadOnlySet<string> forms) =>
        (stored?.Proposals ?? new()).Where(p => !forms.Contains(p.Key)).ToList();

    /// <summary>A proposal out of the list; with dismiss, kept as dismissed: the AI doesn't propose it again. False: it was not there.</summary>
    public static bool Remove(GlossaryProposalsDto stored, string key, bool dismiss, DateTime date)
    {
        if (stored.Proposals.FirstOrDefault(p => p.Key == key) is not { } proposal)
            return false;
        stored.Proposals.Remove(proposal);
        if (dismiss)
            stored.Dismissed = stored.Dismissed.Where(d => d.Key != key)
                .Prepend(new GlossaryDismissedTermDto { Key = key, Term = proposal.Term, Date = date }).Take(MaxDismissed).ToList();
        return true;
    }

    /// <summary>Why a text can't be a term (or a variant, in its cell separated by commas), or null.</summary>
    public static string TermError(string term)
    {
        var clean = Clean(term);
        if (!clean.Any(char.IsLetter))
            return KntTexts.GlossaryProposal_TheTermIsRequired;
        if (clean.Length > MaxTermLength || clean.Split(' ').Length > MaxTermWords)
            return string.Format(KntTexts.GlossaryProposal_ATermHasAtMostCharacters, MaxTermLength, MaxTermWords);
        return clean.Contains(',') ? KntTexts.GlossaryProposal_ATermCanTHaveCommas : null;
    }

    /// <summary>A term in one line, without Markdown around it.</summary>
    public static string Clean(string term) => Spaces.Replace(term ?? "", " ").Trim().Trim('*', '_', '`', '"', '«', '»', '“', '”').Trim();

    /// <summary>A meaning in one line, MaxMeaningLength at most; empty, none.</summary>
    public static string Meaning(string meaning)
    {
        var clean = Spaces.Replace(meaning ?? "", " ").Trim().TrimStart('-', '–', '—', ':').Trim();
        if (Nothing.IsMatch(clean))
            return "";
        return clean.Length <= MaxMeaningLength ? clean : clean[..(MaxMeaningLength - 1)].TrimEnd() + "…";
    }

    /// <summary>The other ways of writing a term, separated by commas, each one once.</summary>
    public static List<string> Variants(string variants) =>
        (variants ?? "").Split(',').Select(Clean).Where(v => !Nothing.IsMatch(v) && TermError(v) == null)
            .GroupBy(Key).Select(g => g.First()).ToList();

    // The cells of a line; without pipes, the term and its meaning after the first colon.
    private static List<string> Cells(string line)
    {
        var text = line.Trim();
        if (text.Contains('|'))
            return MarkdownTable.Cells(text);
        var colon = text.IndexOf(':');
        return colon <= 0 ? new List<string>() : new List<string> { text[..colon], text[(colon + 1)..] };
    }

    private static string WithoutCitations(string text, string mark)
    {
        var cite = Regex.Escape(NoteCitationLinker.NormalizeMark(mark)) + @"\d+";
        var without = Regex.Replace(text, $@"\s*[(\[]\s*{cite}(?:\s*[,;]?\s*{cite})*\s*[)\]]", "", RegexOptions.IgnoreCase);
        return Regex.Replace(without, $@"\s*{cite}(?:\s*[,;]?\s*{cite})*", "", RegexOptions.IgnoreCase);
    }
}
