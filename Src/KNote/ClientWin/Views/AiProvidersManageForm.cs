using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KntIcons;
using KNote.Model;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

/// <summary>
/// KNoteAIAssistant plan (Phase 4): standalone "Manage AI providers" window, opened directly from
/// the Tools menu (not embedded in a tab, unlike NoteTypesManageForm/UsersManageForm which live
/// inside RepositoryEditorForm). ConfigureWindowMode()/ConfigureEmbededMode() are still
/// implemented (the IViewEmbeddable contract), but only window mode is actually exercised today.
/// </summary>
public partial class AiProvidersManageForm : KntForm, IViewManageList<AiProviderRef>
{
    #region Private fields

    private readonly AiProvidersManageCtrl _ctrl;

    // Primary/growing column for ListViewColumnResizer - "Model" is the most variable-length column
    // (model ids can be long); "Alias"/"Provider" stay at their designer width.
    private const int PrimaryColumnIndex = 3;

    private ListViewColumnSorter _sorter;

    #endregion

    #region Constructor

    public AiProvidersManageForm(AiProvidersManageCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();

        buttonAdd.SetKntIcon(KntIcon.Add);
        buttonDelete.SetKntIcon(KntIcon.Remove);
        buttonEdit.SetKntIcon(KntIcon.Edit);

        _ctrl = ctrl;

        ListViewStyle.ApplyStandard(listViewProviders);
        _sorter = ListViewSortHelper.Attach(listViewProviders);
    }

    #endregion

    #region IViewManageList implementation

    public Control PanelView()
    {
        return panelForm;
    }

    public override void ConfigureWindowMode()
    {
        StartPosition = FormStartPosition.CenterParent;
    }

    public override void RefreshView()
    {
        listViewProviders.Clear();

        listViewProviders.Columns.Add(WinTexts.AiProvidersManage_Alias, LogicalToDeviceUnits(160), HorizontalAlignment.Left);
        listViewProviders.Columns.Add(WinTexts.AiProvidersManage_Kind, LogicalToDeviceUnits(90), HorizontalAlignment.Left);
        listViewProviders.Columns.Add(WinTexts.AiProvidersManage_Provider, LogicalToDeviceUnits(100), HorizontalAlignment.Left);
        listViewProviders.Columns.Add(WinTexts.LongDocumentSummaryForm_LabelModel, -2, HorizontalAlignment.Left);

        if (_ctrl.ListEntities != null)
        {
            foreach (var item in _ctrl.ListEntities)
                listViewProviders.Items.Add(AiProviderRefToListViewItem(item));
        }

        ListViewSortHelper.ApplyInitialOrder(listViewProviders, _sorter);

        // Reparenting into RepositoryEditorForm's TabPage doesn't reliably raise Resize the first
        // time the panel becomes visible, so size the primary column explicitly right after populating.
        ListViewColumnResizer.Resize(listViewProviders, PrimaryColumnIndex);
    }

    // The list is small and Alias (the ListViewItem key) can change on edit, so every mutation
    // just rebuilds the whole view instead of patching a single row in place.
    public void AddItem(AiProviderRef item)
    {
        RefreshView();
        ListViewSelectionHelper.SelectByKey(listViewProviders, item.Alias, _sorter);
    }

    public void UpdateItem(AiProviderRef item)
    {
        RefreshView();
        ListViewSelectionHelper.SelectByKey(listViewProviders, item.Alias, _sorter);
    }

    public void RemoveItem(AiProviderRef item)
    {
        RefreshView();
        ListViewSelectionHelper.SelectFirst(listViewProviders, _sorter);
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
            KntMessageBox.Show(WinTexts.AiProvidersManage_ThereIsNoAIProviderSelected, KntConst.AppName);
            return;
        }
        await _ctrl.DeleteItemAsync(item);
    }

    private async void buttonEdit_Click(object sender, EventArgs e)
    {
        await EditSelected();
    }

    private async void listViewProviders_DoubleClick(object sender, EventArgs e)
    {
        await EditSelected();
    }

    private void listViewProviders_Resize(object sender, EventArgs e)
    {
        ListViewColumnResizer.Resize(listViewProviders, PrimaryColumnIndex);
    }

    #endregion

    #region Private methods

    private async Task EditSelected()
    {
        var item = SelectedItem();
        if (item == null)
        {
            KntMessageBox.Show(WinTexts.AiProvidersManage_ThereIsNoAIProviderSelected, KntConst.AppName);
            return;
        }
        await _ctrl.EditItemAsync(item);
    }

    private AiProviderRef SelectedItem()
    {
        if (listViewProviders.SelectedItems.Count == 0)
            return null;

        var alias = listViewProviders.SelectedItems[0].Name;
        return _ctrl.ListEntities?.FirstOrDefault(_ => _.Alias == alias);
    }

    private ListViewItem AiProviderRefToListViewItem(AiProviderRef providerRef)
    {
        var item = new ListViewItem(providerRef.Alias) { Name = providerRef.Alias };
        item.SubItems.Add(providerRef.IsEmbeddings ? WinTexts.AiProvidersManage_Embeddings : WinTexts.AiProvidersManage_Chat);
        item.SubItems.Add(providerRef.IsPaid ? string.Format(WinTexts.AiProvidersManage_Paid, providerRef.Provider) : providerRef.Provider);
        item.SubItems.Add(providerRef.Model);
        return item;
    }

    #endregion
}
