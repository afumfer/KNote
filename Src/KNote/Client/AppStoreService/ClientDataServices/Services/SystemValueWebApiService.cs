using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class SystemValueWebApiService : BaseService, ISystemValueWebApiService
{
    public SystemValueWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<string>> GetRepositoryNameAsync(CancellationToken cancellationToken = default) =>
        SendAsync<string>(ct => _httpClient.GetAsync($"api/systemvalues/repositoryname", ct), "Get repository name",
            cancellationToken: cancellationToken);

    // The mark once read, and the reading under way (the viewers of a page ask at the same time: one request).
    private string? _citationMark;
    private Task<string>? _readingCitationMark;

    public Task<string> GetCitationMarkAsync()
    {
        if (_citationMark != null)
            return Task.FromResult(_citationMark);
        if (_readingCitationMark is not { IsCompleted: false })
            _readingCitationMark = ReadCitationMarkAsync();
        return _readingCitationMark;
    }

    private async Task<string> ReadCitationMarkAsync()
    {
        var result = await LoadCitationMarkAsync();
        return result.IsValid ? result.Entity : _citationMark ?? NoteCitationLinker.DefaultMark;
    }

    public async Task<Result<string>> LoadCitationMarkAsync()
    {
        var result = await SendAsync<string>(ct => _httpClient.GetAsync("api/systemvalues/citationmark", ct), "Get the mark of note citations", notifyErrors: false);
        if (result.IsValid && NoteCitationLinker.IsValidMark(result.Entity))
            result.Entity = _citationMark = NoteCitationLinker.NormalizeMark(result.Entity);
        else if (result.IsValid)
            result.AddErrorMessage("The mark of note citations read is not valid.");
        return result;
    }

    public void ForgetCitationMark()
    {
        _citationMark = null;
        _readingCitationMark = null;
    }

    public async Task<Result<RepositoryInfoDto>> SaveCitationMarkAsync(string mark)
    {
        var result = await SendAsync<RepositoryInfoDto>(ct => _httpClient.PutAsJsonAsync("api/systemvalues/citationmark", mark, ct),
            "Save the mark of note citations", true);
        if (result.IsValid && result.Entity != null)
            _citationMark = NoteCitationLinker.NormalizeMark(result.Entity.CitationMark);
        return result;
    }
}
