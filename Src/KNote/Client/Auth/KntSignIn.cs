using KNote.Client.AppStoreService;
using KNote.Client.Pages.Auth;
using KNote.Client.Shared;
using KNote.Model;
using KNote.Model.Dto;
using Microsoft.AspNetCore.Components;
using Radzen;
using KNote.Client.Resources;

namespace KNote.Client.Auth;

/// <summary>
/// Signing in and registering: the dialog, the request and the session. Used by the header (Pages/Auth/AdminLogin,
/// which then goes to Home) and by a page that needs a signed in user (Shared/KntAccessDenied, which stays on that
/// page: once the session changes, the router shows it). One at a time: a click repeated opens one dialog.
/// A session is in one repository of the server: when the credentials are valid in several, the user chooses one
/// (Pages/Auth/ChooseRepository) and signs in again with it; changing repository is signing in again.
/// </summary>
public class KntSignIn
{
    private readonly IStore store;
    private readonly ILoginService loginService;
    private readonly DialogService dialogService;
    private readonly NotificationService notificationService;
    private readonly NavigationManager navigationManager;
    private readonly KntSingleFlight signing = new();

    public KntSignIn(IStore store, ILoginService loginService, DialogService dialogService,
        NotificationService notificationService, NavigationManager navigationManager)
    {
        this.store = store;
        this.loginService = loginService;
        this.dialogService = dialogService;
        this.notificationService = notificationService;
        this.navigationManager = navigationManager;
    }

    public bool IsBusy => signing.IsBusy;

    /// <summary>Asks for the credentials and signs in; then goes to Home if goHome.</summary>
    public Task SignInAsync(bool goHome) => signing.RunAsync(() => SignInCoreAsync(goHome));

    /// <summary>Asks for the new user's data, registers them and signs in; then goes to Home if goHome.</summary>
    public Task RegisterAsync(bool goHome) => signing.RunAsync(() => RegisterCoreAsync(goHome));

    /// <summary>Signs the user in again (the credentials are checked again) to choose another repository; then goes to
    /// Home.</summary>
    public Task ChangeRepositoryAsync() => signing.RunAsync(ChangeRepositoryCoreAsync);

    /// <summary>Signs in with credentials already known (e.g. the new password set in several repositories), choosing
    /// the repository if they are valid in several; then goes to Home if goHome.</summary>
    public Task SignInWithAsync(UserCredentialsDto credentials, bool goHome) => signing.RunAsync(async () =>
    {
        var result = await LoginInChosenRepositoryAsync(credentials);
        if (result != null)
            await StartSessionAsync(result, goHome);
    });

    private async Task SignInCoreAsync(bool goHome)
    {
        UserCredentialsDto? credentials = await dialogService.OpenAsync<Login>(string.Format(WebTexts.SignIn_Login, KntConst.AppName),
            new Dictionary<string, object?>(), KntDialogs.Framed(KntDialogs.Small()));
        if (credentials == null)
            return;

        var result = await LoginInChosenRepositoryAsync(credentials);
        if (result != null)
            await StartSessionAsync(result, goHome);
    }

    private async Task ChangeRepositoryCoreAsync()
    {
        var current = loginService.RepositoryId;
        UserCredentialsDto? credentials = await dialogService.OpenAsync<Login>(WebTexts.SignIn_ChangeRepository,
            new Dictionary<string, object?> { { "UserName", store.AppState.UserName }, { "ChangingRepository", true } },
            KntDialogs.Framed(KntDialogs.Small()));
        if (credentials == null)
            return;

        var result = await LoginInChosenRepositoryAsync(credentials, current);
        if (result == null)
            return;
        if (result.success && AuthenticationProviderJWT.RepositoryIdOf(result.token) == current)
        {
            notificationService.Notify(new NotificationMessage { Severity = NotificationSeverity.Info, Summary = WebTexts.SignIn_ChangeRepository,
                Detail = result.Repositories == null && credentials.RepositoryId == null
                    ? WebTexts.SignIn_YourUserHasNoOtherRepository
                    : WebTexts.SignIn_YouAreStillInTheSame, Duration = 6000 });
            return;
        }

        await StartSessionAsync(result, goHome: true);
    }

    // The sign in's answer, after choosing the repository if the credentials are valid in several; null if the user
    // didn't choose one.
    private async Task<UserTokenDto?> LoginInChosenRepositoryAsync(UserCredentialsDto credentials, Guid? currentRepositoryId = null)
    {
        credentials.RepositoryId = null;
        var result = await store.Users.LoginAsync(credentials);
        if (result?.Repositories is not { Count: > 1 } repositories)
            return result;

        Guid? repositoryId = await dialogService.OpenAsync<ChooseRepository>(WebTexts.SignIn_ChooseARepository,
            new Dictionary<string, object?> { { "Repositories", repositories }, { "CurrentRepositoryId", currentRepositoryId } },
            KntDialogs.Framed(KntDialogs.Small()));
        if (repositoryId == null)
            return null;

        credentials.RepositoryId = repositoryId;
        return await store.Users.LoginAsync(credentials);
    }

    private async Task RegisterCoreAsync(bool goHome)
    {
        UserRegisterDto? newUser = await dialogService.OpenAsync<Register>(WebTexts.SignIn_Register,
            new Dictionary<string, object?>(), KntDialogs.Framed(KntDialogs.Medium()));
        if (newUser == null)
            return;

        // The new user's role is decided by the server (see KntUsersRegisterAsyncCommand).
        await StartSessionAsync(await store.Users.RegisterAsync(newUser), goHome);
    }

    private async Task StartSessionAsync(UserTokenDto? result, bool goHome)
    {
        if (result == null || !result.success)
        {
            await dialogService.Alert(result?.error ?? WebTexts.SignIn_TheUserCouldNotBeSigned, WebTexts.SignIn_Error, new AlertOptions { OkButtonText = WebTexts.NoteTaskEditor_Ok });
            return;
        }

        notificationService.Notify(new NotificationMessage { Severity = NotificationSeverity.Success, Summary = WebTexts.SignIn_LoginUser, Detail = WebTexts.SignIn_AuthenticatedUse, Duration = 3000 });
        await loginService.Login(result.token);
        if (goHome)
            navigationManager.NavigateTo("");
    }
}
