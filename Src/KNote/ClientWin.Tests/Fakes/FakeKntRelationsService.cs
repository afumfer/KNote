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
}
