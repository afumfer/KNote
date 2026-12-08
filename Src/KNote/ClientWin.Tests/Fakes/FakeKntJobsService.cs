using KNote.Model;
using KNote.Model.Jobs;
using KNote.Service.Interfaces;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>
/// Minimal IKntJobsService test double: the members exercised by the tests work through settable delegates; everything else throws,
/// so an unexpectedly-touched member fails loudly instead of silently returning a default value.
/// </summary>
internal class FakeKntJobsService : IKntJobsService
{
    public Func<Task<Result<JobsSettingsDto>>>? GetSettingsAsyncImpl { get; set; }
    public Func<JobsSettingsDto, Task<Result<JobsSettingsDto>>>? SaveSettingsAsyncImpl { get; set; }
    public Func<Task<Result<List<JobStateDto>>>>? GetStatesAsyncImpl { get; set; }

    public Task<Result<JobsSettingsDto>> GetSettingsAsync() =>
        (GetSettingsAsyncImpl ?? throw new NotSupportedException($"{nameof(GetSettingsAsync)} not configured for this test"))();

    public Task<Result<JobsSettingsDto>> SaveSettingsAsync(JobsSettingsDto settings) =>
        (SaveSettingsAsyncImpl ?? throw new NotSupportedException($"{nameof(SaveSettingsAsync)} not configured for this test"))(settings);

    public Task<Result<List<JobStateDto>>> GetStatesAsync() =>
        (GetStatesAsyncImpl ?? throw new NotSupportedException($"{nameof(GetStatesAsync)} not configured for this test"))();
}
