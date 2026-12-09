using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Interfaces;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>
/// Minimal IKntRelationsService test double: the members exercised by the tests work through settable delegates; everything
/// else throws, so an unexpectedly-touched member fails loudly instead of silently returning a default value.
/// </summary>
internal class FakeKntRelationsService : IKntRelationsService
{
    public Func<RelationsMaintainRequest, Task<Result<RelationsProgressDto>>>? MaintainAsyncImpl { get; set; }

    public Task<Result<RelationsProgressDto>> MaintainAsync(RelationsMaintainRequest request) =>
        (MaintainAsyncImpl ?? throw new NotSupportedException($"{nameof(MaintainAsync)} not configured for this test"))(request);

    public Func<Guid, Task<Result<NoteSuggestionsDto>>>? GetSuggestedAsyncImpl { get; set; }

    public Task<Result<NoteSuggestionsDto>> GetSuggestedAsync(Guid noteId, CancellationToken cancellationToken = default) =>
        (GetSuggestedAsyncImpl ?? throw new NotSupportedException($"{nameof(GetSuggestedAsync)} not configured for this test"))(noteId);

    public Func<RelationGraphRequest, Task<Result<RelationGraphDto>>>? GetGraphAsyncImpl { get; set; }

    public Task<Result<RelationGraphDto>> GetGraphAsync(RelationGraphRequest request, CancellationToken cancellationToken = default) =>
        (GetGraphAsyncImpl ?? throw new NotSupportedException($"{nameof(GetGraphAsync)} not configured for this test"))(request);

    public Func<RelationConfirmDto, Task<Result<TraceNoteDto>>>? ConfirmAsyncImpl { get; set; }

    public Task<Result<TraceNoteDto>> ConfirmAsync(RelationConfirmDto request) =>
        (ConfirmAsyncImpl ?? throw new NotSupportedException($"{nameof(ConfirmAsync)} not configured for this test"))(request);

    public Func<RelationPairDto, Task<Result>>? DismissAsyncImpl { get; set; }

    public Task<Result> DismissAsync(RelationPairDto pair) =>
        (DismissAsyncImpl ?? throw new NotSupportedException($"{nameof(DismissAsync)} not configured for this test"))(pair);
}
