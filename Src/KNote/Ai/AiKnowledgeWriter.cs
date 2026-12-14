using System.Diagnostics;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.ServicesCommands;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace KNote.Ai;

/// <summary>
/// Writing a card of the knowledge base (KNote Atlas, stage 5, K4-K7, K15, «Write now»), the same in the Server and in ClientWin: one more
/// kind of the jobs of the summaries (AiDocumentProcessor.ProcessAsync with EnumDocumentProcessKind.KnowledgeCard). The Service finds and
/// reads its notes without the AI (IKntKnowledgeService.PrepareCardAsync: its name, the variants of the glossary and the notes it starts
/// from); AiSummaryEngine reads them by batches with the task WriteKnowledgeCard and writes its parts in one call (KnowledgeWritingRules);
/// and the Service keeps them in the card, «People's notes» as it is. Canceled or failed, the card is not touched.
/// </summary>
public static class AiKnowledgeWriter
{
    /// <summary>What writing the card would take: its notes found and read, the calls and, with the pace of the model, its time.</summary>
    public static async Task<Result<DocumentProcessEstimateDto>> EstimateAsync(IKntService service, AiProviderRef provider,
        DocumentProcessRequestDto request, ILogger logger = null, CancellationToken cancellationToken = default)
    {
        var result = new Result<DocumentProcessEstimateDto>();
        if (DocumentProcessRules.KnowledgeCardError(request) is string error)
        {
            result.AddErrorMessage(error);
            return result;
        }
        var prepared = await service.Knowledge.PrepareCardAsync(request.KnowledgeCard, cancellationToken);
        if (!prepared.IsValid)
        {
            result.AddListErrorMessage(prepared.ListErrorMessage);
            result.NotAuthorized = prepared.NotAuthorized;
            return result;
        }

        var card = prepared.Entity;
        var notes = card.Sources?.Notes ?? new List<PeriodNoteDto>();
        var pieces = ExtractionWritingRules.Pieces(notes, card.Sources?.CitationMark);
        var contextTokens = await AiSummaryContext.TokensAsync(provider, cancellationToken);
        var system = await SystemPromptAsync(service, card, logger);
        var (batch, final) = AiSummaryEngine.Budgets(contextTokens, system.Length, SummaryBatches.OutputTokens(KnowledgeWritingRules.FinalWords(card.Settings.Words)));
        var tooSmall = AiSummaryEngine.ContextTooSmall(contextTokens, batch, final);
        if (tooSmall != null)
        {
            result.AddErrorMessage(tooSmall);
            return result;
        }
        var plan = notes.Count > 0 ? SummaryEstimate.For(pieces, batch, final) : null;
        var state = await service.Summaries.GetStateAsync();
        double? pace = state.IsValid && state.Entity?.PeriodSecondsPer1000Characters?.TryGetValue(provider.Model ?? "", out var known) == true ? known : null;

        // Without what is read of the notes: the estimate goes to the windows.
        card.Sources.Notes = new List<PeriodNoteDto>();
        result.Entity = new DocumentProcessEstimateDto
        {
            Kind = EnumDocumentProcessKind.KnowledgeCard,
            FileName = card.Card.Name,
            NoteNumber = card.Card.NoteNumber,
            Notes = notes.Count,
            Characters = pieces.Sum(p => p.Text.Length),
            Batches = plan?.Batches ?? 0,
            Calls = plan?.Calls ?? 0,
            ContextTokens = contextTokens,
            Model = provider.Model,
            IsPaid = provider.IsPaid,
            Seconds = plan == null ? null : SummaryEstimate.Seconds(plan.CharactersRead, pace),
            Extraction = card.Sources
        };
        return result;
    }

