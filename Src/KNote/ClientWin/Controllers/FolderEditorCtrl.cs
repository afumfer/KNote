using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

[KntAuthorize(EnumRoles.ProjectManager)]
public class FolderEditorCtrl : CtrlNoteEditorBase<IViewEditor<FolderDto>, FolderDto>
{
    #region Constructor 

    public FolderEditorCtrl(Store store): base(store)
    {
        ControllerName = WinTexts.FolderEditorForm_Text;
    }

    #endregion

    #region IEditorView

    protected override IViewEditor<FolderDto> CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<FolderEditorCtrl, IViewEditor<FolderDto>>(this);
    }

    #endregion

    #region Controller override methods

    public override async Task<bool> LoadModelById(IKntService service, Guid id, bool refreshView = true)
    {
        try
        {
            Service = service;

            Model = (await Service.Folders.GetAsync(id)).Entity;
            Model.SetIsDirty(false);
            if(refreshView)
                View.RefreshView();
            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;                
        }            
    }

    public override Task<bool> NewModel(IKntService service)
    {            
        Service = service;

        // TODO: call service for new model
        Model = new FolderDto();
        return Task.FromResult(true);
    }

    protected override async Task<bool> SaveModelCore()
    {
        View.RefreshModel();

        if (!Model.IsDirty())
            return true;

        var isNew = (Model.FolderId == Guid.Empty);

        var msgVal = Model.GetErrorMessage();
        if (!string.IsNullOrEmpty(msgVal))
        {
            View.ShowInfo(msgVal);
            return false;
        }

        try
        {                
            Result<FolderDto> response;
            if (AutoDBSave)
            {
                response = await Service.Folders.SaveAsync(Model);
                Model = response.Entity;
                Model.SetIsDirty(false);
            }
            else
            {
                response = new Result<FolderDto>();
                Model.SetIsDirty(true);
                response.Entity = Model;
            }

            if (response.IsValid)
            {
                if (!isNew)
                    OnSavedEntity(response.Entity);
                else
                    OnAddedEntity(response.Entity);

                Finalize();
            }
            else
            {
                View.ShowInfo(response.ErrorMessage);
                return false;
            }
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }

        return true;
    }

    public async override Task<bool> DeleteModel(IKntService service, Guid id)
    {
        var result = View.ShowInfo(WinTexts.FolderEditor_AreYouSureYouWantTo, WinTexts.KNoteManagementForm_ToolDeleteNote_ToolTipText, MessageBoxButtons.YesNo);
        if (result == DialogResult.Yes || result == DialogResult.Yes)
        {
            try
            {
                var response = await service.Folders.DeleteAsync(id);

                if (response.IsValid)
                {
                    OnDeletedEntity(response.Entity);
                    return true;
                }
                else
                    View.ShowInfo(response.ErrorMessage);
            }
            catch (Exception ex)
            {
                View.ShowInfo(ex.Message);                    
            }
        }
        return false;
    }

    public async override Task<bool> DeleteModel()
    {
        return await DeleteModel(Service, Model.FolderId);
    }

    #endregion
}
