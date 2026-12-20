using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>A row of the list of cards of the section «Knowledge base»: the group it is shown in (a class, «Without class», «Archived») and its card.</summary>
public sealed record KnowledgeSectionRow(string Group, KnowledgeCardInfoDto Card);

/// <summary>
/// The section «Knowledge base» of KNote Atlas (5.4), the same in both apps: the cards grouped as the catalog does (K3; a card in each of
/// its classes), their texts, the line of the job «Knowledge base», what «Write now», «Update now», «Rewrite» and «Archive» ask or say,
/// the notes to start from of a new card and the request that writes a card in the queue of the summaries (K15).
/// </summary>
public static class KnowledgeSectionRules
{
    public static string WithoutClass => KntTexts.KnowledgeSection_WithoutClass;
    public static string Archived => KntTexts.KnowledgeSection_Archived;
    public static string WriteNow => KntTexts.KnowledgeSection_WriteNow;
    public static string UpdateNow => KntTexts.KnowledgeSection_UpdateNow;
    public static string ChooseACard => KntTexts.KnowledgeSection_ChooseACard;
    public static string NoCards => KntTexts.KnowledgeSection_NoCardsYetNewCardCreates;
    public static string Help => KntTexts.KnowledgeSection_TheCardsOfTheKnowledgeBase;
    public static string SettingsHelp => KntTexts.KnowledgeSection_HowTheCardsAreWrittenTheir;
    public static string NewCardText => KntTexts.KnowledgeSection_NewCard;
    public static string Open => KntTexts.ExtractionSection_Open;
    public static string OpenCatalog => KntTexts.KnowledgeSection_OpenTheCatalog;
    public static string ArchiveText => KntTexts.KnowledgeSection_Archive;
    public static string ReactivateText => KntTexts.KnowledgeSection_Reactivate;
    public static string Refresh => KntTexts.ExtractionSection_Refresh;
    public static string Checking => KntTexts.KnowledgeSection_SearchingTheNotesOfTheCard;
    public static string ManageAction => KntTexts.KnowledgeSection_ManagingTheKnowledgeBase;

    /// <summary>
    /// The rows of the list: the classes of the active cards (the ones of the profile in its order, then the others by name), «Without
    /// class» and «Archived» last; by name in each group.
    /// </summary>
    public static List<KnowledgeSectionRow> Rows(IEnumerable<KnowledgeCardInfoDto> cards, IEnumerable<string> profileClasses)
    {
        var all = (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>()).Where(c => c != null).ToList();
        var active = all.Where(c => !c.IsArchived).ToList();
        var rows = new List<KnowledgeSectionRow>();
        foreach (var name in KnowledgeCatalog.Classes(active, profileClasses))
            rows.AddRange(ByName(active.Where(c => (c.Classes ?? new List<string>()).Any(k => KnowledgeClasses.Same(k, name))))
                .Select(c => new KnowledgeSectionRow(name, c)));
        rows.AddRange(ByName(active.Where(c => !(c.Classes ?? new List<string>()).Any(k => !string.IsNullOrWhiteSpace(k))))
            .Select(c => new KnowledgeSectionRow(WithoutClass, c)));
        rows.AddRange(ByName(all.Where(c => c.IsArchived)).Select(c => new KnowledgeSectionRow(Archived, c)));
        return rows;
    }

    private static IEnumerable<KnowledgeCardInfoDto> ByName(IEnumerable<KnowledgeCardInfoDto> cards) =>
        cards.OrderBy(c => GlossaryTable.Normalize(c.Name), StringComparer.Ordinal).ThenBy(c => c.NoteNumber);

    /// <summary>The line over the list: how many cards, and the ones archived, not written yet or edited by hand.</summary>
    public static string Summary(IEnumerable<KnowledgeCardInfoDto> cards)
    {
        var all = (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>()).Where(c => c != null).ToList();
        if (all.Count == 0)
            return NoCards;
        var parts = new List<string> { all.Count == 1 ? KntTexts.KnowledgeSection_1Card : string.Format(KntTexts.KnowledgeSection_Cards, all.Count) };
        var archived = all.Count(c => c.IsArchived);
        var notWritten = all.Count(c => !c.IsArchived && !c.IsWritten);
        var edited = all.Count(c => !c.IsArchived && c.IsWritten && c.EditedByHand);
        if (archived > 0)
            parts.Add(string.Format(KntTexts.KnowledgeSection_Archived2, archived));
        if (notWritten > 0)
            parts.Add(string.Format(KntTexts.KnowledgeSection_NotWrittenYet, notWritten));
        if (edited > 0)
            parts.Add(string.Format(KntTexts.KnowledgeSection_EditedByHand, edited));
        return string.Join(" · ", parts);
    }

