using System.Diagnostics;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace KNote.Ai;

/// <summary>
/// The extraction of knowledge (KNote Atlas, stage 5, CU-33, K25-K32), the same in the Server and in ClientWin: one more kind of the
/// jobs of the summaries (AiDocumentProcessor.ProcessAsync with EnumDocumentProcessKind.Extraction). Without the concepts of the request,
/// it asks the AI for them first (PlanExtraction, one call; the terms of the glossary added by KNote); the Service finds, widens and
/// reads the notes about them (IKntSummaryService.PrepareExtractionAsync); AiSummaryEngine reads them by batches with the task
/// ExtractKnowledge and writes the final text in one call, its parts after fixed headings (ExtractionWritingRules); and the extraction
/// is kept in a new note @KNoteExtraction. Canceled or failed, nothing is kept.
/// </summary>
public static class AiKnowledgeExtractor
{
    // The answer of PlanExtraction: at most six concepts of three lines.
    private const int PlanOutputTokens = 600;

    /// <summary>
    /// What the extraction would take: its concepts (asked to the AI if the request has none: the estimate makes that call), the notes
    /// found and the ones read, the calls and, with the pace of the model, its time. The concepts and the notes go in the estimate, for
    /// «Review sources…»; the run asked for with them doesn't split the request again.
    /// </summary>
    public static async Task<Result<DocumentProcessEstimateDto>> EstimateAsync(IKntService service, Func<AiProviderRef, IChatClient> createChatClient,
        AiProviderRef provider, DocumentProcessRequestDto request, ILogger logger = null, CancellationToken cancellationToken = default)
    {
        var result = new Result<DocumentProcessEstimateDto>();
        if (DocumentProcessRules.ExtractionError(request) is string error)
        {
            result.AddErrorMessage(error);
            return result;
        }
        var extraction = request.Extraction;
        if (extraction.Concepts == null && createChatClient == null)
        {
            result.AddErrorMessage("The concepts of the request are asked to the AI: a model is required.");
            return result;
        }

        var concepts = extraction.Concepts ?? (await PlanAsync(service, createChatClient(provider), provider, extraction.Request, logger, cancellationToken)).Concepts;
        var prepared = await service.Summaries.PrepareExtractionAsync(With(extraction, concepts), cancellationToken);
        if (!prepared.IsValid)
        {
            result.AddListErrorMessage(prepared.ListErrorMessage);
            result.NotAuthorized = prepared.NotAuthorized;
            return result;
        }

        var notes = prepared.Entity.Notes;
        var pieces = ExtractionWritingRules.Pieces(notes, prepared.Entity.CitationMark);
        var contextTokens = await AiSummaryContext.TokensAsync(provider, cancellationToken);
        var system = await SystemPromptAsync(service, extraction.Request, notes, logger);
        var (batch, final) = AiSummaryEngine.Budgets(contextTokens, system.Length, SummaryBatches.OutputTokens(ExtractionWritingRules.FinalWords(extraction.Words)));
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
        prepared.Entity.Notes = new List<PeriodNoteDto>();
        result.Entity = new DocumentProcessEstimateDto
        {
            Kind = EnumDocumentProcessKind.Extraction,
            FileName = ExtractionDocument.Topic(extraction.Request),
            Notes = notes.Count,
            Characters = pieces.Sum(p => p.Text.Length),
            Batches = plan?.Batches ?? 0,
            Calls = plan?.Calls ?? 0,
            ContextTokens = contextTokens,
            Model = provider.Model,
            IsPaid = provider.IsPaid,
            Seconds = plan == null ? null : SummaryEstimate.Seconds(plan.CharactersRead, pace),
            Extraction = prepared.Entity
        };
        return result;
    }

