using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The rules of the knowledge base (stage 5): the name of a card (K1: unique among the cards, compared without case or accents) and its
/// settings (K36: validated, kept between their limits).
/// </summary>
public static class KnowledgeRules
{
    public const int MaxNameLength = 120;
    public const int MaxLanguageLength = 40;

    /// <summary>Why a card can't have this name, or null.</summary>
    public static string NameError(string name, IEnumerable<KnowledgeCardInfoDto> cards, Guid? noteId = null)
    {
        var line = Name(name);
        if (line.Length == 0)
            return KntTexts.Knowledge_WriteTheNameOfTheCard;
        if (line.Length > MaxNameLength)
            return string.Format(KntTexts.Knowledge_TheNameOfACardHas, MaxNameLength);
        var same = (cards ?? Enumerable.Empty<KnowledgeCardInfoDto>())
            .FirstOrDefault(c => c.NoteId != noteId && SameName(c.Name, line));
        return same != null ? string.Format(KntTexts.Knowledge_ThereIsACardAlready, same.Name, same.NoteNumber) : null;
    }

    /// <summary>The name of a card as it is kept: in one line, without repeated spaces or spaces at its ends.</summary>
    public static string Name(string name) => Regex.Replace(PeriodSummaryRules.Line(name), @"\s+", " ");

    /// <summary>Two names of cards are the same without case or accents (K1).</summary>
    public static bool SameName(string a, string b) =>
        string.Equals(GlossaryTable.Normalize(Name(a)), GlossaryTable.Normalize(Name(b)), StringComparison.Ordinal);

    /// <summary>Why the settings can't be saved (each one), or none.</summary>
    public static List<string> SettingsErrors(KnowledgeSettingsDto settings)
    {
        var errors = new List<string>();
        if (settings == null)
        {
            errors.Add(KntTexts.Knowledge_TheSettingsOfTheKnowledgeBase);
            return errors;
        }
        if ((settings.Language?.Trim().Length ?? 0) > MaxLanguageLength)
            errors.Add(string.Format(KntTexts.Knowledge_TheLanguageHasAtMostCharacters, MaxLanguageLength));
        if (settings.Words < KnowledgeSettingsDto.MinWords || settings.Words > KnowledgeSettingsDto.MaxWords)
            errors.Add(string.Format(KntTexts.Knowledge_TheWordsOfACardGo, KnowledgeSettingsDto.MinWords, KnowledgeSettingsDto.MaxWords));
        if (settings.MaxSources < KnowledgeSettingsDto.MinSources || settings.MaxSources > KnowledgeSettingsDto.MaxSourcesLimit)
            errors.Add(string.Format(KntTexts.Knowledge_TheNotesACardReadsGo, KnowledgeSettingsDto.MinSources, KnowledgeSettingsDto.MaxSourcesLimit));
        return errors;
    }

    /// <summary>The settings as they are kept and used: the language without spaces at its ends (empty, none), the rest within its limits.</summary>
    public static KnowledgeSettingsDto Normalized(KnowledgeSettingsDto settings) => new()
    {
        Language = string.IsNullOrWhiteSpace(settings?.Language) ? null : settings.Language.Trim(),
        Words = Math.Clamp(settings?.Words is int words && words > 0 ? words : KnowledgeSettingsDto.DefaultWords, KnowledgeSettingsDto.MinWords, KnowledgeSettingsDto.MaxWords),
        MaxSources = Math.Clamp(settings?.MaxSources is int sources && sources > 0 ? sources : KnowledgeSettingsDto.MaxSourcesLimit,
            KnowledgeSettingsDto.MinSources, KnowledgeSettingsDto.MaxSourcesLimit)
    };
}
