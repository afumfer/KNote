using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// The catalog of the knowledge base (stage 5, K3): a note of the system that KNote writes again, without the AI, each time a card changes.
/// One table per class (the ones of the profile first, in its order; then the others), a card in each of its classes; «Without class»;
/// and the archived ones at the end. Each card cited (a link to it), with its sources and the day it was last written.
/// </summary>
public static class KnowledgeCatalog
{
    public const string HelpComment = "<!-- The catalog of the knowledge base: KNote writes it again each time a card changes. Changes made here are lost. -->";
    public const string WithoutClassHeading = "## Without class";
    public const string ArchivedHeading = "## Archived";
    public const string NoCards = "No cards yet.";

    public static string Build(IEnumerable<KnowledgeCardInfoDto> cards, IEnumerable<string> profileClasses, DateTime date,
        string mark = NoteCitationLinker.DefaultMark)
    {
        var all = (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>()).ToList();
        var active = all.Where(c => !c.IsArchived).ToList();
        var archived = all.Where(c => c.IsArchived).ToList();

        var text = new StringBuilder(HelpComment).Append("\n\n");
        text.Append($"> {(all.Count == 1 ? "1 card" : $"{all.Count:N0} cards")}");
        if (archived.Count > 0)
            text.Append($" ({archived.Count:N0} archived)");
        text.Append($" · {date:yyyy-MM-dd}\n\n");
        if (all.Count == 0)
            return text.Append(NoCards).Append('\n').ToString();

        foreach (var name in Classes(active, profileClasses))
        {
            var ofClass = active.Where(c => (c.Classes ?? new List<string>()).Any(k => KnowledgeClasses.Same(k, name))).ToList();
            text.Append($"## {name}\n\n").Append(Table(ofClass, mark)).Append("\n\n");
        }
        var withoutClass = active.Where(c => !(c.Classes ?? new List<string>()).Any(k => !string.IsNullOrWhiteSpace(k))).ToList();
        if (withoutClass.Count > 0)
            text.Append(WithoutClassHeading).Append("\n\n").Append(Table(withoutClass, mark)).Append("\n\n");
        if (archived.Count > 0)
            text.Append(ArchivedHeading).Append("\n\n").Append(Table(archived, mark)).Append("\n\n");
        return text.ToString().TrimEnd() + "\n";
    }

    /// <summary>The classes the active cards have: the ones of the profile in its order, then the others by name; as the profile writes them.</summary>
    public static List<string> Classes(IReadOnlyList<KnowledgeCardInfoDto> cards, IEnumerable<string> profileClasses)
    {
        var profile = (profileClasses ?? Enumerable.Empty<string>()).ToList();
        var used = KnowledgeClasses.AsInProfile(cards.SelectMany(c => c.Classes ?? new List<string>()), profile);
        return profile.Where(p => used.Any(u => KnowledgeClasses.Same(u, p)))
            .Concat(used.Where(u => !profile.Any(p => KnowledgeClasses.Same(u, p))).OrderBy(u => GlossaryTable.Normalize(u), StringComparer.Ordinal))
            .ToList();
    }

    private static string Table(IEnumerable<KnowledgeCardInfoDto> cards, string mark)
    {
        var text = new StringBuilder("| Card | Sources | Written |\n|---|---|---|\n");
        foreach (var card in cards.OrderBy(c => GlossaryTable.Normalize(c.Name), StringComparer.Ordinal).ThenBy(c => c.NoteNumber))
        {
            var written = card.IsWritten ? $"{card.Header.Date:yyyy-MM-dd}" : "not yet";
            if (card.EditedByHand)
                written += " · edited by hand";
            text.Append($"| {PeriodSummaryRules.Label(card.NoteNumber, mark)} {Cell(card.Name)} | {card.Sources:N0} | {written} |\n");
        }
        return text.ToString().TrimEnd();
    }

    private static string Cell(string text) => PeriodSummaryRules.Line(text).Replace("|", "\\|");
}
