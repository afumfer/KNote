using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Interfaces;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>
/// Minimal IKntSemanticSearchService test double: only the members exercised by the tests have a working
/// implementation (via settable delegates); everything else throws, so an unexpectedly-touched
/// member fails loudly instead of silently returning a default value.
/// </summary>
internal class FakeKntSemanticSearchService : IKntSemanticSearchService
{
    public Func<Task<Result<SemanticIndexStatusDto>>>? GetIndexStatusAsyncImpl { get; set; }
    public Func<SemanticIndexRunRequest, Task<Result<SemanticIndexProgressDto>>>? RunIndexAsyncImpl { get; set; }
    public Func<SemanticIndexRefreshRequest, Task<Result<SemanticIndexProgressDto>>>? RefreshPendingAsyncImpl { get; set; }
    public Func<SemanticIndexMaintainRequest, Task<Result<SemanticIndexProgressDto>>>? MaintainIndexAsyncImpl { get; set; }
    // Null: without maintenance.
    public JobLeaseDto? IndexMaintainer { get; set; }
    public Func<string, Task<Result>>? DeleteModelIndexAsyncImpl { get; set; }
    public Func<SemanticSearchRequestDto, Task<Result<SemanticSearchResultDto>>>? SearchAsyncImpl { get; set; }
    public Func<Guid, Task<Result<SemanticSearchResultDto>>>? GetSimilarNotesAsyncImpl { get; set; }

    public Task<Result<SemanticIndexStatusDto>> GetIndexStatusAsync() =>
        (GetIndexStatusAsyncImpl ?? throw new NotSupportedException($"{nameof(GetIndexStatusAsync)} not configured for this test"))();

    public Task<Result<SemanticIndexProgressDto>> RunIndexAsync(SemanticIndexRunRequest request) =>
        (RunIndexAsyncImpl ?? throw new NotSupportedException($"{nameof(RunIndexAsync)} not configured for this test"))(request);

    public Task<Result<SemanticIndexProgressDto>> RefreshPendingAsync(SemanticIndexRefreshRequest request) =>
        (RefreshPendingAsyncImpl ?? throw new NotSupportedException($"{nameof(RefreshPendingAsync)} not configured for this test"))(request);

    public Task<Result<SemanticIndexProgressDto>> MaintainIndexAsync(SemanticIndexMaintainRequest request) =>
        (MaintainIndexAsyncImpl ?? throw new NotSupportedException($"{nameof(MaintainIndexAsync)} not configured for this test"))(request);

    public Task<Result<JobLeaseDto>> GetIndexMaintainerAsync() => Task.FromResult(new Result<JobLeaseDto>(IndexMaintainer!));

    public Task<Result> DeleteModelIndexAsync(string indexKey) =>
        (DeleteModelIndexAsyncImpl ?? throw new NotSupportedException($"{nameof(DeleteModelIndexAsync)} not configured for this test"))(indexKey);

    public Task<Result<SemanticSearchResultDto>> SearchAsync(SemanticSearchRequestDto request, CancellationToken cancellationToken = default) =>
        (SearchAsyncImpl ?? throw new NotSupportedException($"{nameof(SearchAsync)} not configured for this test"))(request);

    public Task<Result<SemanticSearchResultDto>> GetSimilarNotesAsync(Guid noteId, CancellationToken cancellationToken = default) =>
        (GetSimilarNotesAsyncImpl ?? throw new NotSupportedException($"{nameof(GetSimilarNotesAsync)} not configured for this test"))(noteId);

    // The search evaluation is only the Web's (KNote Atlas 0.6): not used by ClientWin.
    public Task<Result<SearchEvaluationSetupDto>> GetSearchEvaluationAsync() => throw new NotSupportedException();

    public Task<Result<SearchEvaluationQueryResultDto>> EvaluateQueryAsync(SearchEvaluationQueryRequestDto request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<Result<NoteDto>> SaveSearchEvaluationReportAsync(SearchEvaluationReportDto report) => throw new NotSupportedException();
}