    /// <summary>
    /// Writes the card and keeps it. Entity: how it ended (Completed with the card, Canceled or Failed with why). maintenance: by the
    /// maintenance of the base (its Staff commands, K14).
    /// </summary>
    public static async Task<Result<DocumentProcessProgressDto>> WriteAsync(IKntService service, Func<AiProviderRef, IChatClient> createChatClient,
        AiProviderRef provider, DocumentProcessRequestDto request, IProgress<DocumentProcessProgressDto> progress = null, ILogger logger = null,
        CancellationToken cancellationToken = default, bool maintenance = false)
    {
        var clock = Stopwatch.StartNew();
        var error = DocumentProcessRules.KnowledgeCardError(request);
        var current = new DocumentProcessProgressDto
        {
            Kind = EnumDocumentProcessKind.KnowledgeCard,
            Model = provider.Model,
            Phase = EnumDocumentProcessPhase.Preparing,
            StartedDateTime = DateTime.Now
        };
        if (error != null)
            return Failed(current, error, progress);

        void Report(EnumDocumentProcessPhase phase, int done, int total)
        {
            current.Phase = phase;
            current.CallsDone = done;
            current.CallsTotal = total;
            current.ElapsedSeconds = clock.Elapsed.TotalSeconds;
            current.RemainingSeconds = done > 0 && total > done ? current.ElapsedSeconds / done * (total - done) : null;
            progress?.Report(current.Copy());
        }

        try
        {
            Report(EnumDocumentProcessPhase.FindingSources, 0, 0);
            var prepared = maintenance
                ? await service.Knowledge.PrepareCardToMaintainAsync(request.KnowledgeCard, cancellationToken)
                : await service.Knowledge.PrepareCardAsync(request.KnowledgeCard, cancellationToken);
            if (!prepared.IsValid)
                return Failed(current, prepared.ErrorMessage, progress);
            var card = prepared.Entity;
            current.FileName = card.Card.Name;
            current.NoteId = card.Card.NoteId;
            var notes = card.Sources?.Notes ?? new List<PeriodNoteDto>();
            if (notes.Count == 0)
                return Failed(current, KntKnowledgeTexts.NoSources, progress);

            var contextTokens = await AiSummaryContext.TokensAsync(provider, cancellationToken);
            var chatClient = createChatClient(AiSummaryContext.With(provider, contextTokens));
            var mark = card.Sources.CitationMark;
            var language = string.IsNullOrWhiteSpace(card.Settings.Language) ? request.Language : card.Settings.Language;
            var system = await SystemPromptAsync(service, card, logger);
            var name = card.Card.Name;
            var classes = card.Card.Classes;
            var requests = new AiSummaryEngine.Requests(
                Batch: batch => KnowledgeWritingRules.BatchRequest(name, classes, batch, mark),
                Join: joined => KnowledgeWritingRules.JoinRequest(name, classes, joined, mark),
                Final: joined => KnowledgeWritingRules.FinalRequest(name, classes, card.Settings.Words, notes.Count, joined, card.PeopleNotes, language, mark),
                FinalOutputTokens: SummaryBatches.OutputTokens(KnowledgeWritingRules.FinalWords(card.Settings.Words)));
            var outcome = await AiSummaryEngine.RunAsync(chatClient, provider, system, contextTokens, ExtractionWritingRules.Pieces(notes, mark), requests,
                step => Report(step.Phase, step.CallsDone, step.CallsTotal), cancellationToken, logger);
            var parts = KnowledgeWritingRules.Split(NoteCitationLinker.SeparateGlued(outcome.Text, mark));

            cancellationToken.ThrowIfCancellationRequested();
            Report(EnumDocumentProcessPhase.Saving, outcome.Calls, outcome.Calls);
            var toSave = new KnowledgeCardSaveDto
            {
                Request = request.KnowledgeCard,
                Model = provider.Model,
                Language = language,
                CurrentState = parts.CurrentState,
                Facts = parts.Facts,
                Timeline = parts.Timeline,
                OpenQuestions = parts.OpenQuestions,
                Contradictions = parts.Contradictions,
                Prepared = card,
                Calls = outcome.Calls,
                CharactersRead = outcome.CharactersRead,
                Seconds = clock.Elapsed.TotalSeconds
            };
            var saved = maintenance ? await service.Knowledge.SaveCardFromMaintenanceAsync(toSave) : await service.Knowledge.SaveCardAsync(toSave);
            if (!saved.IsValid)
                return Failed(current, saved.ErrorMessage, progress);

            current.NoteId = saved.Entity.NoteId;
            current.NoteNumber = saved.Entity.NoteNumber;
            Report(EnumDocumentProcessPhase.Completed, outcome.Calls, outcome.Calls);
            return new Result<DocumentProcessProgressDto>(current.Copy());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            current.Phase = EnumDocumentProcessPhase.Canceled;
            current.RemainingSeconds = null;
            current.ElapsedSeconds = clock.Elapsed.TotalSeconds;
            progress?.Report(current.Copy());
            return new Result<DocumentProcessProgressDto>(current.Copy());
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger?.LogWarning(ex, "KNote Atlas: the card «{card}» could not be written.", current.FileName);
            return Failed(current, ex.Message, progress);
        }
    }

    // What the AI receives for the task, with the glossary terms of the card and of its notes.
    private static Task<string> SystemPromptAsync(IKntService service, KnowledgeCardPreparedDto card, ILogger logger)
    {
        var notes = card.Sources?.Notes ?? new List<PeriodNoteDto>();
        return AiResourceTask.SystemPromptAsync(service, AiTaskCatalog.WriteKnowledgeCard,
            new[] { card.Card.Name, card.PeopleNotes }.Concat(notes.Select(n => n.Topic)).Concat(notes.Select(n => n.Text)), logger);
    }

    private static Result<DocumentProcessProgressDto> Failed(DocumentProcessProgressDto current, string message, IProgress<DocumentProcessProgressDto> progress)
    {
        current.Phase = EnumDocumentProcessPhase.Failed;
        current.Message = message;
        current.RemainingSeconds = null;
        progress?.Report(current.Copy());
        var result = new Result<DocumentProcessProgressDto>(current.Copy());
        result.AddErrorMessage(message);
        return result;
    }
}
