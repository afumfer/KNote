using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KntIcons;
using KNote.Model;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

/// <summary>
/// Attributes tab content of the repository administration screen: a ListView of the repository's
/// custom attributes (across all note types) plus add/delete/edit buttons ([+]/[-]/[...]), the same
/// shape as NoteTypesManageForm. Always used embedded (PanelView()) inside RepositoryEditorForm's
/// TabPage, never shown as a standalone window - so, like NoteTypesManageForm, ListView setup
/// happens in the constructor, not Load (which never fires for a form that's never Show()n).
/// </summary>
public partial class KAttributesManageForm : KntForm, IViewManageList<KAttributeInfoDto>
{
    #region Private fields

    private readonly KAttributesManageCtrl _ctrl;

    // Primary/growing column for ListViewColumnResizer - "Name" is the attribute's own identifying
    // column (the example the functional request itself calls out); the others stay at their
    // designer width. Columns are Note type(0), Order(1), Name(2), Data type(3), Required(4).
    private const int PrimaryColumnIndex = 2;

    private ListViewColumnSorter _sorter;

    private readonly SystemItemsSection _systemAttributes;

    #endregion

    #region Constructor

    public KAttributesManageForm(KAttributesManageCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();

        buttonAdd.SetKntIcon(KntIcon.Add);
        buttonDelete.SetKntIcon(KntIcon.Remove);
        buttonEdit.SetKntIcon(KntIcon.Edit);

        _ctrl = ctrl;

        ListViewStyle.ApplyStandard(listViewAttributes);

        // "Order" (column 2) sorts correctly with no custom comparer - ListViewColumnSorter's default
        // already compares numeric-looking columns numerically, not as text.
        _sorter = ListViewSortHelper.Attach(listViewAttributes);

        _systemAttributes = new SystemItemsSection(SystemTypes.ShowAttributes, PrimaryColumnIndex, add: null,
            (WinTexts.KAttributesManage_NoteType, 150), (WinTexts.AttributeEditor_Order, 50), (WinTexts.AttributeEditor_Name, 150), (WinTexts.KAttributesManage_DataType, 100), (WinTexts.KAttributesManage_Required, 70));
        _systemAttributes.AttachUnder(listViewAttributes);
    }

    #endregion

    #region IViewManageList implementation

    public Control PanelView()
    {
        return panelForm;
    }

    public override void RefreshView()
    {
        RebuildList();

        _systemAttributes.SetItems(_ctrl.SystemAttributes.OrderBy(a => a.NoteTypeDto?.Name).ThenBy(a => a.Order)
            .Select(a => (a.KAttributeId.ToString(), false, AttributeTexts(a))));
    }

    public void AddItem(KAttributeInfoDto item)
    {
        // Rebuild (not a targeted Items.Add) so the new row lands in the right sorted position -
        // see RebuildList's use of ListViewSortHelper.ApplyInitialOrder.
        RebuildList();
        ListViewSelectionHelper.SelectByKey(listViewAttributes, item.KAttributeId.ToString(), _sorter);
    }

    public void UpdateItem(KAttributeInfoDto item)
    {
        // Rebuild rather than patching the row in place: editing Order or Note type can move this
        // item to a different position in the sorted list, not just change its own text.
        RebuildList();
        ListViewSelectionHelper.SelectByKey(listViewAttributes, item.KAttributeId.ToString(), _sorter);
    }

    public void RemoveItem(KAttributeInfoDto item)
    {
        RebuildList();
        ListViewSelectionHelper.SelectFirst(listViewAttributes, _sorter);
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
            KntMessageBox.Show(WinTexts.KAttributesManage_ThereIsNoAttributeSelected, KntConst.AppName);
            return;
        }
        await _ctrl.DeleteItemAsync(item);
    }

    private async void buttonEdit_Click(object sender, EventArgs e)
    {
        await EditSelected();
    }

    private async void listViewAttributes_DoubleClick(object sender, EventArgs e)
    {
        await EditSelected();
    }

    private void listViewAttributes_Resize(object sender, EventArgs e)
    {
        ListViewColumnResizer.Resize(listViewAttributes, PrimaryColumnIndex);
    }

    #endregion

    #region Private methods

    private async Task EditSelected()
    {
        var item = SelectedItem();
        if (item == null)
        {
            KntMessageBox.Show(WinTexts.KAttributesManage_ThereIsNoAttributeSelected, KntConst.AppName);
            return;
        }
        await _ctrl.EditItemAsync(item);
    }

    private KAttributeInfoDto SelectedItem()
    {
        if (listViewAttributes.SelectedItems.Count == 0)
            return null;

        var id = Guid.Parse(listViewAttributes.SelectedItems[0].Name);
        return _ctrl.ListEntities?.FirstOrDefault(_ => _.KAttributeId == id);
    }

    private void RebuildList()
    {
        listViewAttributes.Clear();

        // Only the primary column (see PrimaryColumnIndex) is ever resized dynamically - every other
        // column needs a real, fixed pixel width here: a "-2" (native auto-size) width on a column
        // nothing else manages is what used to leave "Required" collapsed and the other columns
        // shrunk, with empty space left over on the right.
        listViewAttributes.Columns.Add(WinTexts.KAttributesManage_NoteType, LogicalToDeviceUnits(150), HorizontalAlignment.Left);
        listViewAttributes.Columns.Add(WinTexts.AttributeEditor_Order, LogicalToDeviceUnits(50), HorizontalAlignment.Left);
        listViewAttributes.Columns.Add(WinTexts.AttributeEditor_Name, LogicalToDeviceUnits(150), HorizontalAlignment.Left);
        listViewAttributes.Columns.Add(WinTexts.KAttributesManage_DataType, LogicalToDeviceUnits(100), HorizontalAlignment.Left);
        listViewAttributes.Columns.Add(WinTexts.KAttributesManage_Required, LogicalToDeviceUnits(70), HorizontalAlignment.Left);

        if (_ctrl.ListEntities != null)
        {
            foreach (var item in _ctrl.ListEntities)
                listViewAttributes.Items.Add(AttributeToListViewItem(item));
        }

        // ApplyInitialOrder gives every ListView+CRUD screen the same default (ascending by column 0,
        // then 1, then 2, ...) - here Note type, then Order, then Name, matching the column order.
        ListViewSortHelper.ApplyInitialOrder(listViewAttributes, _sorter);

        // Reparenting into RepositoryEditorForm's TabPage doesn't reliably raise Resize the first
        // time the panel becomes visible, so size the primary column explicitly right after populating.
        ListViewColumnResizer.Resize(listViewAttributes, PrimaryColumnIndex);
    }

    private ListViewItem AttributeToListViewItem(KAttributeInfoDto item)
    {
        return new ListViewItem(AttributeTexts(item)) { Name = item.KAttributeId.ToString() };
    }

    private static string[] AttributeTexts(KAttributeInfoDto item) =>
        [item.NoteTypeDto?.Name ?? "", item.Order.ToString(), item.Name, KntConst.KAttributes[item.KAttributeDataType], item.RequiredValueYesNo];

    #endregion
}
