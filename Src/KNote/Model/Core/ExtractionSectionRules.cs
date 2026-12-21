using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The section «Extract knowledge» of the two apps (KNote Atlas, stage 5, 5.2, CU-33): its texts, the request it sends and «Review
/// sources…» (K27): the notes found, checked as KNote would read them; what the person changes is only for this extraction (it is not
/// kept as corrections of the selection).
/// </summary>
public static class ExtractionSectionRules
{
    public static string Help => KntTexts.ExtractionSection_AskForWhatYouWantTo;
    public static string RequestHelp => KntTexts.ExtractionSection_WhatYouWantToKnowAs;
    public static string SearchInHelp => KntTexts.ExtractionSection_TheFolderAndItsSubfolders;
    public static string PeriodHelp => KntTexts.ExtractionSection_OptionalOnlyTheNotesModifiedFrom;
    public static string SaveInHelp => KntTexts.ExtractionSection_EmptyTheFolderKNoteSummary;
    public static string LanguageHelp => KntTexts.ExtractionSection_EmptyTheLanguageOfTheRequest;
    public static string AllFolders => KntTexts.ScheduledSummary_AllFolders;
    public static string RecommendedModel => KntTexts.ExtractionSection_TheRepositorySRecommendedModel;
    public static string Extract => KntTexts.ExtractionSection_Extract;
    public static string ReviewSources => KntTexts.ExtractionSection_ReviewSources;
    public static string ReviewTitle => KntTexts.ExtractionSection_ReviewSources2;
    public static string EstimateFirst => KntTexts.ExtractionSection_EstimateItToSeeAndReview;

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
        from != null && to != null && from.Value.Date > to.Value.Date ? KntTexts.ExtractionSection_ThePeriodEndsBeforeItStarts : null;

    /// <summary>Why the fields can't be estimated or extracted, or null.</summary>
    public static string Error(string request, DateTime? from, DateTime? to) =>
        ExtractionPlanRules.RequestError(request) ?? PeriodError(from, to);

    /// <summary>Why a note found is a source, for the list of «Review sources…»: how it was found and, if it is not read, why not.</summary>
    public static string ReviewReason(ExtractionSourceDto source, string mark = NoteCitationLinker.DefaultMark)
    {
        var reason = ExtractionSourceRules.ReasonText(source, mark);
        if (source.Decision == EnumSelectionDecision.Out)
            return string.Format(KntTexts.ExtractionSection_LeftOut, reason, source.SelectionReason);
        if (!source.Included)
            return string.Format(KntTexts.ExtractionSection_LeftOutByTheLimitOf, reason, ExtractionSourceRules.MaxSources);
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
        var text = string.Format(KntTexts.ExtractionSection_OfNotesFoundWillBeRead, read, found);
        if (checkedCount > ExtractionSourceRules.MaxSources)
            text += string.Format(KntTexts.ExtractionSection_AtMostTheFirstOnesOf, ExtractionSourceRules.MaxSources);
        if (kNoteNotes > 0)
            text += string.Format(KntTexts.ExtractionSection_KNoteSOwnNotesFoundNever, kNoteNotes);
        return text + ".";
    }

    /// <summary>The line under the estimate once the sources were reviewed.</summary>
    public static string ReviewedText(int chosen) =>
        string.Format(KntTexts.ExtractionSection_SourcesReviewedNotesWillBeRead, Math.Min(chosen, ExtractionSourceRules.MaxSources));

    /// <summary>Why the estimate is gone: a field changed after it (an estimate is of the fields as they were). field: its label.</summary>
    public static string DiscardedText(string field) =>
        string.Format(KntTexts.ExtractionSection_TheEstimateWasDiscardedChangedEstimate, field);

    // «Saved extractions» (K31, K35, 5.2b).
    public static string SavedTitle => KntTexts.ExtractionSection_SavedExtractions;
    public static string SavedHelp => KntTexts.ExtractionSection_UpdateSearchesTheNotesAgainAnd;
    public static string NoSaved => KntTexts.ExtractionSection_NoExtractionWasSavedInThis;
    public static string Edited => KntTexts.ExtractionSection_Edited;
    public static string NoHeader => KntTexts.ExtractionSection_ItsHeaderWasRemovedItCan;
    public static string HeaderRemoved => KntTexts.ExtractionSection_HeaderRemoved;
    public static string Open => KntTexts.ExtractionSection_Open;
    public static string Update => KntTexts.ExtractionSection_Update;
    public static string Refresh => KntTexts.ExtractionSection_Refresh;

    /// <summary>What the list says of a saved extraction: nothing, «edited» (a person changed its text) or that it can't be updated.
    /// (its header removed: NoHeader says why, under the list).</summary>
    public static string State(SavedExtractionDto saved) =>
        saved == null ? "" : !saved.CanUpdate ? HeaderRemoved : saved.IsAsWritten ? "" : Edited;

