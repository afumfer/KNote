using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

public class NotesFilterParamCtrl : CtrlViewEmbeddableBase<IViewEmbeddable>
{
    #region Properties

    private List<ServiceRef> _servicesRef;
    public List<ServiceRef> ServicesRef
    {
        get
        {
            if (_servicesRef == null)
                _servicesRef = Store.GetAllServiceRef();
            return _servicesRef;
        }
        set
        {
            _servicesRef = value;
        }
    }

    public List<NoteTypeDto> NoteTypes { get; private set; } = new();

    public List<KAttributeInfoDto> KAttributes { get; private set; } = new();

    #endregion

    #region Constructor

    public NotesFilterParamCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.NotesFilterParam_NotesFilterParam;
    }

    #endregion

    #region ControllerEditorBase implementation

    protected override IViewEmbeddable CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<NotesFilterParamCtrl, IViewEmbeddable>(this);
    }

    #endregion

    #region Controller events

    public event EventHandler<ControllerEventArgs<SelectedNotesInServiceRef>> FilterApplied;

    protected virtual void OnFilterApplied(SelectedNotesInServiceRef filter)
    {
        FilterApplied?.Invoke(this, new ControllerEventArgs<SelectedNotesInServiceRef>(filter));
    }

    public void NotifyFilterApplied(SelectedNotesInServiceRef filter)
    {
        OnFilterApplied(filter);
    }

    #endregion

    #region Controller extra methods

    public async Task LoadNoteTypes(IKntService service)
    {
        if (service == null)
        {
            NoteTypes = new List<NoteTypeDto>();
            return;
        }

        var response = await service.NoteTypes.GetAllAsync();
        NoteTypes = response.IsValid ? SystemTypes.PeopleFirst(response.Entity) : new List<NoteTypeDto>();
    }

    private IKntService _attributesService;

    public async Task LoadKAttributes(IKntService service)
    {
        _attributesService = service;
        if (service == null)
        {
            KAttributes = new List<KAttributeInfoDto>();
            return;
        }

        var response = await service.KAttributes.GetAllAsync();
        KAttributes = response.IsValid ? response.Entity : new List<KAttributeInfoDto>();
    }

    // The values of a list attribute (Tabulated Value or Tags Value), offered when filtering by it.
    public async Task<List<string>> GetListValuesAsync(KAttributeInfoDto attribute)
    {
        if (_attributesService == null || attribute == null)
            return new List<string>();
        var response = await _attributesService.KAttributes.GetKAttributeTabulatedValuesAsync(attribute.KAttributeId);
        return response.IsValid ? response.Entity.OrderBy(v => v.Order).Select(v => v.Value).ToList() : new List<string>();
    }

    #endregion

    #region Saved filters (IKntSavedFilterService)

    private IKntService _savedFiltersService;

    // The user's filters in the repository chosen, and the one chosen in the panel (null: none).
    public List<SavedNotesFilterDto> SavedFilters { get; private set; } = new();

    public SavedNotesFilterDto SavedFilter { get; private set; }

    // The filters of a repository (the other app may have changed them). The one chosen stays chosen if it is still there.
    public async Task LoadSavedFiltersAsync(IKntService service)
    {
        if (_savedFiltersService != service)
        {
            SavedFilters = new();
            SavedFilter = null;
        }
        _savedFiltersService = service;
        if (service == null)
            return;

        // Without them the panel filters as always: no window in the way.
        Result<List<SavedNotesFilterDto>> response;
        try
        {
            response = await service.SavedFilters.GetAllAsync();
        }
        catch (Exception ex)
        {
            Store.Logger?.LogWarning(ex, "The saved filters of {repository} could not be read.", service.RepositoryRef?.Name);
            return;
        }
        if (_savedFiltersService != service)
            return; // another repository chosen meanwhile

        SavedFilters = response.Entity ?? new();
        SavedFilter = SavedFilters.FirstOrDefault(f => f.NoteId == SavedFilter?.NoteId);
    }

    public void ChooseSavedFilter(SavedNotesFilterDto filter) => SavedFilter = filter;

    // Before asking for a name: whoever can't save is told now.
    public async Task<bool> CanSaveFiltersAsync()
    {
        var service = _savedFiltersService;
        if (service == null)
            return false;
        if (!service.EnforceAuthorization || await service.GetCurrentUserRoleAsync() >= EnumRoles.Staff)
            return true;
        Store.NotifyAccessDenied(
            string.Format(WinTexts.NotesFilterParam_SavingFiltersRequiresTheRoleIn, KntConst.Roles[EnumRoles.Staff], service.RepositoryRef?.Name));
        return false;
    }

    // What is wrong with a name, for the window that asks for it; null if nothing.
    public string NewFilterNameError(string name) => SavedNotesFilterRules.NameError(name, SavedFilters, Guid.Empty);

    public string RenameFilterNameError(string name) => SavedNotesFilterRules.NameError(name, SavedFilters, SavedFilter?.NoteId ?? Guid.Empty);

    public Task<bool> SaveAsNewFilterAsync(string name, NotesFilterDto criteria) =>
        SaveFilterAsync(new SavedNotesFilterDto { Name = name, Filter = SavedNotesFilterRules.Criteria(criteria) });

    public Task<bool> SaveFilterAsync(NotesFilterDto criteria) => SavedFilter == null
        ? Task.FromResult(false)
        : SaveFilterAsync(new SavedNotesFilterDto { NoteId = SavedFilter.NoteId, Name = SavedFilter.Name, Filter = SavedNotesFilterRules.Criteria(criteria) });

    // Only its name: the changes of the panel are still not saved.
    public Task<bool> RenameFilterAsync(string name) => SavedFilter == null
        ? Task.FromResult(false)
        : SaveFilterAsync(new SavedNotesFilterDto { NoteId = SavedFilter.NoteId, Name = name });

    public async Task<bool> DeleteFilterAsync()
    {
        if (SavedFilter == null)
            return false;
        var response = await _savedFiltersService.SavedFilters.DeleteAsync(SavedFilter.NoteId);
        if (!response.IsValid)
        {
            ShowResultError(response);
            return false;
        }
        SavedFilter = null;
        await LoadSavedFiltersAsync(_savedFiltersService);
        return true;
    }

    // Saved, it is the one chosen.
    private async Task<bool> SaveFilterAsync(SavedNotesFilterDto filter)
    {
        if (_savedFiltersService == null)
            return false;
        var service = _savedFiltersService;
        var response = await service.SavedFilters.SaveAsync(filter);
        if (!response.IsValid)
            ShowResultError(response);
        else if (_savedFiltersService == service)
            SavedFilter = response.Entity;
        // Also after an error: it may no longer exist.
        if (_savedFiltersService == service)
            await LoadSavedFiltersAsync(service);
        return response.IsValid;
    }

    #endregion
}
