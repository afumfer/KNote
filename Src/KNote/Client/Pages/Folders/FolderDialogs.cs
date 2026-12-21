using KNote.Client.AppStoreService;
using KNote.Client.Shared;
using KNote.Model.Dto;
using Radzen;
using KNote.Client.Resources;

namespace KNote.Client.Pages.Folders;

/// <summary>
/// The folder use cases shared by the folders management (Admin panel) and the tree panel: each one returns whether
/// the folders changed, so the page reads its tree again. Who can use them is checked by the page.
/// </summary>
public static class FolderDialogs
{
    /// <summary>A new folder, inside the selected one (AppState.SelectedFolder).</summary>
    public static async Task<bool> NewAsync(DialogService dialogService)
    {
        object? result = await dialogService.OpenAsync<FolderNew>(WebTexts.FolderDialogs_NewFolder,
            new Dictionary<string, object?>(), KntDialogs.Framed(KntDialogs.Medium()));
        return result != null;
    }

    public static async Task<bool> EditAsync(DialogService dialogService, FolderDto folder)
    {
        object? result = await dialogService.OpenAsync<FolderEdit>(WebTexts.FolderDialogs_EditFolder,
            new Dictionary<string, object?> { { "FolderId", folder.FolderId.ToString() } }, KntDialogs.Framed(KntDialogs.Medium()));
        return result != null;
    }

    /// <summary>Asks and deletes the folder.</summary>
    public static async Task<bool> DeleteAsync(DialogService dialogService, IStore store, FolderDto folder)
    {
        var confirmed = await dialogService.Confirm(
            string.Format(WebTexts.FolderDialogs_AreYouSureYouWantDelete, folder.Name),
            WebTexts.FolderWebApi_DeleteFolder,
            new ConfirmOptions { OkButtonText = WebTexts.FolderDialogs_Yes, CancelButtonText = WebTexts.FolderDialogs_No });
        if (confirmed != true)
            return false;

        var result = await store.Folders.DeleteAsync(folder.FolderId);
        return result.IsValid;
    }
}