    /// <summary>Makes the extraction and keeps it in a new note. Entity: how it ended (Completed with the note, Canceled or Failed with why).</summary>
    public static async Task<Result<DocumentProcessProgressDto>> ExtractAsync(IKntService service, Func<AiProviderRef, IChatClient> createChatClient,
        AiProviderRef provider, DocumentProcessRequestDto request, IProgress<DocumentProcessProgressDto> progress = null, ILogger logger = null,
        CancellationToken cancellationToken = default)
    {
        var clock = Stopwatch.StartNew();
        var error = DocumentProcessRules.ExtractionError(request);
        var current = new DocumentProcessProgressDto
        {
            Kind = EnumDocumentProcessKind.Extraction,
            FileName = error == null ? ExtractionDocument.Topic(request.Extraction.Request) : null,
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
            var extraction = request.Extraction;
            Report(EnumDocumentProcessPhase.FindingSources, 0, 0);
            var contextTokens = await AiSummaryContext.TokensAsync(provider, cancellationToken);
            var chatClient = createChatClient(AiSummaryContext.With(provider, contextTokens));

            // The concepts: the ones of the request (seen in its estimate), or asked to the AI now.
            var planCalls = 0;
            var read = 0;
            var concepts = extraction.Concepts;
            if (concepts == null)
            {
                var planned = await PlanAsync(service, chatClient, provider, extraction.Request, logger, cancellationToken);
                concepts = planned.Concepts;
                planCalls = 1;
                read += planned.CharactersRead;
                Report(EnumDocumentProcessPhase.FindingSources, 1, 1);
            }

            var asked = With(extraction, concepts);
            var prepared = await service.Summaries.PrepareExtractionAsync(asked, cancellationToken);
            if (!prepared.IsValid)
                return Failed(current, prepared.ErrorMessage, progress);
            var notes = prepared.Entity.Notes;
            if (notes.Count == 0)
                return Failed(current, ExtractionSourceRules.NoSources, progress);

            var mark = prepared.Entity.CitationMark;
            var system = await SystemPromptAsync(service, extraction.Request, notes, logger);
            var finalWords = ExtractionWritingRules.FinalWords(extraction.Words);
            var requests = new AiSummaryEngine.Requests(
                Batch: batch => ExtractionWritingRules.BatchRequest(extraction.Request, prepared.Entity.Concepts, batch, mark),
                Join: joined => ExtractionWritingRules.JoinRequest(extraction.Request, joined, mark),
                Final: joined => ExtractionWritingRules.FinalRequest(extraction.Request, extraction.Format, extraction.Words, prepared.Entity.Concepts,
                    prepared.Entity.ConceptsWithoutSources, notes.Count, joined, request.Language, mark),
                FinalOutputTokens: SummaryBatches.OutputTokens(finalWords));
            var outcome = await AiSummaryEngine.RunAsync(chatClient, provider, system, contextTokens, ExtractionWritingRules.Pieces(notes, mark), requests,
                step => Report(step.Phase, planCalls + step.CallsDone, planCalls + step.CallsTotal), cancellationToken, logger);
            read += outcome.CharactersRead;
            var parts = ExtractionWritingRules.Split(NoteCitationLinker.SeparateGlued(outcome.Text, mark));

            cancellationToken.ThrowIfCancellationRequested();
            var calls = planCalls + outcome.Calls;
            Report(EnumDocumentProcessPhase.Saving, calls, calls);
            var saved = await service.Summaries.SaveExtractionAsync(new ExtractionSaveDto
            {
                Request = asked,
                Model = provider.Model,
                Language = request.Language,
                Body = parts.Body,
                KeyPoints = parts.KeyPoints,
                NotFound = parts.NotFound,
                Contradictions = parts.Contradictions,
                Prepared = prepared.Entity,
                Calls = calls,
                CharactersRead = read,
                Seconds = clock.Elapsed.TotalSeconds
            });
            if (!saved.IsValid)
                return Failed(current, saved.ErrorMessage, progress);

            current.NoteId = saved.Entity.NoteId;
            current.NoteNumber = saved.Entity.NoteNumber;
            Report(EnumDocumentProcessPhase.Completed, calls, calls);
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
            logger?.LogWarning(ex, "KNote Atlas: the extraction «{request}» failed.", current.FileName);
            return Failed(current, ex.Message, progress);
        }
    }

    /// <summary>
    /// The concepts of a request (K25): one call of PlanExtraction with the terms of the glossary in the request; its answer read with
    /// tolerance (one concept with the whole request if none can be read), and the variants of the terms of the glossary they name added.
    /// </summary>
    public static async Task<(List<ExtractionConceptDto> Concepts, int CharactersRead)> PlanAsync(IKntService service, IChatClient chatClient,
        AiProviderRef provider, string request, ILogger logger, CancellationToken cancellationToken)
    {
        var system = await AiResourceTask.SystemPromptAsync(service, AiTaskCatalog.PlanExtraction, [request], logger);
        var ask = ExtractionPlanRules.Prompt(request, await GlossaryTermsAsync(service, [request], logger));
        var answer = await AiSummaryEngine.AskAsync(chatClient, provider, system, ask, PlanOutputTokens, cancellationToken, logger);
        var concepts = ExtractionPlanRules.Parse(answer, request);
        var texts = concepts.SelectMany(c => new[] { c.Name }.Concat(c.Phrases ?? new()).Concat(c.Keywords ?? new())).ToList();
        concepts = ExtractionPlanRules.WithGlossary(concepts, await GlossaryTermsAsync(service, texts, logger));
        return (concepts, ask.Length);
    }

    // The terms of the glossary in the texts; none if it can't be read (the extraction goes on without them).
    private static async Task<List<GlossaryTermDto>> GlossaryTermsAsync(IKntService service, List<string> texts, ILogger logger)
    {
        try
        {
            var terms = await service.AtlasContext.FindGlossaryTermsAsync(texts.Where(t => !string.IsNullOrWhiteSpace(t)).ToList());
            if (terms.IsValid)
                return terms.Entity ?? new List<GlossaryTermDto>();
            logger?.LogWarning("KNote Atlas: the glossary could not be read for an extraction: {error}", terms.ErrorMessage);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "KNote Atlas: the glossary could not be read for an extraction.");
        }
        return new List<GlossaryTermDto>();
    }

    // The request with its concepts (the one of the run is not changed: it is the key of the run).
    private static ExtractionRequestDto With(ExtractionRequestDto request, List<ExtractionConceptDto> concepts) => new()
    {
        Request = request.Request,
        Format = request.Format,
        Words = ExtractionDocument.ClampWords(request.Words),
        SearchFolderId = request.SearchFolderId,
        From = request.From,
        To = request.To,
        FolderId = request.FolderId,
        Concepts = concepts,
        SourceNoteIds = request.SourceNoteIds,
        UpdateNoteId = request.UpdateNoteId,
        BringIndexUpToDate = request.BringIndexUpToDate
    };

    // What the AI receives for the task, with the glossary terms of the request and the notes.
    private static Task<string> SystemPromptAsync(IKntService service, string request, IEnumerable<PeriodNoteDto> notes, ILogger logger) =>
        AiResourceTask.SystemPromptAsync(service, AiTaskCatalog.ExtractKnowledge,
            new[] { request }.Concat(notes.Select(n => n.Topic)).Concat(notes.Select(n => n.Text)), logger);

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