    /// <summary>The classes of a card, as one text.</summary>
    public static string Classes(KnowledgeCardInfoDto card) =>
        string.Join(", ", (card?.Classes ?? new List<string>()).Where(c => !string.IsNullOrWhiteSpace(c)));

    /// <summary>When a card was last written (local time), or «Not yet».</summary>
    public static string Written(KnowledgeCardInfoDto card) =>
        card?.Header?.Date is DateTime date ? $"{date:yyyy-MM-dd HH:mm}" : KntTexts.Job_NotYet;

    /// <summary>The model a card was last written with (empty if never written).</summary>
    public static string Model(KnowledgeCardInfoDto card) => card?.IsWritten == true ? card.Header.Model ?? "" : "";

    /// <summary>The mark of a card in the list: archived, not written yet or edited by hand, and the notes added that it has
    /// not read yet (empty for the others).</summary>
    public static string Mark(KnowledgeCardInfoDto card)
    {
        if (card == null)
            return "";
        if (card.IsArchived)
            return KntTexts.KnowledgeSection_Archived;
        if (!card.IsWritten)
            return KntTexts.KnowledgeSection_NotWrittenYet2;
        var pending = KnowledgeAddRules.Pending(card.Header).Count;
        return string.Join(" · ", new[]
        {
            !card.EditedByHand ? null : card.EditKept ? KntTexts.KnowledgeSection_EditedByHandKept : KntTexts.KnowledgeSection_EditedByHand2,
            pending == 0 ? null : pending == 1 ? KntTexts.KnowledgeSection_1NoteToRead : string.Format(KntTexts.KnowledgeSection_NotesToRead, pending)
        }.Where(m => m != null));
    }

    /// <summary>The text of the action that writes a card: «Write now» before its first writing, «Update now» after it.</summary>
    public static string WriteLabel(KnowledgeCardInfoDto card) => card?.IsWritten == true ? UpdateNow : WriteNow;

    /// <summary>
    /// Why a card can't be written now, or null: none chosen, archived (K19), or edited by hand without «Rewrite» (K7: KNote doesn't
    /// write over what a person wrote unless it is asked).
    /// </summary>
    public static string WriteError(KnowledgeCardInfoDto card, bool rewrite)
    {
        if (card == null)
            return ChooseACard;
        if (card.IsArchived)
            return string.Format(KntTexts.KnowledgeSection_IsArchivedReactivateItToWrite, card.Name);
        if (!rewrite && card.IsWritten && card.EditedByHand)
            return string.Format(KntTexts.KnowledgeSection_WasEditedByHandKNoteNo, card.Name);
        return null;
    }

    /// <summary>What «Rewrite» asks before writing a card again from all its notes.</summary>
    public static string RewriteQuestion(KnowledgeCardInfoDto card)
    {
        var question = string.Format(KntTexts.KnowledgeSection_RewriteFromAllItsNotesThe, card?.Name);
        if (card?.EditedByHand == true && card.IsWritten)
            question += KntTexts.KnowledgeSection_TheChangesMadeByHandIn;
        return question;
    }

    /// <summary>
    /// What «Write now», «Update now» or «Rewrite» asks once its estimate is known (its notes found without the AI): the action, what
    /// «Rewrite» does, and what it takes.
    /// </summary>
    public static string WriteQuestion(KnowledgeCardInfoDto card, bool rewrite, DocumentProcessEstimateDto estimate, string providerName)
    {
        var lines = estimate == null ? "" : string.Join("\n", SummaryTexts.EstimateLines(estimate, providerName));
        var question = rewrite ? RewriteQuestion(card) : $"{WriteLabel(card)}: «{card?.Name}»?";
        return lines.Length == 0 ? question : $"{question}\n\n{lines}";
    }

    /// <summary>The title of the question of the action (its text).</summary>
    public static string WriteTitle(KnowledgeCardInfoDto card, bool rewrite) => rewrite ? Rewrite : WriteLabel(card);

    public static string Rewrite => KntTexts.KnowledgeSection_Rewrite;

