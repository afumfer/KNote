using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.ServicesCommands;

namespace KNote.Service.Services;

public class KntSummaryService : KntServiceBase, IKntSummaryService
{
    public KntSummaryService(IKntService service) : base(service)
    {

    }

    public async Task<Result<DocumentToSummarizeDto>> PrepareDocumentAsync(Guid resourceId) =>
        await ExecuteCommand(new KntSummaryPrepareDocumentAsyncCommand(Service, resourceId));

    public async Task<Result<SummaryStateDto>> GetStateAsync() =>
        await ExecuteCommand(new KntSummaryGetStateAsyncCommand(Service));

    public async Task<Result<NoteDto>> SaveDocumentSummaryAsync(DocumentSummarySaveDto summary) =>
        await ExecuteCommand(new KntSummarySaveDocumentSummaryAsyncCommand(Service, summary));

    public async Task<Result<NoteDto>> SaveDocumentTranslationAsync(DocumentTranslationSaveDto translation) =>
        await ExecuteCommand(new KntSummarySaveDocumentTranslationAsyncCommand(Service, translation));

    public async Task<Result<List<DocumentTranslationDto>>> GetDocumentTranslationsAsync(Guid resourceId) =>
        await ExecuteCommand(new KntSummaryGetDocumentTranslationsAsyncCommand(Service, resourceId));

    public async Task<Result<NoisePolicyDto>> GetNoisePolicyAsync() =>
        await ExecuteCommand(new KntSummaryGetNoisePolicyAsyncCommand(Service));

    public async Task<Result<NoisePolicyDto>> SaveNoisePolicyAsync(NoisePolicyDto policy) =>
        await ExecuteCommand(new KntSummarySaveNoisePolicyAsyncCommand(Service, policy));

    public async Task<Result<NoiseCountDto>> CountNoiseAsync(NoisePolicyDto policy) =>
        await ExecuteCommand(new KntSummaryCountNoiseAsyncCommand(Service, policy));

    public async Task<Result<NoteSelectionResultDto>> PrepareSelectionAsync(NoteSelectionRequestDto request, CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntSummaryPrepareSelectionAsyncCommand(Service, request, cancellationToken));

    public async Task<Result<List<RelevanceCorrectionDto>>> SaveRelevanceCorrectionsAsync(RelevanceCorrectionsSaveDto changes) =>
        await ExecuteCommand(new KntSummarySaveRelevanceCorrectionsAsyncCommand(Service, changes));

    public async Task<Result<List<NoteToClassifyDto>>> GetNotesToClassifyAsync(List<Guid> noteIds) =>
        await ExecuteCommand(new KntSummaryGetNotesToClassifyAsyncCommand(Service, noteIds));

    public async Task<Result<List<RelevanceAiAnswerDto>>> SaveRelevanceAiAnswersAsync(RelevanceAiAnswersSaveDto answers) =>
        await ExecuteCommand(new KntSummarySaveRelevanceAiAnswersAsyncCommand(Service, answers));

    public async Task<Result<PeriodSummaryPreparedDto>> PreparePeriodAsync(PeriodSummaryRequestDto request, CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntSummaryPreparePeriodAsyncCommand(Service, request, cancellationToken));

    public async Task<Result<NoteDto>> SavePeriodSummaryAsync(PeriodSummarySaveDto summary) =>
        await ExecuteCommand(new KntSummarySavePeriodSummaryAsyncCommand(Service, summary));

    public async Task<Result<ExtractionPreparedDto>> PrepareExtractionAsync(ExtractionRequestDto request, CancellationToken cancellationToken = default) =>
        await ExecuteCommand(new KntSummaryPrepareExtractionAsyncCommand(Service, request, cancellationToken));

    public async Task<Result<NoteDto>> SaveExtractionAsync(ExtractionSaveDto extraction) =>
        await ExecuteCommand(new KntSummarySaveExtractionAsyncCommand(Service, extraction));

    public async Task<Result<List<SavedExtractionDto>>> GetSavedExtractionsAsync() =>
        await ExecuteCommand(new KntSummaryGetSavedExtractionsAsyncCommand(Service));

    public async Task<Result<ScheduledSummariesInfoDto>> GetScheduledSummariesAsync() =>
        await ExecuteCommand(new KntSummaryGetScheduledSummariesAsyncCommand(Service));

    public async Task<Result<ScheduledSummariesDto>> SaveScheduledSummariesAsync(ScheduledSummariesDto schedules) =>
        await ExecuteCommand(new KntSummarySaveScheduledSummariesAsyncCommand(Service, schedules));

    public async Task<Result<string>> RunScheduledSummaryNowAsync(Guid scheduleId) =>
        await ExecuteCommand(new KntSummaryRunScheduledSummaryNowAsyncCommand(Service, scheduleId));

    public async Task<Result<ScheduledSummaryRunDto>> TakeScheduledSummaryAsync(DateTime now) =>
        await ExecuteCommand(new KntSummaryTakeScheduledSummaryAsyncCommand(Service, now));

    public async Task<Result<int>> SaveScheduledSummaryRunAsync(ScheduledSummaryStateDto state, DateTime now) =>
        await ExecuteCommand(new KntSummarySaveScheduledSummaryRunAsyncCommand(Service, state, now));
}
