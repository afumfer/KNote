using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KntIcons;
using KNote.Model;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

/// <summary>
/// Note types tab content of the repository administration screen: a ListView of the repository's
/// note types plus add/delete/edit buttons ([+]/[-]/[...]), the same shape as the Alarms/Tasks tabs
/// in NoteEditorForm. Always used embedded (PanelView()) inside RepositoryEditorForm's TabPage, never
/// shown as a standalone window.
/// </summary>
public partial class NoteTypesManageForm : KntForm, IViewManageList<NoteTypeDto>
{
    #region Private fields

    private readonly NoteTypesManageCtrl _ctrl;

    // Primary/growing column for ListViewColumnResizer - "Description" is the entity's descriptive,
    // most variable-length column; "Name" stays at its designer width.
    private const int PrimaryColumnIndex = 1;

    private ListViewColumnSorter _sorter;

    private readonly SystemItemsSection _systemTypes;

    #endregion

    #region Constructor

    public NoteTypesManageForm(NoteTypesManageCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();

        buttonAdd.SetKntIcon(KntIcon.Add);
        buttonDelete.SetKntIcon(KntIcon.Remove);
        buttonEdit.SetKntIcon(KntIcon.Edit);

        _ctrl = ctrl;

        // This form's Load event never fires: it's never Show()n/ShowDialog()d, only embedded via
        // PanelView() into RepositoryEditorForm's TabPage (panelForm gets reparented out of this
        // Form entirely). Personalizing the ListView here instead - a plain property setter, safe
        // before the control's window handle exists - is what actually makes it apply.
        ListViewStyle.ApplyStandard(listViewNoteTypes);
        _sorter = ListViewSortHelper.Attach(listViewNoteTypes);

        _systemTypes = new SystemItemsSection(SystemTypes.ShowNoteTypes, primaryColumn: 1, async name => await _ctrl.AddSystemTypeAsync(name),
            (WinTexts.AttributeEditor_Name, 170), (WinTexts.NoteAttributeEditorForm_LabelDescription, 200), (SystemTypes.InRepositoryColumn, 110));
        _systemTypes.AttachUnder(listViewNoteTypes);
    }

    #endregion

    #region IViewManageList implementation

    public Control PanelView()
    {
        return panelForm;
    }

    public override void RefreshView()
    {
        listViewNoteTypes.Clear();

        listViewNoteTypes.Columns.Add(WinTexts.AttributeEditor_Name, LogicalToDeviceUnits(200), HorizontalAlignment.Left);
        listViewNoteTypes.Columns.Add(WinTexts.NoteAttributeEditorForm_LabelDescription, -2, HorizontalAlignment.Left);

        if (_ctrl.ListEntities != null)
        {
            foreach (var item in _ctrl.ListEntities)
                listViewNoteTypes.Items.Add(NoteTypeDtoToListViewItem(item));
        }

        ListViewSortHelper.ApplyInitialOrder(listViewNoteTypes, _sorter);

        // Reparenting into RepositoryEditorForm's TabPage doesn't reliably raise Resize the first
        // time the panel becomes visible, so size the primary column explicitly right after populating.
        ListViewColumnResizer.Resize(listViewNoteTypes, PrimaryColumnIndex);

        _systemTypes.SetItems(_ctrl.SystemTypeRows.Select(t => (t.Name, t.CanAdd, new[] { t.Name, t.Description, t.InRepository ? WinTexts.NoteTypesManage_Yes : WinTexts.NoteTypesManage_No })));
    }

    public void AddItem(NoteTypeDto item)
    {
        listViewNoteTypes.Items.Add(NoteTypeDtoToListViewItem(item));
        ListViewSelectionHelper.SelectByKey(listViewNoteTypes, item.NoteTypeId.ToString(), _sorter);
    }

    public void UpdateItem(NoteTypeDto item)
    {
        var listItem = listViewNoteTypes.Items[item.NoteTypeId.ToString()];
        if (listItem == null)
            return;

        listItem.Text = item.Name;
        listItem.SubItems[1].Text = SystemTypes.ListDescription(item.Name, item.Description);

        ListViewSelectionHelper.SelectByKey(listViewNoteTypes, item.NoteTypeId.ToString(), _sorter);
    }

    public void RemoveItem(NoteTypeDto item)
    {
        listViewNoteTypes.Items[item.NoteTypeId.ToString()]?.Remove();
        ListViewSelectionHelper.SelectFirst(listViewNoteTypes, _sorter);
    }

    #endregion

    #region Form event handlers

    private async void buttonAdd_Click(object sender, EventArgs e)
    {
        await _ctrl.AddItemAsync();
    }

    private async void buttonDelete_Click(object sender, EventArgs e)
    {
        var item = SelectedItem();
        if (item == null)
        {
            KntMessageBox.Show(WinTexts.NoteTypesManage_ThereIsNoNoteTypeSelected, KntConst.AppName);
            return;
        }
        await _ctrl.DeleteItemAsync(item);
    }

    private async void buttonEdit_Click(object sender, EventArgs e)
    {
        await EditSelected();
    }

    private async void listViewNoteTypes_DoubleClick(object sender, EventArgs e)
    {
        await EditSelected();
    }

    private void listViewNoteTypes_Resize(object sender, EventArgs e)
    {
        ListViewColumnResizer.Resize(listViewNoteTypes, PrimaryColumnIndex);
    }

    #endregion

    #region Private methods

    private async Task EditSelected()
    {
        var item = SelectedItem();
        if (item == null)
        {
            KntMessageBox.Show(WinTexts.NoteTypesManage_ThereIsNoNoteTypeSelected, KntConst.AppName);
            return;
        }
        await _ctrl.EditItemAsync(item);
    }

    private NoteTypeDto SelectedItem()
    {
        if (listViewNoteTypes.SelectedItems.Count == 0)
            return null;

        var id = Guid.Parse(listViewNoteTypes.SelectedItems[0].Name);
        return _ctrl.ListEntities?.FirstOrDefault(_ => _.NoteTypeId == id);
    }

    private ListViewItem NoteTypeDtoToListViewItem(NoteTypeDto type)
    {
        var item = new ListViewItem(type.Name) { Name = type.NoteTypeId.ToString() };
        item.SubItems.Add(SystemTypes.ListDescription(type.Name, type.Description));
        return item;
    }

    #endregion
}
