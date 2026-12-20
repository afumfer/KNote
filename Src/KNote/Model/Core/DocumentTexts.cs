using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// What the two apps say of the text read of a document (KNote Atlas, stage 4, 4.4b): its state, what «Read document» did, the
/// scanned pages and how much of it is shown, so that the Web and ClientWin show the same.
/// </summary>
public static class DocumentTexts
{
    public static string ReadDocument => KntTexts.Document_ReadDocument;
    public static string ReadAgain => KntTexts.Document_ReadAgain;
    public static string ScannedPage => KntTexts.Document_ScannedPageTranscriptionPending;
    public static string ScannedPageHelp => KntTexts.Document_ItsTranscriptionComesLaterMeanwhileThe;
    public static string ReadAgainQuestion => KntTexts.Document_TheDocumentHasBeenReadAlready;
    public static string NothingRead => KntTexts.Document_NothingWasReadFromIt;

    public static string State(EnumExtractedState state) => state switch
    {
        EnumExtractedState.NotRead => KntTexts.Document_NotReadYetReadItTo,
        EnumExtractedState.Partial => KntTexts.Document_ReadWithScannedPagesPendingTranscription,
        EnumExtractedState.Complete => "Read.",
        EnumExtractedState.Unreadable => KntTexts.Document_ItCanTBeReadIt,
        _ => ""
    };

    /// <summary>What «Read document» did.</summary>
    public static string ReadResult(DocumentReadDto read)
    {
        if (read == null)
            return "";
        if (read.State == EnumExtractedState.Unreadable)
            return State(read.State);

        var pages = read.Pages > 1 ? string.Format(KntTexts.Document_Pages, read.Pages) : "";
        if (read.PagesToTranscribe == 0)
            return $"Read{(pages.Length > 0 ? ":" + pages : "")}.";
        return string.Format(KntTexts.Document_ReadOfThemScanned, pages, read.PagesToTranscribe, ScannedPageHelp);
    }

    public static string PageHeading(int number) => string.Format(KntTexts.Document_Page, number);

    // KNote Atlas 4.5b: transcribing the scanned pages of one document, and the pages transcribed in the viewers.
    public static string TranscribePages => KntTexts.Document_TranscribeScannedPages;
    public static string AutomaticTranscription => KntTexts.Document_AutomaticTranscription;
    public static string AutomaticTranscriptionHelp => KntTexts.Document_WrittenByTheAIFromThe;
    public static string SeeOriginalPage => KntTexts.Document_SeeTheOriginalPage;
    public static string WithOcrPages => KntTexts.ResourceProcessing_AlsoThePagesWithTheText;
    public static string NoPagesToTranscribe => KntTexts.Document_ThereAreNoScannedPagesTo;

    /// <summary>
    /// What transcribing the pages of a document is going to do, before it starts: how many pages, with which model, how long
    /// (with the pace of the last run, if there was one) and, with a paid model, that they are sent.
    /// </summary>
    public static string TranscriptionConfirmation(int pages, ResourceDescriberDto describer, double? secondsPerPage)
    {
        var text = string.Format(KntTexts.Document_TheAITranscribesOfThisDocument, ResourceProcessingTexts.Pages(pages), describer.Model);
        if (ResourceProcessingRules.EstimateSeconds(pages, secondsPerPage) is double seconds && pages > 0)
            text += string.Format(KntTexts.ResourceProcessing_ItShouldTakeAbout, SemanticIndexTexts.Duration(seconds));
        if (describer.IsPaid)
            text += string.Format(KntTexts.Document_IsAPaidModelThePages, describer.Model);
        return text + KntTexts.Document_EachPageIsKeptAsSoon;
    }

    public static string TranscriptionProgress(int done, int total) =>
        string.Format(KntTexts.Document_TranscribingPageOf, Math.Min(done + 1, total), total);

    /// <summary>What transcribing the pages of a document did.</summary>
    public static string TranscriptionResult(int transcribed, int total, bool canceled, bool summarized)
    {
        var text = canceled
            ? string.Format(KntTexts.Document_CanceledAfterTranscribedWhatIsDone, ResourceProcessingTexts.Pages(transcribed))
            : string.Format(KntTexts.Document_OfScannedPagesTranscribed, transcribed, total);
        return summarized ? text + KntTexts.Document_ItsShortSummaryWasWrittenToo : text;
    }

