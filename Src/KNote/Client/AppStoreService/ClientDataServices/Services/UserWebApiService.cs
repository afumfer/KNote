using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class UserWebApiService : BaseService, IUserWebApiService
{
    public UserWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<List<UserDto>>> GetAllAsync(PageIdentifier? pagination = null, CancellationToken cancellationToken = default)
    {
        string urlApi;
        if (pagination == null)
            urlApi = @"api/users";
        else
            urlApi = $"api/users?pageNumber={pagination.PageNumber}&pageSize={pagination.PageSize}";

        return SendAsync<List<UserDto>>(ct => _httpClient.GetAsync(urlApi, ct), WebTexts.UserWebApi_GetUsers, cancellationToken: cancellationToken);
    }

    public Task<Result<UserDto>> DeleteAsync(Guid userId, CancellationToken cancellationToken = default) =>
        SendAsync<UserDto>(ct => _httpClient.DeleteAsync($"api/users/{userId}", ct), WebTexts.UserWebApi_DeleteUser, true, cancellationToken);

    public Task<Result<UserDto>> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
        SendAsync<UserDto>(ct => _httpClient.GetAsync($"api/users/{userId}", ct), WebTexts.UserWebApi_GetUser, cancellationToken: cancellationToken);

    public Task<Result<UserDto>> SaveAsync(UserDto user, CancellationToken cancellationToken = default) =>
        SendAsync<UserDto>(ct => user.UserId == Guid.Empty
                ? _httpClient.PostAsJsonAsync($"api/users", user, ct)
                : _httpClient.PutAsJsonAsync($"api/users", user, ct),
            WebTexts.UserWebApi_SaveUser, true, cancellationToken);

    public Task<UserTokenDto?> RegisterAsync(UserRegisterDto user, CancellationToken cancellationToken = default) =>
        SendForTokenAsync(ct => _httpClient.PostAsJsonAsync($"api/users/register", user, ct), cancellationToken);

    public Task<UserTokenDto?> LoginAsync(UserCredentialsDto user, CancellationToken cancellationToken = default) =>
        SendForTokenAsync(ct => _httpClient.PostAsJsonAsync($"api/users/login", user, ct), cancellationToken);

    public Task<Result<UserDto>> SetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken = default) =>
        SendAsync<UserDto>(ct => _httpClient.PutAsJsonAsync($"api/users/{userId}/password", new UserSetPasswordDto { NewPassword = newPassword }, ct),
            WebTexts.UserWebApi_SetPassword, true, cancellationToken);

    public Task<Result<string>> ForgotPasswordAsync(UserForgotPasswordDto request, CancellationToken cancellationToken = default) =>
        SendAsync<string>(ct => _httpClient.PostAsJsonAsync("api/users/forgot-password", request, ct), WebTexts.UserWebApi_ForgotYourPassword, cancellationToken: cancellationToken);

    public Task<Result<UserTokenDto>> ResetPasswordAsync(UserResetPasswordDto reset, CancellationToken cancellationToken = default) =>
        SendAsync<UserTokenDto>(ct => _httpClient.PostAsJsonAsync("api/users/reset-password", reset, ct), WebTexts.UserWebApi_SetANewPassword, cancellationToken: cancellationToken);

    public Task<Result<UserProfileDto>> GetProfileAsync(CancellationToken cancellationToken = default) =>
        SendAsync<UserProfileDto>(ct => _httpClient.GetAsync("api/users/me", ct), WebTexts.UserWebApi_GetProfile, cancellationToken: cancellationToken);

    public Task<Result<UserProfileDto>> SaveProfileAsync(UserProfileDto profile, CancellationToken cancellationToken = default) =>
        SendAsync<UserProfileDto>(ct => _httpClient.PutAsJsonAsync("api/users/me", profile, ct), WebTexts.UserWebApi_SaveProfile, true, cancellationToken);

    public Task<Result<UserTokenDto>> ChangePasswordAsync(UserChangePasswordDto passwords, CancellationToken cancellationToken = default) =>
        SendAsync<UserTokenDto>(ct => _httpClient.PostAsJsonAsync("api/users/me/password", passwords, ct), WebTexts.UserWebApi_ChangePassword, true, cancellationToken);

    // Login and register answer with a UserTokenDto, not a Result: a failure without that answer (no network, the
    // server down, an answer that isn't one) is a UserTokenDto not successful with its reason, as the server's own.
    private static async Task<UserTokenDto?> SendForTokenAsync(Func<CancellationToken, Task<HttpResponseMessage>> send,
        CancellationToken cancellationToken)
    {
        try
        {
            using var httpRes = await send(cancellationToken);
            return await httpRes.Content.ReadFromJsonAsync<UserTokenDto>(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new UserTokenDto { success = false, error = WebTexts.Base_TheRequestWasCancelled };
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return new UserTokenDto { success = false, error = string.Format(WebTexts.Base_ErrorTheWebServerCouldNot, ex.Message) };
        }
        catch (System.Text.Json.JsonException ex)
        {
            return new UserTokenDto { success = false, error = string.Format(WebTexts.UserWebApi_ErrorTheWebServerSAnswer, ex.Message) };
        }
    }
}
