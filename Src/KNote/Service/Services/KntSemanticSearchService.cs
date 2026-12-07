using System;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.ServicesCommands;

namespace KNote.Service.Services;

public class KntSemanticSearchService : KntServiceBase, IKntSemanticSearchService
{
    #region Constructor

    public KntSemanticSearchService(IKntService service) : base(service)
    {

    }

    #endregion

    #region IKntSemanticSearchService

    public async Task<Result<SemanticIndexStatusDto>> GetIndexStatusAsync()
    {
        var command = new KntSemanticSearchGetIndexStatusAsyncCommand(Service);
        return await ExecuteCommand(command);
    }

    public async Task<Result<SemanticIndexProgressDto>> RunIndexAsync(SemanticIndexRunRequest request)
    {
        var command = new KntSemanticSearchRunIndexAsyncCommand(Service, request);
        return await ExecuteCommand(command);
    }

    public async Task<Result<SemanticIndexProgressDto>> RefreshPendingAsync(SemanticIndexRefreshRequest request)
    {
        var command = new KntSemanticSearchRefreshPendingAsyncCommand(Service, request);
        return await ExecuteCommand(command);
    }

    public async Task<Result<SemanticIndexProgressDto>> MaintainIndexAsync(SemanticIndexMaintainRequest request)
    {
        var command = new KntSemanticSearchMaintainIndexAsyncCommand(Service, request);
        return await ExecuteCommand(command);
    }

    public async Task<Result<JobLeaseDto>> GetIndexMaintainerAsync()
    {
        var command = new KntSemanticSearchGetIndexMaintainerAsyncCommand(Service);
        return await ExecuteCommand(command);
    }

    public async Task<Result> DeleteModelIndexAsync(string indexKey)
    {
        var command = new KntSemanticSearchDeleteModelIndexAsyncCommand(Service, indexKey);
        return await ExecuteCommand(command);
    }

    public async Task<Result<SemanticSearchResultDto>> SearchAsync(SemanticSearchRequestDto request, CancellationToken cancellationToken = default)
    {
        var command = new KntSemanticSearchSearchAsyncCommand(Service, request, cancellationToken);
        return await ExecuteCommand(command);
    }

    public async Task<Result<SemanticSearchResultDto>> GetSimilarNotesAsync(Guid noteId, CancellationToken cancellationToken = default)
    {
        var command = new KntSemanticSearchGetSimilarNotesAsyncCommand(Service, noteId, cancellationToken);
        return await ExecuteCommand(command);
    }

    public async Task<Result<SearchEvaluationSetupDto>> GetSearchEvaluationAsync()
    {
        var command = new KntSemanticSearchGetSearchEvaluationAsyncCommand(Service);
        return await ExecuteCommand(command);
    }

    public async Task<Result<SearchEvaluationQueryResultDto>> EvaluateQueryAsync(SearchEvaluationQueryRequestDto request, CancellationToken cancellationToken = default)
    {
        var command = new KntSemanticSearchEvaluateQueryAsyncCommand(Service, request, cancellationToken);
        return await ExecuteCommand(command);
    }

    public async Task<Result<NoteDto>> SaveSearchEvaluationReportAsync(SearchEvaluationReportDto report)
    {
        var command = new KntSemanticSearchSaveSearchEvaluationReportAsyncCommand(Service, report);
        return await ExecuteCommand(command);
    }

    #endregion
}