    /// <summary>
    /// The page of a readable text (Readable) where a position is: the one of the last page heading before it; null in a text
    /// without pages.
    /// </summary>
    public static int? PageAt(string readable, int position)
    {
        if (string.IsNullOrEmpty(readable))
            return null;
        var heading = PageHeadingMark + PageHeading(0)[..^1];
        // The heading may start at the position itself.
        var from = Math.Min(Math.Max(position, 0) + heading.Length - 1, readable.Length - 1);
        var at = readable.LastIndexOf(heading, from, StringComparison.Ordinal);
        if (at < 0)
            at = readable.IndexOf(heading, StringComparison.Ordinal);
        if (at < 0)
            return null;
        var start = at + heading.Length;
        var end = start;
        while (end < readable.Length && char.IsDigit(readable[end]))
            end++;
        return int.TryParse(readable[start..end], out var page) ? page : null;
    }

    private const string PageHeadingMark = "── ";

    /// <summary>How much of the text is shown (null: all of it).</summary>
    public static string Showing(int pagesShown, int pagesCount) =>
        pagesShown < pagesCount ? string.Format(KntTexts.Document_ShowingPages1Of, pagesShown, pagesCount) : null;

    /// <summary>
    /// A kept text as a person reads it (ClientWin's text box): the pages of a PDF with their heading and the scanned ones
    /// marked; a document without pages, as it is.
    /// </summary>
    public static string Readable(string extractedText, bool paged)
    {
        var pages = DocumentTextRules.Pages(extractedText);
        if (!paged)
            return string.Join("\n\n", pages.ConvertAll(p => p.Text)).Replace("\n", "\r\n");

        var text = new StringBuilder();
        foreach (var page in pages)
        {
            text.Append($"{PageHeadingMark}{PageHeading(page.Number)} ──\n");
            if (page.NeedsTranscription)
                text.Append($"[{ScannedPage}]\n");
            else if (page.Transcribed)
                text.Append($"[{AutomaticTranscription}]\n");
            if (page.Text.Length > 0)
                text.Append(page.Text).Append('\n');
            text.Append('\n');
        }
        return text.ToString().TrimEnd().Replace("\n", "\r\n");
    }

    // KNote Atlas, stage 2 (2.1b2): the text selected in the text of a document, copied to the description of its note.
    public static string CopyToDescription => KntTexts.Document_CopyToDescription;
    public static string CopyToDescriptionHelp => KntTexts.Document_CopyTheSelectedTextToThe;
    public static string SelectTextFirst => KntTexts.Document_SelectSomeTextOfTheDocument;
    public static string CopiedToDescription => KntTexts.Document_CopiedToTheDescriptionSaveThe;

    /// <summary>
    /// The text selected, as it goes to the description: without what KNote shows around it (the headings of the pages and the marks
    /// of the scanned or transcribed ones) nor control characters, its line breaks as LF; empty if nothing is left.
    /// </summary>
    public static string ForDescription(string selected)
    {
        var lines = (selected ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Where(l => !l.StartsWith(PageHeadingMark, StringComparison.Ordinal) && l != $"[{ScannedPage}]" && l != $"[{AutomaticTranscription}]")
            .Select(l => new string(l.Where(c => c == '\t' || !char.IsControl(c)).ToArray()));
        return Regex.Replace(string.Join('\n', lines), @"\n{3,}", "\n\n").Trim();
    }

    /// <summary>
    /// A text with a block inserted at a position, in its own paragraph (a blank line before and after it, unless there is one),
    /// with the line breaks of the text (newLine), and where the cursor goes: after the block.
    /// </summary>
    public static (string Text, int Caret) InsertBlock(string text, int at, string block, string newLine = "\n")
    {
        text ??= "";
        at = Math.Clamp(at, 0, text.Length);
        block = (block ?? "").Replace("\r\n", "\n").Replace("\n", newLine);
        var before = text[..at];
        var after = text[at..];
        var lead = at == 0 || before.EndsWith(newLine + newLine) ? "" : before.EndsWith(newLine) ? newLine : newLine + newLine;
        var trail = after.Length == 0 || after.StartsWith(newLine + newLine) ? "" : after.StartsWith(newLine) ? newLine : newLine + newLine;
        return (before + lead + block + trail + after, at + lead.Length + block.Length);
    }
}