    /// <summary>What «Archive» asks.</summary>
    public static string ArchiveQuestion(KnowledgeCardInfoDto card) =>
        string.Format(KntTexts.KnowledgeSection_ArchiveItIsNoLongerBrought, card?.Name);

    /// <summary>
    /// The line of the job «Knowledge base» (K14): off, with who turns it on; on, with its last run and its next one (or who runs it).
    /// </summary>
    public static string JobLine(JobScheduledDto row)
    {
        var name = string.Format(KntTexts.KnowledgeSection_TheJob, JobTexts.KindName(JobKinds.KnowledgeMaintenance));
        if (row?.Settings?.Enabled != true)
            return string.Format(KntTexts.KnowledgeSection_IsOffTheCardsAreOnly, name, WriteNow);
        var line = string.Format(KntTexts.KnowledgeSection_IsOnLastRun, name, JobTexts.LastRun(row.LastRun));
        var state = row.RunsHere ? JobTexts.ScheduledState(row) : row.Progress;
        if (!string.IsNullOrWhiteSpace(state))
            line += $" · {state}";
        else if (!row.RunsHere && !string.IsNullOrWhiteSpace(row.HandledBy))
            line += $" · {row.HandledBy}";
        return line;
    }

    /// <summary>The row of the job «Knowledge base» among the rows of Scheduled, or null.</summary>
    public static JobScheduledDto JobRow(IEnumerable<JobScheduledDto> rows) =>
        (rows ?? Enumerable.Empty<JobScheduledDto>()).FirstOrDefault(r => string.Equals(r?.Kind, JobKinds.KnowledgeMaintenance, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The notes to start from of a new card, as a person writes them («#12, #34 56»): their numbers, without repeating, or why they
    /// can't be read.
    /// </summary>
    public static (List<int> Numbers, string Error) StartNotes(string text)
    {
        var numbers = new List<int>();
        if (string.IsNullOrWhiteSpace(text))
            return (numbers, null);
        foreach (var part in Regex.Split(text.Trim(), @"[\s,;]+").Where(p => p.Length > 0))
        {
            var digits = part.TrimStart('#');
            if (!int.TryParse(digits, out var number) || number <= 0)
                return (new List<int>(), string.Format(KntTexts.KnowledgeSection_IsNotTheNumberOfA, part));
            if (!numbers.Contains(number))
                numbers.Add(number);
        }
        return (numbers, null);
    }

    /// <summary>
    /// The card «New card…» asks for (K1, K8): its name, the classes checked and the others written (separated by commas, without
    /// repeating), and the notes to start from by their numbers; null with why not (the name, or the notes).
    /// </summary>
    public static KnowledgeCardNewDto NewCard(string name, IEnumerable<string> checkedClasses, string otherClasses, string startNotes,
        IEnumerable<KnowledgeCardInfoDto> cards, out string error)
    {
        error = KnowledgeRules.NameError(name, cards);
        if (error != null)
            return null;
        var (numbers, notesError) = StartNotes(startNotes);
        if (notesError != null)
        {
            error = notesError;
            return null;
        }
        var classes = new List<string>();
        foreach (var value in (checkedClasses ?? Enumerable.Empty<string>()).Concat((otherClasses ?? "").Split(',')))
        {
            var clean = KnowledgeClasses.Clean(value);
            if (!string.IsNullOrEmpty(clean) && !classes.Any(c => KnowledgeClasses.Same(c, clean)))
                classes.Add(clean);
        }
        return new KnowledgeCardNewDto { Name = KnowledgeRules.Name(name), Classes = classes, StartNoteNumbers = numbers };
    }

    /// <summary>The request that writes a card in the queue of the summaries (K15): with the model chosen (null: the recommended one).</summary>
    public static DocumentProcessRequestDto WriteRequest(KnowledgeCardInfoDto card, bool rewrite, string providerAlias) => new()
    {
        Kind = EnumDocumentProcessKind.KnowledgeCard,
        ProviderAlias = string.IsNullOrWhiteSpace(providerAlias) ? null : providerAlias,
        KnowledgeCard = new KnowledgeCardRequestDto { NoteId = card?.NoteId ?? Guid.Empty, Rewrite = rewrite }
    };

    /// <summary>The run of a card the section follows (5.4): as the other sections, among the cards written (the newest first).</summary>
    public static DocumentProcessProgressDto ForCards(IEnumerable<DocumentProcessProgressDto> runs) =>
        DocumentProcessRules.ForKind(runs, EnumDocumentProcessKind.KnowledgeCard);
}
