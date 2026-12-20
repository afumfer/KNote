using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The runs of the extended summaries, the translations and the period summaries (KNote Atlas, stage 2) in the queue of each app (T.3a,
/// T24): several of a user, one after another. Asking again for exactly the same (the whole request, T27) gives the run there is; the
/// same for both apps, the Server's facade (KntAtlasJobs) and the desktop app's job (DocumentProcessingJob).
/// </summary>
public static class DocumentProcessRules
{
    /// <summary>The most runs of a user queued or running (T24, T28): in each repository of the Server, in the desktop app.</summary>
    public const int MaxPerUser = 5;

    /// <summary>The finished runs kept in memory for the windows (T30): «Open the note» goes on when one is opened again.</summary>
    public const int KeepFinished = 20;

    /// <summary>
    /// The key of a run (T27): the whole request (its kind, the document or the period with all its fields, the language, the length, the
    /// model and the translation that goes on). Two requests with the same key are the same run; anything else, another one.
    /// </summary>
    public static string RunKey(DocumentProcessRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = new StringBuilder()
            .Append(request.Kind).Append('|')
            .Append(Norm(request.ProviderAlias)).Append('|')
            .Append(Norm(request.Language)).Append('|');
        if (request.Kind == EnumDocumentProcessKind.PeriodSummary)
        {
            var period = request.Period ?? new PeriodSummaryRequestDto();
            var selection = period.Selection ?? new NoteSelectionRequestDto();
            text.Append(selection.From.ToString("o", CultureInfo.InvariantCulture)).Append('|')
                .Append(selection.To.ToString("o", CultureInfo.InvariantCulture)).Append('|')
                .Append(selection.FolderId).Append('|')
                .Append(Norm(selection.Keywords)).Append('|')
                .Append(Norm(selection.MeaningText)).Append('|')
                .Append(Norm(period.Subject)).Append('|')
                .Append(period.Words).Append('|')
                .Append(string.Join(",", (period.ConceptAttributeIds ?? new()).Distinct().OrderBy(id => id)));
        }
        else if (request.Kind == EnumDocumentProcessKind.Extraction)
        {
            var extraction = request.Extraction ?? new ExtractionRequestDto();
            text.Append(Norm(extraction.Request)).Append('|')
                .Append(extraction.Format).Append('|')
                .Append(ExtractionDocument.ClampWords(extraction.Words)).Append('|')
                .Append(extraction.SearchFolderId).Append('|')
                .Append(extraction.From?.ToString("o", CultureInfo.InvariantCulture)).Append('|')
                .Append(extraction.To?.ToString("o", CultureInfo.InvariantCulture)).Append('|')
                .Append(extraction.FolderId).Append('|')
                // The concepts and the notes of «Review sources…» (null: decided by the run) are part of what is asked.
                .Append(extraction.Concepts == null ? "-" : string.Join(";", extraction.Concepts.Select(c =>
                    $"{Norm(c.Name)}:{string.Join(",", (c.Phrases ?? new()).Select(Norm))}:{string.Join(",", (c.Keywords ?? new()).Select(Norm))}"))).Append('|')
                .Append(extraction.SourceNoteIds == null ? "-" : string.Join(",", extraction.SourceNoteIds.Distinct().OrderBy(id => id))).Append('|')
                // «Update» of a note (5.2b): another run than a new extraction with the same request.
                .Append(extraction.UpdateNoteId);
        }
        else if (request.Kind == EnumDocumentProcessKind.KnowledgeCard)
        {
            // A card (stage 5): which one and whether it is rewritten; its language and words are the settings of the base.
            var card = request.KnowledgeCard ?? new KnowledgeCardRequestDto();
            text.Append(card.NoteId).Append('|').Append(card.Rewrite);
        }
        else
        {
            text.Append(request.ResourceId).Append('|')
                .Append(request.ContinueNoteId).Append('|');
            // The length is only of a summary: a translation has none.
            if (request.Kind == EnumDocumentProcessKind.Summarize)
                text.Append(request.Length);
        }
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()));
        return Convert.ToHexString(hash, 0, 12).ToLowerInvariant();
    }

    /// <summary>
    /// Why an extraction of knowledge (stage 5) can't be asked for, or null: without its request, or with a request too short or too
    /// long. Its words are kept between the limits.
    /// </summary>
    public static string ExtractionError(DocumentProcessRequestDto request)
    {
        if (request?.Extraction == null)
            return KntTexts.DocumentProcess_TheRequestOfTheExtractionIs;
        request.Extraction.Words = ExtractionDocument.ClampWords(request.Extraction.Words);
        return ExtractionPlanRules.RequestError(request.Extraction.Request);
    }

    /// <summary>Why a card of the knowledge base (stage 5) can't be written, or null: without the card.</summary>
    public static string KnowledgeCardError(DocumentProcessRequestDto request) =>
        request?.KnowledgeCard == null || request.KnowledgeCard.NoteId == Guid.Empty ? KntTexts.DocumentProcess_TheCardToWriteIsRequired : null;

    /// <summary>Whether a user can queue one more run, with these runs of theirs queued or running (T24).</summary>
    public static bool CanQueue(int liveRuns) => liveRuns < MaxPerUser;

    /// <summary>
    /// The run a window of a document follows (T30), from the runs of the user, the newest first: the one of this document and kind queued
    /// or running or, without any, the newest finished one. Null if there is none.
    /// </summary>
    public static DocumentProcessProgressDto ForDocument(IEnumerable<DocumentProcessProgressDto> runs, Guid resourceId,
        EnumDocumentProcessKind kind) =>
        Follow(runs, r => r.Kind == kind && r.Kind != EnumDocumentProcessKind.PeriodSummary && r.ResourceId == resourceId);

    /// <summary>The run the window of the period summary follows (T30): as ForDocument, among the period summaries.</summary>
    public static DocumentProcessProgressDto ForPeriod(IEnumerable<DocumentProcessProgressDto> runs) =>
        Follow(runs, r => r.Kind == EnumDocumentProcessKind.PeriodSummary);

    /// <summary>The run the section «Extract knowledge» follows (5.2): as ForDocument, among the extractions.</summary>
    public static DocumentProcessProgressDto ForExtraction(IEnumerable<DocumentProcessProgressDto> runs) =>
        Follow(runs, r => r.Kind == EnumDocumentProcessKind.Extraction);

    /// <summary>The run of a kind a section follows (the cards of the knowledge base, 5.4): as ForDocument, among the runs of that kind.</summary>
    public static DocumentProcessProgressDto ForKind(IEnumerable<DocumentProcessProgressDto> runs, EnumDocumentProcessKind kind) =>
        Follow(runs, r => r.Kind == kind);

    /// <summary>The runs queued or running.</summary>
    public static int Live(IEnumerable<DocumentProcessProgressDto> runs) => (runs ?? Enumerable.Empty<DocumentProcessProgressDto>()).Count(r => r is { IsFinished: false });

    private static DocumentProcessProgressDto Follow(IEnumerable<DocumentProcessProgressDto> runs, Func<DocumentProcessProgressDto, bool> mine)
    {
        var list = (runs ?? Enumerable.Empty<DocumentProcessProgressDto>()).Where(r => r != null && mine(r)).ToList();
        return list.FirstOrDefault(r => !r.IsFinished) ?? list.FirstOrDefault();
    }

    private static string Norm(string text) => (text ?? "").Trim().ToLowerInvariant();
}
