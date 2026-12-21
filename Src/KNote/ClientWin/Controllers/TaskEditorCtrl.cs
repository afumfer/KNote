using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

public class TaskEditorCtrl : CtrlEditorBase<IViewEditor<NoteTaskDto>, NoteTaskDto>
{
    #region Constructor 

    public TaskEditorCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.TaskEditor_TaskCommentEditor;
    }

    #endregion

    #region Abstract member implementations 

    protected override IViewEditor<NoteTaskDto> CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<TaskEditorCtrl, IViewEditor<NoteTaskDto>>(this);
    }

    public override Task<bool> NewModel(IKntService service)
    {
        Service = service;

        // TODO: call service for new model
        Model = new NoteTaskDto();
        Model.NoteTaskId = Guid.NewGuid();
        return Task.FromResult(true);
    }

    public async override Task<bool> LoadModelById(IKntService service, Guid id, bool refreshView = true)
    {
        try
        {
            Service = service;

            var res = await Service.Notes.GetNoteTaskAsync(id);
            if (!res.IsValid)
                return false;

            Model = res.Entity;
            Model.SetIsDirty(false);
            if (refreshView)
                View.RefreshView();
            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }
    }

    public override async Task<bool> SaveModel()
    {
        View.RefreshModel();

        if (!Model.IsDirty())
            return true;

        var isNew = (Model.NoteTaskId == Guid.Empty);

        var msgVal = Model.GetErrorMessage();
        if (!string.IsNullOrEmpty(msgVal))
        {
            View.ShowInfo(msgVal);
            return false;
        }

        try
        {
            Result<NoteTaskDto> response;
            if (AutoDBSave)
            {
                response = await Service.Notes.SaveNoteTaskAsync(Model, true);
                Model = response.Entity;
                Model.SetIsDirty(false);
            }
            else
            {
                response = new Result<NoteTaskDto>();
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

    public override async  Task<bool> DeleteModel(IKntService service, Guid id)
    {
        var result = View.ShowInfo(WinTexts.TaskEditor_AreYouSureYouWantTo, WinTexts.MessageEditor_DeleteMessage, MessageBoxButtons.YesNo);
        if (result == DialogResult.Yes || result == DialogResult.Yes)
        {
            try
            {
                Result<NoteTaskDto> response;
                if (AutoDBSave)
                    response = await service.Notes.DeleteNoteTaskAsync(id);
                else
                {
                    var resGet = await service.Notes.GetNoteTaskAsync(id);
                    if (!resGet.IsValid)
                    {
                        response = new Result<NoteTaskDto>();
                        response.Entity = new NoteTaskDto();
                    }
                    else
                        response = resGet;
                }
                    
                if (response.IsValid)
                {
                    response.Entity.SetIsDeleted(true);
                    Model = response.Entity;
                    OnDeletedEntity(Model);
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
        return await DeleteModel(Service, Model.NoteTaskId);
    }

    #endregion 
}
