using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

/// <summary>
/// Note types tab of the repository administration screen (RepositoryEditorCtrl): lists the note
/// types of the repository being managed and delegates add/edit to the NoteTypeEditorCtrl popup.
/// </summary>
public class NoteTypesManageCtrl : CtrlManageListBase<IViewManageList<NoteTypeDto>, NoteTypeDto>
{
    #region Properties

    /// <summary>The types of the system, apart: ListEntities only has the ones of the people.</summary>
    public List<SystemTypeRow> SystemTypeRows { get; private set; } = new();

    #endregion

    #region Constructor

    public NoteTypesManageCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.NoteTypesManage_NoteTypesManagement;
    }

    #endregion

    #region CtrlManageListBase implementation

    protected override IViewManageList<NoteTypeDto> CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<NoteTypesManageCtrl, IViewManageList<NoteTypeDto>>(this);
    }

    public override async Task<bool> LoadEntitiesAsync(IKntService service, bool refreshView = true)
    {
        try
        {
            Service = service;

            var response = await Service.NoteTypes.GetAllAsync();

            if (response.IsValid)
            {
                ListEntities = SystemTypes.OfPeople(response.Entity);
                SystemTypeRows = SystemTypes.Rows(response.Entity);

                if (refreshView)
                    View.RefreshView();

                return true;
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
    }

    public override async Task<bool> AddItemAsync()
    {
        var editorCtrl = new NoteTypeEditorCtrl(Store);
        await editorCtrl.NewModel(Service);

        var res = editorCtrl.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            ListEntities.Add(editorCtrl.Model);
            View.AddItem(editorCtrl.Model);
            OnListChanged();
            return true;
        }
        return false;
    }

    public override async Task<bool> EditItemAsync(NoteTypeDto item)
    {
        var editorCtrl = new NoteTypeEditorCtrl(Store);
        // refreshView must stay true here: unlike embedded-only forms, this popup is shown via
        // RunModal() right after, and there is no Form_Load wiring to populate it later - without
        // this, the dialog opens with the fields blank even though Model has the loaded entity.
        await editorCtrl.LoadModelById(Service, item.NoteTypeId, true);

        var res = editorCtrl.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            var index = ListEntities.FindIndex(_ => _.NoteTypeId == item.NoteTypeId);
            if (index >= 0)
                ListEntities[index] = editorCtrl.Model;

            View.UpdateItem(editorCtrl.Model);
            OnListChanged();
            return true;
        }
        return false;
    }

    public override async Task<bool> DeleteItemAsync(NoteTypeDto item)
    {
        var editorCtrl = new NoteTypeEditorCtrl(Store);
        var deleted = await editorCtrl.DeleteModel(Service, item.NoteTypeId);

        if (deleted)
        {
            ListEntities.RemoveAll(_ => _.NoteTypeId == item.NoteTypeId);
            View.RemoveItem(item);
            OnListChanged();
        }
        return deleted;
    }

    /// <summary>Adds to the repository a type of the system people use in their own notes (@Template, @IncludeCode...).</summary>
    public async Task<bool> AddSystemTypeAsync(string name)
    {
        try
        {
            var response = await Service.NoteTypes.AddSystemTypeAsync(name);
            if (!response.IsValid)
            {
                ShowResultError(response);
                return false;
            }
        }
        catch (Exception ex)
        {
            View.ShowInfo(RootExceptionMessage(ex));
            return false;
        }

        var loaded = await LoadEntitiesAsync(Service);
        OnListChanged();
        return loaded;
    }

    #endregion
}
