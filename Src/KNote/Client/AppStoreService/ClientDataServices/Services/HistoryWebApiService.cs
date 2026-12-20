using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class HistoryWebApiService : BaseService, IHistoryWebApiService
{
    public HistoryWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<NoteHistoryPageDto>> GetNoteHistoryAsync(Guid noteId, int skip = 0, CancellationToken cancellationToken = default) =>
        SendAsync<NoteHistoryPageDto>(ct => _httpClient.GetAsync($"api/history/notes/{noteId}?skip={skip}", ct), WebTexts.HistoryWebApi_GetTheHistoryOfTheNote,
            cancellationToken: cancellationToken);

    public Task<Result<NoteVersionViewDto>> GetNoteVersionAsync(Guid noteId, Guid klogId, CancellationToken cancellationToken = default) =>
        // Its error is shown in the window of the version (NoteVersionDialog), not as a notification too.
        SendAsync<NoteVersionViewDto>(ct => _httpClient.GetAsync($"api/history/notes/{noteId}/versions/{klogId}", ct), WebTexts.HistoryWebApi_GetAVersionOfTheNote,
            cancellationToken: cancellationToken, notifyErrors: false);

    public Task<Result<NoteComparisonDto>> GetNoteComparisonAsync(Guid noteId, Guid klogId, bool withCurrentNote, CancellationToken cancellationToken = default) =>
        SendAsync<NoteComparisonDto>(ct => _httpClient.GetAsync(
                $"api/history/notes/{noteId}/compare/{klogId}?withCurrentNote={(withCurrentNote ? "true" : "false")}", ct),
            WebTexts.HistoryWebApi_CompareTheVersionsOfTheNote, cancellationToken: cancellationToken);

    public Task<Result<List<DeletedNoteDto>>> GetDeletedNotesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<DeletedNoteDto>>(ct => _httpClient.GetAsync("api/history/deleted", ct), WebTexts.HistoryWebApi_GetTheDeletedNotes,
            cancellationToken: cancellationToken);

    public Task<Result<NoteRecoverResultDto>> RecoverNoteAsync(Guid noteId) =>
        SendAsync<NoteRecoverResultDto>(ct => _httpClient.PostAsync($"api/history/deleted/{noteId}/recover", null, ct), WebTexts.HistoryWebApi_RecoverTheDeletedNote);

    // The server answers a Result without an entity.
    public async Task<Result> RemoveDeletedNoteAsync(Guid noteId) =>
        await SendAsync<bool>(ct => _httpClient.DeleteAsync($"api/history/deleted/{noteId}", ct), WebTexts.HistoryWebApi_RemoveTheDeletedNotePermanently);

    public Task<Result<RepositoryChangesPageDto>> GetRepositoryChangesAsync(RepositoryChangesQueryDto query, CancellationToken cancellationToken = default) =>
        SendAsync<RepositoryChangesPageDto>(ct => _httpClient.PostAsJsonAsync("api/history/changes", query, ct), WebTexts.HistoryWebApi_GetTheChangesOfTheRepository,
            cancellationToken: cancellationToken);

    public Task<Result<List<string>>> GetRepositoryChangesUsersAsync(RepositoryChangesQueryDto query, CancellationToken cancellationToken = default) =>
        SendAsync<List<string>>(ct => _httpClient.PostAsJsonAsync("api/history/changes/users", query, ct), WebTexts.HistoryWebApi_GetTheUsersOfTheChanges,
            cancellationToken: cancellationToken);

    public Task<Result<HistoryRetentionInfoDto>> GetRetentionAsync(CancellationToken cancellationToken = default) =>
        SendAsync<HistoryRetentionInfoDto>(ct => _httpClient.GetAsync("api/history/retention", ct), WebTexts.HistoryWebApi_GetTheRetentionOfTheHistory,
            cancellationToken: cancellationToken);

    public Task<Result<HistoryRetentionDto>> SaveRetentionAsync(HistoryRetentionDto retention) =>
        SendAsync<HistoryRetentionDto>(ct => _httpClient.PutAsJsonAsync("api/history/retention", retention, ct), WebTexts.HistoryWebApi_SaveTheRetentionOfTheHistory, true);

    // Not canceled with the window: a restore that started finishes.
    public Task<Result<NoteRestoreResultDto>> RestoreNoteVersionAsync(Guid noteId, Guid klogId) =>
        SendAsync<NoteRestoreResultDto>(ct => _httpClient.PostAsync($"api/history/notes/{noteId}/versions/{klogId}/restore", null, ct),
            WebTexts.HistoryWebApi_RestoreAVersionOfTheNote);
}
