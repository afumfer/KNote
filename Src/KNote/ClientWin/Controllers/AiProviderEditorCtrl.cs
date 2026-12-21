using KNote.Ai;
using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// Single AI provider add/edit popup, used by AiProvidersManageCtrl. Unlike NoteTypeEditorCtrl/
/// RepositoryEditorCtrl, AiProviderRef is not persisted through IKntService nor identified by a
/// Guid: it lives purely in Store.Settings.Ai.Providers (an in-memory List<AiProviderRef>,
/// same reference as AiProvidersManageCtrl.ListEntities) and is saved to KNoteData.config via
/// Store.SaveConfig() - same approach as OptionsEditorCtrl for the rest of the settings.
/// </summary>
public class AiProviderEditorCtrl : CtrlEditorBase<IViewEditor<AiProviderRef>, AiProviderRef>
{
    #region Constructor

    public AiProviderEditorCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.AiProviderEditorForm_Text;
    }

    #endregion

    #region Controller editor implementation

    protected override IViewEditor<AiProviderRef> CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<AiProviderEditorCtrl, IViewEditor<AiProviderRef>>(this);
    }

    // Not applicable: AiProviderRef has no Guid identity. Use LoadModel(null, item, ...) instead.
    public override Task<bool> LoadModelById(IKntService service, Guid id, bool refreshView = true)
    {
        throw new NotImplementedException();
    }

    public override Task<bool> NewModel(IKntService service = null)
    {
        Model = new AiProviderRef();
        return Task.FromResult(true);
    }

    public override Task<bool> SaveModel()
    {
        View.RefreshModel();

        if (!Model.IsDirty())
            return Task.FromResult(true);

        var msgVal = Model.GetErrorMessage();
        if (!string.IsNullOrEmpty(msgVal))
        {
            View.ShowInfo(msgVal);
            return Task.FromResult(false);
        }

        var isNew = !Store.Settings.Ai.Providers.Contains(Model);
        if (isNew)
            Store.Settings.Ai.Providers.Add(Model);

        Store.SaveConfig();
        Model.SetIsDirty(false);

        if (isNew)
            OnAddedEntity(Model);
        else
            OnSavedEntity(Model);

        Finalize();
        return Task.FromResult(true);
    }

    // Not applicable: see LoadModelById. Use DeleteModel() with Model preloaded via LoadModel(...).
    public override Task<bool> DeleteModel(IKntService service, Guid id)
    {
        throw new NotImplementedException();
    }

    public override Task<bool> DeleteModel()
    {
        var result = View.ShowInfo(string.Format(WinTexts.AiProviderEditor_AreYouSureYouWantTo, Model.Alias),
            WinTexts.AiProviderEditor_DeleteAIProvider, MessageBoxButtons.YesNo);
        if (result != DialogResult.Yes)
            return Task.FromResult(false);

        Store.Settings.Ai.Providers.Remove(Model);
        Store.SaveConfig();
        OnDeletedEntity(Model);
        return Task.FromResult(true);
    }

    #endregion

    #region Test

    // A model that Ollama has to load first can take a while.
    public static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(120);

    // "Test" of the provider as it is in the view (saved or not): a chat model answers a question, an embedding model
    // gives a vector. The result says what the model answered or why it failed (AiProviderTester, as KNote Local).
    public async Task<Result<string>> TestAsync(AiProviderRef candidate)
    {
        using var timeout = new CancellationTokenSource(TestTimeout);
        return await AiProviderTester.TestAsync(candidate, timeout.Token);
    }

    #endregion
}
