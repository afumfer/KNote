using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// The section «Extract knowledge» of the two apps (KNote Atlas, stage 5, 5.2, CU-33): its texts, the request it sends and «Review
/// sources…» (K27): the notes found, checked as KNote would read them; what the person changes is only for this extraction (it is not
/// kept as corrections of the selection).
/// </summary>
public static class ExtractionSectionRules
{
    public const string Help =
        "Ask for what you want to know: the AI splits it in concepts, KNote finds the notes that talk about them (by meaning, by words " +
        "and one step out, the ones related to or cited by them) and the AI writes what they say in a new note, citing them. The notes " +
        "don't change.";
    public const string RequestHelp = "What you want to know, as you would ask a person who has read your notes.";
    public const string SearchInHelp = "The folder and its subfolders.";
    public const string PeriodHelp = "Optional: only the notes modified from, until or between these dates.";
    public const string SaveInHelp = "Empty: the folder «KNote Summary».";
    public const string LanguageHelp = "Empty: the language of the request.";
    public const string AllFolders = "All folders";
    public const string RecommendedModel = "The repository's recommended model";
    public const string Extract = "Extract";
    public const string ReviewSources = "Review sources…";
    public const string ReviewTitle = "Review sources";
    public const string EstimateFirst = "Estimate it to see and review the notes it will read.";

    public static string DefaultSaveFolder => KntConst.SummaryFolderName;

    public static IReadOnlyList<EnumExtractionFormat> Formats { get; } = Enum.GetValues<EnumExtractionFormat>();

    /// <summary>
    /// The extraction the section asks for: its fields and, from its estimate, the concepts (not planned again) and the notes chosen in
    /// «Review sources…» (null: the ones KNote finds).
    /// </summary>
    public static ExtractionRequestDto Request(string request, EnumExtractionFormat format, int words, Guid? searchFolderId, DateTime? from,
        DateTime? to, Guid? folderId, List<ExtractionConceptDto> concepts = null, List<Guid> sourceNoteIds = null) => new()
    {
        Request = request?.Trim(),
        Format = format,
        Words = ExtractionDocument.ClampWords(words),
        SearchFolderId = searchFolderId,
        From = from?.Date,
        To = to?.Date,
        FolderId = folderId,
        Concepts = concepts,
        SourceNoteIds = sourceNoteIds
    };

    /// <summary>Why the period can't be searched, or null.</summary>
    public static string PeriodError(DateTime? from, DateTime? to) =>
        from != null && to != null && from.Value.Date > to.Value.Date ? "The period ends before it starts." : null;

    /// <summary>Why the fields can't be estimated or extracted, or null.</summary>
    public static string Error(string request, DateTime? from, DateTime? to) =>
        ExtractionPlanRules.RequestError(request) ?? PeriodError(from, to);

    /// <summary>Why a note found is a source, for the list of «Review sources…»: how it was found and, if it is not read, why not.</summary>
    public static string ReviewReason(ExtractionSourceDto source, string mark = NoteCitationLinker.DefaultMark)
    {
        var reason = ExtractionSourceRules.ReasonText(source, mark);
        if (source.Decision == EnumSelectionDecision.Out)
            return $"{reason}. Left out: {source.SelectionReason}";
        if (!source.Included)
            return $"{reason}. Left out by the limit of {ExtractionSourceRules.MaxSources}";
        return reason;
    }

    /// <summary>
    /// The notes chosen in «Review sources…», in the order of the sources: null if every box is as KNote decides (the extraction finds them
    /// again), else the ones checked.
    /// </summary>
    public static List<Guid> Chosen(IEnumerable<ExtractionSourceDto> sources, Func<ExtractionSourceDto, bool> isChecked)
    {
        var list = (sources ?? Enumerable.Empty<ExtractionSourceDto>()).ToList();
        if (list.All(s => isChecked(s) == s.Included))
            return null;
        return list.Where(isChecked).Select(s => s.NoteId).ToList();
    }

    /// <summary>How many notes will be read of the ones found, as «Review sources…» says it while the boxes change.</summary>
    public static string ReviewCountText(int checkedCount, int found, int kNoteNotes)
    {
        var read = Math.Min(checkedCount, ExtractionSourceRules.MaxSources);
        var text = $"{read:N0} of {found:N0} notes found will be read";
        if (checkedCount > ExtractionSourceRules.MaxSources)
            text += $" (at most {ExtractionSourceRules.MaxSources}: the first ones of the list)";
        if (kNoteNotes > 0)
            text += $"; KNote's own notes found, never read: {kNoteNotes:N0}";
        return text + ".";
    }

    /// <summary>The line under the estimate once the sources were reviewed.</summary>
    public static string ReviewedText(int chosen) =>
        $"Sources reviewed: {Math.Min(chosen, ExtractionSourceRules.MaxSources):N0} notes will be read, as you chose.";

    /// <summary>Why the estimate is gone: a field changed after it (an estimate is of the fields as they were). field: its label.</summary>
    public static string DiscardedText(string field) =>
        $"The estimate was discarded: «{field}» changed. Estimate it again to see the notes it will read.";
}
