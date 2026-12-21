using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// Section Â«Semantic indexÂ» of the KNote Atlas window (AtlasCtrl, CU-03): the status of the
/// repository's semantic index and creating, updating or rebuilding it (Service.SemanticSearch), with its progress, its
/// cancellation and the indexes of other models kept in the repository. The run is the Store's (Store.SemanticIndex,
/// one at a time in the app): it goes on when the editor is closed, and opening it again shows its progress. Included
/// in the KNote Atlas window (no [KntAuthorize]: it decides); the commands check the role (Admin to run).
/// </summary>
public class RepositorySemanticIndexCtrl : CtrlViewEmbeddableBase<IViewSemanticIndex>
{
    #region Constructor

    public RepositorySemanticIndexCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.RepositorySemanticIndexForm_Text;
        Store.Events.Subscribe<SemanticIndexProgressChanged>(OnProgressChanged);
        Store.Events.Subscribe<ResourceProcessingProgressChanged>(OnResourcesProgressChanged);
    }

    #endregion

    #region Properties

    public IKntService Service { get; private set; }

    public string RepositoryName { get; set; }

    public SemanticIndexStatusDto Status { get; private set; }

    // The run of this repository (running or the last one), or null.
    public SemanticIndexProgressDto Progress => Store.SemanticIndex.IsOf(Service) ? Store.SemanticIndex.Progress : null;

    public bool IsRunning => Store.SemanticIndex.IsRunning && Store.SemanticIndex.IsOf(Service);

    // Another repository's run: this one waits (one at a time in the app).
    public bool OtherRepositoryRunning => Store.SemanticIndex.IsRunning && !Store.SemanticIndex.IsOf(Service);

    // One run of the index at a time in the app; with another run of KNote Atlas going on (the resources, a summary), it waits in the
    // queue of the app's engine (T.2b).
    public bool CanRun => Status?.IndexKey != null && Status.EmbeddingModelAvailable && !Store.SemanticIndex.IsRunning;

    public bool CanUpdate => CanRun && !(Status.Status == EnumSemanticIndexStatus.Ready && Status.PendingNotes == 0);

    public bool CanRebuild => CanRun && Status.Status != EnumSemanticIndexStatus.None;

    public string RunText => Status?.Status == EnumSemanticIndexStatus.None ? WinTexts.RepositorySemanticIndexForm_ButtonRun : WinTexts.RepositorySemanticIndex_UpdateNow;

    public string StatusText =>
        Status == null ? "" : Status.IndexKey == null
            ? WinTexts.RepositorySemanticIndex_TheRepositoryHasNoEmbeddingModel
            : string.Format(WinTexts.RepositorySemanticIndex_Model, SemanticIndexTexts.Status(Status), Status.IndexKey);

    public string CountsText => Status?.IndexKey == null ? "" : SemanticIndexTexts.Counts(Status);

    public string LastCreationText => Status?.IndexKey == null ? "" : SemanticIndexTexts.LastCreation(Status) ?? "";

    public string WarningText =>
        Status?.IndexKey != null && !Status.EmbeddingModelAvailable
            ? string.Format(WinTexts.RepositorySemanticIndex_ThisInstallationHasNoEmbeddingsProvider, Status.EmbeddingModel)
            : OtherRepositoryRunning
                ? string.Format(WinTexts.RepositorySemanticIndex_TheIndexOfIsBeingCreated, Store.SemanticIndex.RepositoryName)
                : Store.ResourceProcessing.IsRunning
                    ? string.Format(WinTexts.RepositorySemanticIndex_TheResourcesOfAreBeingProcessed, Store.ResourceProcessing.RepositoryName)
                    : "";

    public string ProgressText => Progress is { } progress ? SemanticIndexTexts.Progress(progress) : "";

    public List<string> ErrorLines =>
        Progress is { ErrorsCount: > 0 } progress ? new[] { SemanticIndexTexts.Errors(progress) }.Concat(progress.Errors).ToList() : new();

    #endregion

    #region Controller implementation

    protected override IViewSemanticIndex CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<RepositorySemanticIndexCtrl, IViewSemanticIndex>(this);
    }

    #endregion

    #region Public methods

    // Reads the status of the index of the repository.
    public async Task<bool> LoadAsync(IKntService service, string repositoryName)
    {
        Service = service;
        RepositoryName = repositoryName;
        return await RefreshStatusAsync();
    }

    public async Task<bool> RefreshStatusAsync()
    {
        if (Service == null)
            return false;

        try
        {
            // It counts the pending notes: off the UI thread.
            var service = Service;
            var result = await OffUiThread.RunAsync(() => service.SemanticSearch.GetIndexStatusAsync());
            // Another repository was chosen meanwhile: its own read shows it.
            if (service != Service)
                return false;
            if (!result.IsValid)
            {
                ShowResultError(result);
                return false;
            }
            Status = result.Entity;
            View.RefreshView();
            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }
    }

    // Creates or updates the index (its pending notes) or rebuilds it, after saying what it is going to do.
    public bool Run(bool rebuild)
    {
        if (!(rebuild ? CanRebuild : CanUpdate))
            return false;

        var answer = View.ShowInfo(SemanticIndexTexts.RunConfirmation(Status, rebuild, IsPaidModel()), SemanticIndexTexts.RunTitle(Status, rebuild),
            MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
        if (answer != DialogResult.OK)
            return false;

        if (!Store.SemanticIndex.Start(Service, RepositoryName, rebuild))
            return false;
        View.RefreshView();
        return true;
    }

    public void CancelRun()
    {
        if (IsRunning)
            Store.SemanticIndex.Cancel();
    }

    public async Task<bool> DeleteIndexAsync(string indexKey)
    {
        var index = Status?.OtherIndexes.FirstOrDefault(i => i.IndexKey == indexKey);
        if (index == null)
            return false;

        var answer = View.ShowInfo(string.Format(WinTexts.RepositorySemanticIndex_RemoveTheIndexOfTheModel, index.IndexKey, index.Chunks), WinTexts.RepositorySemanticIndex_RemoveAnIndex,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
            return false;

        try
        {
            var result = await Service.SemanticSearch.DeleteModelIndexAsync(indexKey);
            if (!result.IsValid)
            {
                ShowResultError(result);
                return false;
            }
            return await RefreshStatusAsync();
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }
    }

    public override void Dispose()
    {
        Store.Events.Unsubscribe<SemanticIndexProgressChanged>(OnProgressChanged);
        Store.Events.Unsubscribe<ResourceProcessingProgressChanged>(OnResourcesProgressChanged);
        base.Dispose();
    }

    #endregion

    #region Private methods

    // Whether this installation's provider of the embedding model is a paid one (its content is sent).
    private bool IsPaidModel() =>
        Store.Settings.Ai.Providers.Any(p => p.IsEmbeddings && p.IsValid() && p.IsPaid
            && string.Equals(p.Model?.Trim(), Status?.EmbeddingModel, StringComparison.OrdinalIgnoreCase));

    // A run of the resources holds this one back.
    private void OnResourcesProgressChanged(ResourceProcessingProgressChanged e)
    {
        if (Service != null)
            View.RefreshView();
    }

    private async void OnProgressChanged(SemanticIndexProgressChanged e)
    {
        if (Service == null)
            return;

        if (!e.Job.IsOf(Service))
        {
            // Another repository's run started or ended: the buttons change.
            View.RefreshView();
            return;
        }

        View.RefreshProgress();
        if (!e.Job.IsRunning)
            await RefreshStatusAsync();
    }

    #endregion
}