    /// <summary>The notes it read, as the list says them.</summary>
    public static string SourcesText(SavedExtractionDto saved) => saved?.Header == null ? "" : $"{saved.Header.Sources?.Count ?? 0:N0}";

    /// <summary>
    /// The run of «Update» (K31): the extraction's own request, format, words, folders, period, language and concepts, with the model chosen
    /// in the section. Without concepts in its header, the ones of its estimate (UpdateCheck asked the AI for them: not asked twice); without
    /// either, the run asks for them. Null if it can't be updated.
    /// </summary>
    public static DocumentProcessRequestDto UpdateRequest(SavedExtractionDto saved, string providerAlias, DocumentProcessEstimateDto estimate = null)
    {
        if (saved?.CanUpdate != true)
            return null;
        var header = saved.Header;
        return new DocumentProcessRequestDto
        {
            Kind = EnumDocumentProcessKind.Extraction,
            ProviderAlias = providerAlias,
            Language = header.Language?.Trim(),
            Extraction = new ExtractionRequestDto
            {
                Request = header.Request.Trim(),
                Format = header.ExtractionFormat,
                Words = ExtractionDocument.ClampWords(header.Words),
                SearchFolderId = header.SearchFolderId,
                From = header.From?.Date,
                To = header.To?.Date,
                FolderId = header.FolderId,
                Concepts = header.Concepts?.Count > 0 ? header.Concepts : estimate?.Extraction?.Concepts?.Count > 0 ? estimate.Extraction.Concepts : null,
                UpdateNoteId = saved.NoteId
            }
        };
    }

    public static string CheckingUpdate => KntTexts.ExtractionSection_SearchingTheNotesAgainToSee;

    /// <summary>
    /// Whether nothing changed in the notes an update would read (its estimate, UpdateRequest without the concepts of an estimate): then
    /// writing it again is only worth it with another model, and the question says so (Cancel by default).
    /// </summary>
    public static bool NothingChanged(SavedExtractionDto saved, DocumentProcessEstimateDto estimate) =>
        !ExtractionDocument.CompareSources(saved?.Header, estimate?.Extraction?.Sources).Any;

    /// <summary>
    /// What «Update» asks before it starts (K31), from its estimate (the notes searched again, without the AI if the extraction kept its
    /// concepts): what changed in its notes, what writing it again takes, and what it will do with the note as it is now.
    /// </summary>
    public static string UpdateQuestion(SavedExtractionDto saved, string model, DocumentProcessEstimateDto estimate)
    {
        var changes = ExtractionDocument.CompareSources(saved.Header, estimate?.Extraction?.Sources);
        var since = ExtractionDocument.Since(saved.Header);
        var lines = new List<string>();
        if (changes.Any)
        {
            var parts = new List<string>();
            if (changes.Added.Count > 0)
                parts.Add(changes.Added.Count == 1 ? KntTexts.ExtractionSection_1NewSource : string.Format(KntTexts.ExtractionSection_NewSources, changes.Added.Count));
            if (changes.Changed.Count > 0)
                parts.Add(string.Format(KntTexts.ExtractionSection_Changed, changes.Changed.Count));
            if (changes.Gone.Count > 0)
                parts.Add(string.Format(KntTexts.ExtractionSection_NoLongerRead, changes.Gone.Count));
            var changed = string.Join(", ", parts);
            lines.Add(string.Format(KntTexts.ExtractionSection_Since, since, changed));
        }
        else
            lines.Add(string.Format(KntTexts.ExtractionSection_NoSourceChangedSince, since));
        if (changes.ConceptsAskedAgain)
            lines.Add(ExtractionDocument.ConceptsAskedAgain);
        var calls = estimate?.Calls ?? 0;
        var time = estimate?.Seconds is double seconds ? string.Format(KntTexts.ExtractionSection_About, SummaryTexts.Duration(seconds)) : "";
        lines.Add(calls == 1 ? string.Format(KntTexts.ExtractionSection_WritingItTakes1CallTo, model, time) : string.Format(KntTexts.ExtractionSection_WritingItTakesCallsTo, calls, model, time));
        lines.Add(saved.IsAsWritten
            ? string.Format(KntTexts.ExtractionSection_ItsTextIsReplacedInThe, saved.NoteNumber)
            : string.Format(KntTexts.ExtractionSection_WasEditedAfterKNoteWroteIt, saved.NoteNumber));
        lines.Add(changes.Any ? KntTexts.ExtractionSection_UpdateIt : KntTexts.ExtractionSection_WriteItAgainAnyway);
        return string.Join("\n\n", lines);
    }
}
