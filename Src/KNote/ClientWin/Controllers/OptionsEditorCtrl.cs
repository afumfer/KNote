using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

[KntAuthorize(EnumRoles.Staff, AuthorizationScope.Application)]
public class OptionsEditorCtrl : CtrlEditorBase<IViewEditor<OptionsModel>, OptionsModel>
{
    /// <summary>The repositories that can be the catalog, with none as the first one.</summary>
    public List<CatalogRepositoryOption> CatalogRepositories =>
        CatalogRepositoryOption.All(Store.Settings, Store.GetAllServiceRef().Select(s => s.RepositoryRef));

    #region Constructor 

    public OptionsEditorCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.OptionsEditor_OptionsEditor;
    }

    #endregion 

    #region Controller editor implementation 

    protected override IViewEditor<OptionsModel> CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<OptionsEditorCtrl, IViewEditor<OptionsModel>>(this);
    }

    public override Task<bool> LoadModelById(IKntService service, Guid id, bool refreshView = true)
    {
        throw new NotImplementedException();
    }

    public override Task<bool> NewModel(IKntService service = null)
    {
        throw new NotImplementedException();
    }

    public override Task<bool> SaveModel()
    {
        View.RefreshModel();

        if (!Model.IsDirty())
            return Task.FromResult(true);

        var msgVal = Model.GetErrorMessage(false);
        if (!string.IsNullOrEmpty(msgVal))
        {
            View.ShowInfo(msgVal);
            return Task.FromResult(false);
        }

        var catalogChanged = !ReferenceEquals(Model.CatalogRepository.Repository, CatalogRepositoryOption.Of(Store.Settings).Repository);
        ServiceRef catalog = null;
        if (catalogChanged && Model.CatalogRepository.Repository != null)
        {
            catalog = OpenCatalog(Model.CatalogRepository.Repository);
            if (catalog == null)
                return Task.FromResult(false);
            Model.CatalogRepository = new CatalogRepositoryOption(catalog.RepositoryRef);
        }

        Model.ApplyTo(Store.Settings, Store.State);
        if (catalogChanged)
            Store.SetAssistantServiceRef(catalog);
        Store.SaveConfig();

        Finalize();
        return Task.FromResult(true);
    }

    // The catalog has its own entry in the configuration, so it is opened with a copy: removing the link of the repository, or editing
    // it, doesn't change the catalog. As when the app starts (Program), it is only read and the role of the user there isn't asked for.
    // Null, and said, if it can't be opened.
    private ServiceRef OpenCatalog(RepositoryRef repository)
    {
        var copy = new RepositoryRef
        {
            Name = repository.Name,
            ConnectionString = repository.ConnectionString,
            Provider = repository.Provider,
            Orm = repository.Orm,
            ResourcesContainer = repository.ResourcesContainer,
            ResourcesContainerRootPath = repository.ResourcesContainerRootPath,
            ResourcesContainerRootUrl = repository.ResourcesContainerRootUrl,
            ResourceContentInDB = repository.ResourceContentInDB
        };
        try
        {
            using (new WaitCursor())
                return new ServiceRef(copy, Store.AppUserName, false, Store.Logger, enforceAuthorization: false);
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "Catalog repository {name} could not be opened.", repository.Name);
            View.ShowInfo(string.Format(WinTexts.OptionsEditor_TheRepositoryCouldNotBeOpened, repository.Name, Environment.NewLine, ex.Message));
            return null;
        }
    }

    public override Task<bool> DeleteModel(IKntService service, Guid id)
    {
        throw new NotImplementedException();
    }

    public override Task<bool> DeleteModel()
    {
        throw new NotImplementedException();
    }

    #endregion
}

