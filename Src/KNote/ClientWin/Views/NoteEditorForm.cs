using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Utils;
using KntWebView;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Reports;
using KntScript;
using KntIcons;
using System;
using System.Data;
using System.Diagnostics;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

public partial class NoteEditorForm : KntForm, IViewNoteEditorEmbeddable<NoteExtendedDto>
{
    #region Private fields

    private readonly NoteEditorCtrl _ctrl;

    private FolderInfoDto _changedFolder = null;
    private ResourceDto _selectedResource;

    private string _textSearch = "";
    private int _indexTextSearch = 0;

    // Primary/growing column per sub-list, for ListViewColumnResizer.
    private const int AttributesPrimaryColumnIndex = 2;  // Value (columns: Order[hidden], Name, Value)
    private const int ResourcesPrimaryColumnIndex = 1;   // Name (columns: Order, Name, File type)
    private const int TasksPrimaryColumnIndex = 1;       // Topic/Tags (columns: Priority, Topic/Tags, ...)
    private const int AlarmsPrimaryColumnIndex = 6;      // Comment
    private const int TraceNotePrimaryColumnIndex = 1;   // Topic

    private ListViewColumnSorter _resourcesSorter;
    private ListViewColumnSorter _tasksSorter;
    private ListViewColumnSorter _alarmsSorter;
    private ListViewColumnSorter _traceNoteFromSorter;
    private ListViewColumnSorter _traceNoteToSorter;

    // KNote Atlas, stage 3b: the group «Suggested by KNote», under the relations of the Trace notes tab
    // (CreateSuggestedRelationsSection), read each time the tab is shown; the last request wins (_suggestedVersion).
    private const int SuggestedPrimaryColumnIndex = 3;   // Topic (columns: Kind, Direction, Number, Topic)
    private SplitContainer splitContainerTraceSuggested;
    private TableLayoutPanel panelSuggestedHeader;
    private ListView listViewSuggested;
    private Label labelSuggestedStatus;
    // A thin moving bar under the header while they are read (as the Web).
    private ProgressBar progressSuggested;
    private Button buttonFoldSuggested;
    private Button buttonConfirmSuggestion;
    private Button buttonDismissSuggestion;
    private ToolTip _suggestedToolTip;
    private List<SuggestedRelationDto> _suggested = new();
    private int _suggestedVersion;
    private bool _suggestedLoading;
    private int _suggestedUnfoldedDistance;
    private Button buttonTraceGraph;

    // The history of the note (H.3), its own tab (CreateHistoryTab), read each time it is shown and after a save while it is;
    // 100 rows at a time (H20), the last request wins (_historyVersion).
    private const int HistoryPrimaryColumnIndex = 3;   // Change (columns: When, Who, From, Change, State)
    private TabPage tabHistory;
    private ListView listViewHistory;
    private Label labelHistoryStatus;
    private Button buttonSeeVersion;
    private Button buttonCompareVersion;
    private Button buttonRestoreVersion;
    private Button buttonMoreHistory;
    private List<KLogDto> _historyRows = new();
    // The rows whose version can be restored (H23), of every page read.
    private readonly HashSet<Guid> _historyRestorable = new();
    // The state of each row read that has one (HistoryRowStates.ForNoteHistory, given by the Service): its column «State», its tone
    // and the legend under the list.
    private readonly Dictionary<Guid, EnumHistoryRowState> _historyStates = new();
    private HistoryStatesLegend _historyLegend;
    private int _historyTotal;
    private int _historyVersion;

    // The relations are read (awaited) before they are shown; with two refreshes at once, both cleared the lists before
    // either filled them and every relation was shown twice. The last refresh wins (ModelToControlsTraceNotes).
    private int _traceNotesVersion;

    #endregion

    #region Constructor

    public NoteEditorForm(NoteEditorCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();
        TextsLayout.Fit(panelHeaderData);
        TextsLayout.Fit(tabAttributes);
        TextsLayout.Fit(tabCode);
        KntEditView.UseMonospaceFont(textScriptCode);

        _ctrl = ctrl;

        // Must happen here, not in PersonalizeControls() (which only runs on this Form's Load event):
        // CtrlEditorBase.OnInitialized() calls View.RefreshView() - and hence ModelToControls(), which
        // reads _resourcesSorter/_tasksSorter/etc. via ListViewSortHelper.ApplyInitialOrder - BEFORE
        // CtrlViewBase.Run() gets to View.ShowView(), which is what triggers Load. Attaching here
        // instead guarantees these fields are never null by the time the first RefreshView() runs, the
        // same reasoning that already has the "manage list" Forms (UsersManageForm, ...) do their
        // PersonalizeListView/Attach in the constructor instead of on Load.
        ListViewStyle.ApplyStandard(listViewAttributes);
        ListViewStyle.ApplyStandard(listViewResources);
        ListViewStyle.ApplyStandard(listViewTasks);
        ListViewStyle.ApplyStandard(listViewAlarms);
        ListViewStyle.ApplyStandard(listViewTraceNoteFrom);
        ListViewStyle.ApplyStandard(listViewTraceNoteTo);

        // listViewAttributes has no interactive click-to-sort: it's always shown sorted by its
        // (hidden) Order column - see ModelToControlsAttributes - not by whatever column the user
        // last clicked, so it never gets a ListViewColumnSorter/ColumnClick wiring like the others.
        _resourcesSorter = ListViewSortHelper.Attach(listViewResources);
        _tasksSorter = ListViewSortHelper.Attach(listViewTasks);
        _alarmsSorter = ListViewSortHelper.Attach(listViewAlarms);
        _traceNoteFromSorter = ListViewSortHelper.Attach(listViewTraceNoteFrom);
        _traceNoteToSorter = ListViewSortHelper.Attach(listViewTraceNoteTo);

        CreateSuggestedRelationsSection();
        CreateGraphButton();
        CreateHistoryTab();
        tabNoteData.SelectedIndexChanged += async (s, e) =>
        {
            if (tabNoteData.SelectedTab == tabHistory)
                await RefreshHistoryAsync();
            if (tabNoteData.SelectedTab == tabTraceNotes)
                await RefreshSuggestedRelationsAsync();
        };

        foreach (var scriptType in Store.ScriptTypes)
            comboScriptType.Items.Add(scriptType.Text);

        // The views of the note show HTML written by users (made safe by Service.Notes.UtilMarkdownToHtml), which
        // doesn't need scripts: none runs there, only the ones that draw its Mermaid diagrams (see KntDiagrams).
        kntEditView.ContentScriptsEnabled = false;
        kntEditViewTask.ContentScriptsEnabled = false;
        webViewResource.ContentScriptsEnabled = false;
        kntEditView.RenderDiagrams = true;
        kntEditViewTask.RenderDiagrams = true;

        // The citations of notes (#123). Not in the HTML editor: the link would end up saved in the note.
        kntEditView.LinkHandler = OpenCitedNote;
        kntEditViewTask.LinkHandler = OpenCitedNote;

        // TODO: options for new versión
        buttonCheck.Visible = false;
        toolStripS3.Visible = false;

        // Anchor=Right is not reliable here: its reference gap gets captured at a point
        // in the layout lifecycle that ends up inconsistent with the DPI-driven
        // SplitterDistance recalculation in FixSplitterDistances(). Reposition explicitly
        // instead, driven by the header panel's own Resize (fires on load, DPI change and
        // splitter drag alike), so it always reflects the panel's real runtime width.
        panelResourcesLeftHeader.Resize += (s, e) => LayoutResourcesHeader();
        panelTasksHeader.Resize += (s, e) => AlignButtonsRight(panelTasksHeader, 4, 1,
            buttonTaskAdd, buttonTaskDelete, buttonTaskEdit);
        panelTraceFromHeader.Resize += (s, e) => AlignTraceFromHeader();
        panelTraceToHeader.Resize += (s, e) => AlignButtonsRight(panelTraceToHeader, 3, 3,
            buttonTraceToAdd, buttonTraceToRemove, buttonTraceToEdit);

        // Same for the expand/collapse arrow (an AutoSize label): with Anchor=Right it ended up over the
        // "Html editor" button at run time. It follows that button instead, which keeps its anchor.
        labelExpandContent.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        buttonViewHtml.LocationChanged += (s, e) => PlaceExpandContentLabel();
        buttonViewHtml.SizeChanged += (s, e) => PlaceExpandContentLabel();
        PlaceExpandContentLabel();

        // Drag & drop a file onto the form or the markdown editor uploads it as a resource, the
        // same way the "upload"/"paste from clipboard" toolbar buttons already do. WinForms
        // drag&drop does not bubble to parent controls, so each real drop surface needs its own
        // AllowDrop + handlers. kntEditView's HtmlContentControl (MSHTML) and WebViewControl
        // (WebView2) are intentionally left out: both manage OS drag&drop natively on their own
        // embedded surface, and we want that native behavior (e.g. WebView2's own drop handling)
        // instead of intercepting it here.
        foreach (Control dropTarget in new Control[] { this, kntEditView, kntEditView.MarkdownContentControl })
        {
            dropTarget.AllowDrop = true;
            dropTarget.DragEnter += Content_DragEnter;
            dropTarget.DragDrop += Content_DragDrop;
        }

        SetIcons();

        buttonFolderSearch.AlignToTextBox(textFolderNumber);
        buttonDeleteType.AlignToTextBox(textNoteType);
        buttonNoteType.AlignToTextBox(textNoteType);
    }

    private void SetIcons()
    {
        buttonSave.SetKntIcon(KntIcon.Save);
        buttonDelete.SetKntIcon(KntIcon.Delete);
        buttonUndo.SetKntIcon(KntIcon.Undo);
        buttonPostIt.SetKntIcon(KntIcon.PostIt);
        buttonCheck.SetKntIcon(KntIcon.Check);
        buttonPrint.SetKntIcon(KntIcon.Print);
        buttonTools.SetKntIcon(KntIcon.Tools);
        buttonExecuteKntScript.SetKntIcon(KntIcon.Run);

        toolDescriptionHtml.SetKntIcon(KntIcon.Html);
        toolDescriptionMarkdown.SetKntIcon(KntIcon.Markdown);
        toolDescriptionUploadResource.SetKntIcon(KntIcon.UploadResource);
        toolDescriptionUploadResourceFromClipboard.SetKntIcon(KntIcon.PasteFromClipboard);

        // Content view/edit mode switches: same icons as the matching description toolbar menus.
        buttonEditMarkdown.SetKntIcon(KntIcon.Markdown);
        buttonNavigate.SetKntIcon(KntIcon.Navigate);
        buttonViewHtml.SetKntIcon(KntIcon.Html);
        TextsLayout.FitButtons(buttonViewHtml, buttonDescribePhotos);

        // Add / remove / edit buttons of the tabs' lists.
        buttonAttributeEdit.SetKntIcon(KntIcon.Edit);
        foreach (var (add, remove, edit) in new[] {
            (buttonResourceAdd, buttonResourceDelete, buttonResourceEdit),
            (buttonTaskAdd, buttonTaskDelete, buttonTaskEdit),
            (buttonAddAlarm, buttonDeleteAlarm, buttonEditAlarm),
            (buttonTraceFromAdd, buttonTraceFromRemove, buttonTraceFromEdit),
            (buttonTraceToAdd, buttonTraceToRemove, buttonTraceToEdit) })
        {
            add.SetKntIcon(KntIcon.Add);
            remove.SetKntIcon(KntIcon.Remove);
            edit.SetKntIcon(KntIcon.Edit);
        }

        // Same order as the tabs' ImageIndex (Designer): basic data, attributes, resources, activities,
        // alarms, code, trace notes; then history (CreateHistoryTab).
        imageListTabNoteData.SetKntIcons(KntIconProvider.DefaultSize, DeviceDpi,
            KntIcon.BasicData, KntIcon.Attributes, KntIcon.Resources, KntIcon.Activities,
            KntIcon.Alarm, KntIcon.Script, KntIcon.TraceNotes, KntIcon.History);
    }

    // KNote Atlas, stage 3b (B15): «Graph ...», at the right of the header of the relations from other notes, before their buttons
    // (alone where the note is not edited: they are hidden then). Not reached by BlockControl (it is inside the split container): it
    // doesn't edit the note.
    private void CreateGraphButton()
    {
        buttonTraceGraph = new Button
        {
            Text = WinTexts.NoteEditor_Graph, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowOnly, UseVisualStyleBackColor = true,
            Font = buttonTraceFromAdd.Font, Top = buttonTraceFromAdd.Top, Height = buttonTraceFromAdd.Height
        };
        buttonTraceGraph.Click += async (s, e) => await _ctrl.ShowGraphAsync();
        new ToolTip().SetToolTip(buttonTraceGraph, WinTexts.NoteEditor_TheNoteAndItsRelationsDrawn);
        panelTraceFromHeader.Controls.Add(buttonTraceGraph);
    }

    private void AlignTraceFromHeader()
    {
        if (buttonTraceGraph == null)
            return;
        buttonTraceGraph.Top = buttonTraceFromAdd.Top;
        if (_ctrl?.EditMode == false)
            AlignButtonsRight(panelTraceFromHeader, 3, 3, buttonTraceGraph);
        else
            AlignButtonsRight(panelTraceFromHeader, 3, 3, buttonTraceGraph, buttonTraceFromAdd, buttonTraceFromRemove, buttonTraceFromEdit);
    }

    private static void AlignButtonsRight(Control header, int rightMargin, int spacing, params Control[] buttonsLeftToRight)
    {
        int right = header.Width - rightMargin;
        for (int i = buttonsLeftToRight.Length - 1; i >= 0; i--)
        {
            Control btn = buttonsLeftToRight[i];
            btn.Left = right - btn.Width;
            right = btn.Left - spacing;
        }
    }

    // While the photos are described only «Cancel» is shown, at the right. The label (the progress, then) is cut with «…»
    // before the buttons, so that it never goes under them.
    private void LayoutResourcesHeader()
    {
        if (_describing != null)
            AlignButtonsRight(panelResourcesLeftHeader, 3, 3, buttonDescribePhotos);
        else
            AlignButtonsRight(panelResourcesLeftHeader, 3, 3,
                buttonDescribePhotos, buttonResourceAdd, buttonResourceDelete, buttonResourceEdit, buttonInsertLink, buttonSaveResource);

        label12.AutoSize = false;
        label12.AutoEllipsis = true;
        label12.Height = label12.PreferredHeight;
        label12.Width = Math.Max(0, buttonDescribePhotos.Left - label12.Left - LogicalToDeviceUnits(4));
    }

    private void PlaceExpandContentLabel()
    {
        labelExpandContent.Left = buttonViewHtml.Right + LogicalToDeviceUnits(3);
    }

    #endregion

    #region IEditorView interface

    public Control PanelView()
    {
        return panelForm;
    }

    public override void ShowView()
    {
        this.Show();
        if (_ctrl.EditMode == false)
            // for contract extended view
            labelExpandContent_Click(this, new EventArgs());
    }

    public async void CleanView()
    {
        // Basic data
        textTopic.Text = "";
        textNoteNumber.Text = "";
        textFolder.Text = "";
        textFolderNumber.Text = "";
        textTags.Text = "";
        textStatus.Text = "";
        await kntEditView.ClearWebView();
        textPriority.Text = "";
        textDescriptionResource.Text = "";
        if (webViewResource.Visible)
            await webViewResource.ClearWebView();
        webViewResource.Visible = true;
        panelPreview.Visible = false;
        await kntEditViewTask.ClearWebView();
        textScriptCode.Text = "";
        listViewAttributes.Clear();
        listViewResources.Clear();
        listViewTasks.Clear();
        listViewAlarms.Clear();
        listViewTraceNoteFrom.Clear();
        listViewTraceNoteTo.Clear();
        _traceNotesVersion++;
        _suggestedVersion++;
        _suggested = new();
        _suggestedLoading = false;
        listViewSuggested.Items.Clear();
        labelSuggestedStatus.Text = "";
        progressSuggested.Visible = false;
        _historyVersion++;
        _historyRows = new();
        _historyRestorable.Clear();
        listViewHistory.Items.Clear();
        labelHistoryStatus.Text = "";
        _historyStates.Clear();
        _historyLegend.SetStates(_historyStates.Values);
        UpdateHistoryButtons();
    }

    // After a save (also the autosave): nothing left to discard.
    public void RefreshViewOnlyRequiredCtrl()
    {
        ModelToControlsOnlyRequiredComponents();
        buttonUndo.Enabled = false;
    }

    public Task RefreshTraceNotesDisplayAsync() => ModelToControlsTraceNotes();

    public async Task RefreshFolderAndRepositoryDisplayAsync()
    {
        Text = string.Format(WinTexts.NoteEditor_NoteEditor2, _ctrl.ServiceRef?.Name);

        // No note is loaded yet (e.g. KNoteManagementCtrl.NoteEditorCtrl - the embedded main-window
        // editor - runs its first RefreshView() before any note has been selected into it) or the
        // note genuinely has no folder assigned: Guid.Empty can never resolve to a real folder, so
        // skip the round-trip to Store.GetKNoteFolerPath entirely instead of asking it to look up
        // "no folder" and report back "not found" - same end result (empty path), no wasted DB call.
        textFolder.Text = _ctrl.ServiceRef == null || _ctrl.Model.FolderId == Guid.Empty
            ? string.Empty
            : await _ctrl.Store.GetKNoteFolerPath(_ctrl.ServiceRef, _ctrl.Model.FolderId);
    }

    public override async void RefreshModel()
    {
        await ControlsToModelAsync();
    }

    public override void ConfigureEmbededMode()
    {
        TopLevel = false;
        Dock = DockStyle.Fill;
        FormBorderStyle = FormBorderStyle.None;
        MinimumSize = Size.Empty;
        toolBarNoteEditor.Visible = false;
        kntEditView.MarkdownContentControl.ReadOnly = true;
        kntEditView.MarkdownContentControl.BackColor = SystemColors.Window;
        kntEditView.MarkdownContentControl.BorderStyle = BorderStyle.FixedSingle;
        _ctrl.EditMode = false;
    }

    public override void ConfigureWindowMode()
    {
        TopLevel = true;
        Dock = DockStyle.None;
        FormBorderStyle = FormBorderStyle.Sizable;
        // Below this the header fields overlap each other (Tags, Status) and the content buttons the
        // "Content:" label. The window as a whole, so after setting its border.
        MinimumSize = SizeFromClientSize(LogicalToDeviceUnits(new Size(600, 400)));
        toolBarNoteEditor.Visible = true;
        StartPosition = FormStartPosition.CenterScreen;
        _ctrl.EditMode = true;
    }

    #endregion

    #region Form events handlers

    private void NoteEditorForm_Load(object sender, EventArgs e)
    {
        PersonalizeControls();
        FixSplitterDistances();
    }

    // SplitContainer.SplitterDistance is baked as an absolute pixel value by the
    // Designer at whatever DPI it was saved at, and is not reliably rescaled by
    // AutoScaleMode at runtime. Recompute it from the container's real, already
    // auto-scaled Width so the layout is correct at any Windows scale factor.
    private void FixSplitterDistances()
    {
        splitTasksViewer.SplitterDistance = (int)(splitTasksViewer.Width * (372.0 / 797.0));
        splitResourcesViewer.SplitterDistance = (int)(splitResourcesViewer.Width * (395.0 / 797.0));
    }

    private async void NoteEditorForm_FormClosing(object sender, FormClosingEventArgs e)
    {
        // Describing photos: it stops after the one being described (what is done is kept).
        _describing?.Cancel();

        if (!ViewFinalized)
        {
            var savedOk = await SaveModel();
            if (!savedOk)
            {
                if (KntMessageBox.Show(WinTexts.NoteEditor_DoYoWantExit, KntConst.AppName, MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    _ctrl.Finalize();
                    return;
                }
                else
                {
                    e.Cancel = true;
                    return;
                }
            }
            _ctrl.Finalize();
        }
    }

    private async void buttonToolBar_Click(object sender, EventArgs e)
    {
        ToolStripItem menuSel;
        menuSel = (ToolStripItem)sender;

        if (menuSel == buttonSave)
        {
            await SaveModel();
        }
        else if (menuSel == buttonDelete)
        {
            await DeleteModel();
        }
        else if (menuSel == buttonUndo)
        {
            await UndoChanges();
        }
        else if (menuSel == buttonPostIt)
        {
            await PostItEdit();
        }
        else if (menuSel == buttonPrint)
        {
            await _ctrl.PrintNote();
        }
        else if (menuSel == buttonExecuteKntScript)
        {
            _ctrl.Model.Script = textScriptCode.Text;
            await _ctrl.RunCode(false);
        }        
        else if (menuSel == buttonExecuteKntScriptInNewTask)
        {
            _ctrl.Model.Script = textScriptCode.Text;
            await _ctrl.RunCode(true);
        }
        else if (menuSel == buttonExecuteKntScriptStdOutConsole)
        {
            _ctrl.Model.Script = textScriptCode.Text;
            await _ctrl.RunCodeInStdOutConsole();
        }
        else if (menuSel == buttonLockFormat)
        {
            var ct = _ctrl.Model.GetContentTypeExt();
            ct.DescriptionBlocked = !ct.DescriptionBlocked;
            buttonLockFormat.Checked = ct.DescriptionBlocked;
            _ctrl.Model.SetContentTypeExt(ct);
            ApplyDescriptionLockUI(ct.DescriptionBlocked);
        }
        else if (menuSel == buttonInsertTemplate)
        {
            await InsertTemplate();
        }
        else if (menuSel == buttonInsertCode)
        {
            await InsertCode();
        }
        else if (menuSel == buttonKNoteAssistant)
        {
            ExecKNoteAssistant();
        }
        else if (menuSel == buttonTextSearch)
        {
            TextSearch();
        }
        else if (menuSel == buttonTextSearchNext)
        {
            TextSearchNext();
        }
        else if (menuSel == buttonAddTaskSelectedText)
        {
            await AddTaskFromSelectedText();
        }
    }

    private void NoteEditorForm_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back)
            MarkUnsaved();
    }

    private void NoteEditorForm_KeyPress(object sender, KeyPressEventArgs e)
    {
        MarkUnsaved();
    }

    private void buttonEditMarkdown_Click(object sender, EventArgs e)
    {
        try
        {
            var ct = _ctrl.Model.GetContentTypeExt();
            if (ct.DescriptionBlocked)
            {
                ShowInfo(WinTexts.NoteEditor_ThisNoteIsLockedAndCannot);
                return;
            }

            if (kntEditView.ContentType == "html")
            {
                kntEditView.ShowMarkdownContent(_ctrl.Service.Notes.UtilHtmlToMarkdown(kntEditView.BodyHtml));
            }
            else
                kntEditView.ShowMarkdownContent();

            ct.ForDescription = "markdown";
            _ctrl.Model.SetContentTypeExt(ct);

            EnableMarkdownView();
        }
        catch (Exception ex)
        {
            _ctrl.ShowMessage(string.Format(WinTexts.NoteEditor_TheFollowingErrorHasOccurred, ex.Message), WinTexts.NoteEditor_NoteEditor);
        }

    }

    private async void buttonNavigate_Click(object sender, EventArgs e)
    {
        try
        {
            var ct = _ctrl.Model.GetContentTypeExt();
            if (ct.DescriptionBlocked)
            {
                ShowInfo(WinTexts.NoteEditor_ThisNoteIsLockedAndCannot);
                return;
            }

            var url = _ctrl.Store.KntTextUtils.ExtractUrlFromText(kntEditView.MarkdownText);
            if (!string.IsNullOrEmpty(url))
            {
                await kntEditView.ShowNavigationUrlContent(url);
            }
            else
            {
                string content;
                if (kntEditView.ContentType == "html")
                    content = (_ctrl.Service.Notes.UtilHtmlToMarkdown(kntEditView.BodyHtml));
                else
                    content = kntEditView.MarkdownText;

                var htmlContent = _ctrl.Service.Notes.UtilMarkdownToHtml(content.Replace(_ctrl.Service.RepositoryRef.ResourcesContainerRootUrl, KntConst.VirtualHostNameToFolderMapping));

                await kntEditView.SetVirtualHostNameToFolderMapping(_ctrl.Service.RepositoryRef.ResourcesContainerRootPath);
                await kntEditView.ShowNavigationContent(NoteCitationLinker.LinkForDesktop(htmlContent, _ctrl.Service.RepositoryRef?.CitationMark) + _ctrl.Store.KNoteWebViewStyle);
            }

            ct.ForDescription = "navigation";
            _ctrl.Model.SetContentTypeExt(ct);

            EnableNavigationView();
        }
        catch (Exception ex)
        {
            _ctrl.ShowMessage(string.Format(WinTexts.NoteEditor_YouCanNotNavigateToThe, ex.Message), WinTexts.NoteEditor_NoteEditor);
        }
    }

    private void buttonEditHtml_Click(object sender, EventArgs e)
    {
        try
        {
            var ct = _ctrl.Model.GetContentTypeExt();
            if (ct.DescriptionBlocked)
            {
                ShowInfo(WinTexts.NoteEditor_ThisNoteIsLockedAndCannot);
                return;
            }

            kntEditView.ShowHtmlContent(_ctrl.Service.Notes.UtilMarkdownToHtml(kntEditView.MarkdownText));

            ct.ForDescription = "html";
            _ctrl.Model.SetContentTypeExt(ct);

            EnableHtmlView();
        }
        catch (Exception ex)
        {
            _ctrl.ShowMessage(string.Format(WinTexts.NoteEditor_TheFollowingErrorHasOccurred, ex.Message), WinTexts.NoteEditor_NoteEditor);
        }

    }

    private void listViewResources_SelectedIndexChanged(object sender, EventArgs e)
    {
        try
        {
            if (listViewResources.SelectedItems.Count > 0)
            {
                var idResource = (Guid.Parse(listViewResources.SelectedItems[0].Name));
                var selRes = _ctrl.Model.Resources.Where(_ => _.ResourceId == idResource).FirstOrDefault();
                UpdatePreviewResource(selRes);
            }
        }
        catch (Exception ex)
        {
            _ctrl.ShowMessage(string.Format(WinTexts.NoteEditor_TheFollowingErrorHasOccurred, ex.Message), WinTexts.NoteEditor_NoteEditor);
        }
    }

    // Shared by listViewAttributes/listViewTasks/listViewAlarms - each grows a different column
    // (its own identifying/descriptive field), so dispatch on which ListView actually resized.
    private void listView_Resize(object sender, EventArgs e)
    {
        var lv = (ListView)sender;
        int primaryColumnIndex = lv == listViewTasks ? TasksPrimaryColumnIndex
            : lv == listViewAlarms ? AlarmsPrimaryColumnIndex
            : AttributesPrimaryColumnIndex;
        ListViewColumnResizer.Resize(lv, primaryColumnIndex);
    }

    private void listViewTraceNote_Resize(object sender, EventArgs e)
    {
        ListViewColumnResizer.Resize((ListView)sender, TraceNotePrimaryColumnIndex);
    }

    private void listViewResources_Resize(object sender, EventArgs e)
    {
        ListViewColumnResizer.Resize(listViewResources, ResourcesPrimaryColumnIndex);
    }

    private void toolDescriptionHtml_Click(object sender, EventArgs e)
    {
        ToolStripItem menuSel;
        menuSel = (ToolStripItem)sender;

        if (menuSel == toolDescriptionHtmlTitle1)
        {
            kntEditView.HtmlContentControl.SelectedHtml = "<h1>Title 1</h1>";
            kntEditView.HtmlContentControl.Focus();
        }
        if (menuSel == toolDescriptionHtmlTitle2)
        {
            kntEditView.HtmlContentControl.SelectedHtml = "<h2>Title 2</h2>";
            kntEditView.HtmlContentControl.Focus();
        }
        if (menuSel == toolDescriptionHtmlTitle3)
        {
            kntEditView.HtmlContentControl.SelectedHtml = "<h3>Title 3</h3>";
            kntEditView.HtmlContentControl.Focus();
        }
        if (menuSel == toolDescriptionHtmlTitle4)
        {
            kntEditView.HtmlContentControl.SelectedHtml = "<h4>Title 4</h4>";
            kntEditView.HtmlContentControl.Focus();
        }
        if (menuSel == toolDescriptionHtmlEdit)
        {
            kntEditView.HtmlContentControl.HtmlContentsEdit();
            kntEditView.HtmlContentControl.Focus();
        }
    }

    private void toolDescriptionMarkdown_Click(object sender, EventArgs e)
    {
        ToolStripItem menuSel;
        menuSel = (ToolStripItem)sender;

        string tag = "";
        var nl = System.Environment.NewLine;

        if (menuSel == toolDescriptionMarkdownBold)
            tag = " **text**";
        else if (menuSel == toolDescriptionMarkdownStrikethrough)
            tag = " ~~text~~";
        else if (menuSel == toolDescriptionMarkdownItalic)
            tag = " *text*";
        else if (menuSel == toolDescriptionMarkdownH1)
            tag = nl + "# ";
        else if (menuSel == toolDescriptionMarkdownH2)
            tag = nl + "## ";
        else if (menuSel == toolDescriptionMarkdownH3)
            tag = nl + "### ";
        else if (menuSel == toolDescriptionMarkdownH4)
            tag = nl + "#### ";
        else if (menuSel == toolDescriptionMarkdownList)
            tag = "- text";
        else if (menuSel == toolDescriptionMarkdownListOrdered)
            tag = nl + "1. text";
        else if (menuSel == toolDescriptionMarkdownLine)
            tag = nl + "------------";
        else if (menuSel == toolDescriptionMarkdownLink)
            tag = nl + "[xx](http://xx 'text info')";
        else if (menuSel == toolDescriptionMarkdownImage)
            tag = nl + "![alt_title)](http://url 'Img description')";
        else if (menuSel == toolDescriptionMarkdownCode)
            tag = nl + $"```{nl}text code{nl}```";
        else if (menuSel == toolDescriptionMarkdownTable)
        {
            tag = nl + nl;
            tag += "|   |   |" + nl;
            tag += "| ------------ | ------------ |" + nl;
            tag += "|   |   |" + nl;
            tag += "|   |   |" + nl;
        }

        var selStart = kntEditView.MarkdownContentControl.SelectionStart;
        kntEditView.MarkdownContentControl.Text = kntEditView.MarkdownContentControl.Text.Insert(selStart, tag);
        kntEditView.MarkdownContentControl.Focus();
        kntEditView.MarkdownContentControl.SelectionStart = selStart + tag.Length;
        kntEditView.MarkdownContentControl.BeginInvoke(new Action(() => kntEditView.MarkdownContentControl.ScrollToCaret()));
    }

    private async void buttonFolderSearch_Click(object sender, EventArgs e)
    {
        var folder = _ctrl.GetFolder(_changedFolder?.FolderId ?? _ctrl.Model.FolderId);
        if (folder != null)
        {
            _changedFolder = folder;
            textFolder.Text = await _ctrl.Store.GetKNoteFolerPath(_ctrl.ServiceRef, _changedFolder.FolderId);
            textFolderNumber.Text = "#" + _changedFolder.FolderNumber.ToString();

            MarkUnsaved();
        }
    }

    private async void buttonNoteType_Click(object sender, EventArgs e)
    {
        var changed = await _ctrl.RequestChangeNoteType(_ctrl.Model.NoteTypeId);

        if (changed)
        {
            textNoteType.Text = _ctrl.Model.NoteTypeDto?.Name;
            ModelToControlsAttributes();
            MarkUnsaved();
        }
    }

    private async void buttonDeleteType_Click(object sender, EventArgs e)
    {
        var changed = await _ctrl.AplyChangeNoteType(null);
        if (changed)
        {
            textNoteType.Text = _ctrl.Model.NoteTypeDto?.Name;
            ModelToControlsAttributes();
            MarkUnsaved();
        }
    }

    private void buttonAttributeEdit_Click(object sender, EventArgs e)
    {
        EditNoteAttribute();
    }

    private void textDescription_Enter(object sender, EventArgs e)
    {
        TextBox textBox = sender as TextBox;
        textBox.SelectionStart = textBox.Text.Length;
        textBox.SelectionLength = 0;
    }

    private void labelExpandContent_Click(object sender, EventArgs e)
    {
        // panelHeaderData and panelContentHeader (the Content:/buttons row) are both plain
        // Dock=Top siblings of panelDescription (Dock=Fill) in tabBasicData. Toggling
        // panelHeaderData.Visible is enough: Dock stacking automatically moves panelContentHeader
        // up to take its place, and panelDescription automatically reclaims/gives back the rest -
        // no manual Top/Height math needed.
        panelHeaderData.Visible = !panelHeaderData.Visible;
        labelExpandContent.Text = panelHeaderData.Visible ? "▲" : "▼";
    }

    private void comboScriptType_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (comboScriptType.SelectedIndex < 0)
        {
            buttonExecuteKntScriptInNewTask.Enabled = false;
            buttonExecuteKntScriptStdOutConsole.Enabled = false;
            return;
        }

        var forScript = Store.ScriptTypes[comboScriptType.SelectedIndex].Code;

        var ct = _ctrl.Model.GetContentTypeExt();
        ct.ForScript = forScript;
        _ctrl.Model.SetContentTypeExt(ct);

        // "...in new task" only means something distinct from the plain run (F5) for "knt" - for
        // cs/py/js it's now just another name for "...in stdout console", and "ln" ignores it
        // entirely - so it's disabled everywhere it wouldn't do anything new.
        buttonExecuteKntScriptInNewTask.Enabled = Store.SupportsNewTaskMode(forScript);
        // "...in stdout console" only makes sense for engines that shell out to a real OS process
        // (cs/py/js) - disabled for knt/ln, which have no OS console to speak of.
        buttonExecuteKntScriptStdOutConsole.Enabled = Store.SupportsStdOutConsole(forScript);
    }

    private void SetScriptTypeCombo(string forScript)
    {
        var index = Array.FindIndex(Store.ScriptTypes, t => t.Code == forScript);
        comboScriptType.SelectedIndex = index >= 0 ? index : 0;
    }

    #region Messages management

    private async void buttonAddAlarm_Click(object sender, EventArgs e)
    {
        var message = await _ctrl.NewMessage();
        if (message != null)
        {
            listViewAlarms.Items.Add(MessageDtoToListViewItem(message));
            ListViewSelectionHelper.SelectByKey(listViewAlarms, message.KMessageId.ToString(), _alarmsSorter);
            MarkUnsaved();
        }
    }

    private void buttonEditAlarm_Click(object sender, EventArgs e)
    {
        EditAlarm();
    }

    private void buttonDeleteAlarm_Click(object sender, EventArgs e)
    {
        if (listViewAlarms.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoSelectedAlert, KntConst.AppName);
            return;
        }
        var messageId = Guid.Parse(listViewAlarms.SelectedItems[0].Name);
        var res = _ctrl.DeleteMessage(messageId);
        if (res)
        {
            listViewAlarms.Items[messageId.ToString()].Remove();
            ListViewSelectionHelper.SelectFirst(listViewAlarms, _alarmsSorter);
            MarkUnsaved();
        }
    }

    private void listViewAlarms_DoubleClick(object sender, EventArgs e)
    {
        if (_ctrl.EditMode)
            EditAlarm();
    }

    #endregion

    #region Tasks management

    private async void buttonTaskAdd_Click(object sender, EventArgs e)
    {
        await AddTask();
    }

    private void buttonTaskEdit_Click(object sender, EventArgs e)
    {
        EditTask();
    }

    private async void buttonTaskDelete_Click(object sender, EventArgs e)
    {
        if (listViewTasks.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoTaskSelected, KntConst.AppName);
            return;
        }
        string delTsk = listViewTasks.SelectedItems[0].Name;
        bool res = _ctrl.DeleteTask(Guid.Parse(delTsk));
        if (res)
        {
            MarkUnsaved();
            listViewTasks.Items[delTsk].Remove();
            if (listViewTasks.Items.Count > 0)
                // Triggers listViewTasks_SelectedIndexChanged, which refreshes the task description
                // preview for the newly selected task - no separate ClearWebView()/update needed here.
                ListViewSelectionHelper.SelectFirst(listViewTasks, _tasksSorter);
            else
                await kntEditViewTask.ClearWebView();
        }
    }

    private void listViewTasks_DoubleClick(object sender, EventArgs e)
    {
        if (_ctrl.EditMode)
            EditTask();
    }

    #endregion

    #region Resource management

    private async void buttonResourceAdd_Click(object sender, EventArgs e)
    {
        await AddResource();
    }

    private async void buttonResourceEdit_Click(object sender, EventArgs e)
    {
        await EditResource();
    }

    private async void buttonResourceDelete_Click(object sender, EventArgs e)
    {
        await ResourceDelete();
    }

    private async void listViewResources_DoubleClick(object sender, EventArgs e)
    {
        if (_ctrl.EditMode)
            await EditResource();
    }

    private void linkViewFile_Click(object sender, EventArgs e)
    {
        if (_selectedResource.FullUrl == null)
            return;

        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo(_selectedResource.FullUrl) { UseShellExecute = true };
            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            ShowInfo(string.Format(WinTexts.NoteEditor_TheFollowingErrorHasOccurred, ex.Message));
        }
    }

    #region Describe photos (KNote Atlas, stage 4)

    // While it runs, the button cancels (after the photo being described).
    private CancellationTokenSource _describing;

    private void buttonDescribePhotos_Click(object sender, EventArgs e)
    {
        if (_describing != null)
        {
            _describing.Cancel();
            buttonDescribePhotos.Enabled = false;
            return;
        }

        var selected = SelectedResourceNow();
        var menu = new ContextMenuStrip();
        menu.Items.Add(WinTexts.NoteEditor_DescribeThePhotosAndWriteThe, null, async (s, a) => await DescribePhotosAsync(null));
        var single = menu.Items.Add(selected != null && DocumentTextRules.IsDocument(selected) ? WinTexts.NoteEditor_ShortSummaryOfTheSelectedDocument : WinTexts.NoteEditor_DescribeTheSelectedPhoto,
            null, async (s, a) => await DescribePhotosAsync(selected));
        single.Enabled = selected != null && (AiPhotoRules.CanDescribe(selected) || AiDocumentRules.CanSummarize(selected));
        // KNote Atlas, stage 4 (4.4b): the text KNote read of a document, and «Read document» there.
        menu.Items.Add(new ToolStripSeparator());
        var documentText = menu.Items.Add(WinTexts.NoteEditor_TextOfTheSelectedDocument, null, (s, a) => ShowDocumentText(selected));
        documentText.Enabled = selected != null && DocumentTextRules.IsDocument(selected);
        // 4.5b: its scanned pages, in the same window (it starts when shown).
        var transcribe = menu.Items.Add(WinTexts.NoteEditor_TranscribeTheScannedPagesOfThe, null, (s, a) => ShowDocumentText(selected, transcribe: true));
        transcribe.Enabled = selected != null && DocumentTextRules.FormatOf(selected.FileType, selected.Name) == EnumDocumentFormat.Pdf;
        // KNote Atlas, stage 2 (2.1a2): the summary of the whole document in a new note.
        var summarize = menu.Items.Add(SummaryTexts.MenuItem, null, async (s, a) => await ShowLongDocumentSummaryAsync(selected));
        summarize.Enabled = selected != null && DocumentTextRules.IsDocument(selected);
        // 2.1b2: its translation in a new note.
        var translate = menu.Items.Add(SummaryTexts.TranslateMenuItem, null,
            async (s, a) => await ShowLongDocumentSummaryAsync(selected, EnumDocumentProcessKind.Translate));
        translate.Enabled = summarize.Enabled;
        menu.Closed += (s, a) => BeginInvoke(menu.Dispose);
        menu.Show(buttonDescribePhotos, new Point(0, buttonDescribePhotos.Height));
    }

    // The resource selected, as the note has it now: saving the note replaces its resources by the saved ones, and the one
    // selected before would still be new or changed (the AI and «Read document» asked to save it again).
    private ResourceDto SelectedResourceNow() =>
        _selectedResource == null ? null
            : _ctrl.Model.Resources.FirstOrDefault(r => r.ResourceId == _selectedResource.ResourceId) ?? _selectedResource;

    // As its text, the summary or the translation reads the document of the repository: a document new or with changes here has to
    // be saved first.
    private async Task ShowLongDocumentSummaryAsync(ResourceDto document, EnumDocumentProcessKind kind = EnumDocumentProcessKind.Summarize)
    {
        if (!NoteEditorCtrl.CanReadNow(document))
        {
            ShowInfo(WinTexts.NoteEditor_SaveTheNoteFirstTheDocument);
            return;
        }
        await _ctrl.ShowLongDocumentSummaryAsync(document, () => ShowDocumentText(document, transcribe: true), kind);
    }

    // Its text is the one of the repository: a document new or with changes here has to be saved first. transcribe: «Transcribe
    // the scanned pages of the selected document» (4.5b).
    private void ShowDocumentText(ResourceDto document, bool transcribe = false)
    {
        if (!NoteEditorCtrl.CanReadNow(document))
        {
            ShowInfo(WinTexts.NoteEditor_SaveTheNoteFirstTheDocument);
            return;
        }
        using var form = new DocumentTextForm(_ctrl, document, transcribe, _ctrl.EditMode ? InsertTextInDescription : null);
        form.ShowDialog(this);
        // Its summary may have been written when its pages were transcribed.
        UpdatePreviewResource(_selectedResource);
    }

    // single: one photo or document («Describe the selected photo», «Short summary of the selected document»); null: the photos and the
    // documents of the note, as AiPhotoRules.PlanForNote and AiDocumentRules.PlanForNote say.
    private async Task DescribePhotosAsync(ResourceDto single)
    {
        var resources = _ctrl.Model.Resources;
        var candidates = single != null
            ? new List<ResourceDto> { single }
            : resources.Where(r => AiDocumentRules.PlanResourceForNote(r, EnumPersonDescriptions.Replace) == EnumPhotoAction.Describe).ToList();
        if (candidates.Count == 0)
        {
            // What is decided here is what the note has now: with changes not saved, it may not be what will be saved.
            var changed = resources.Any(r => (AiPhotoRules.IsPhoto(r) || AiDocumentRules.IsDocument(r)) && (r.IsNew() || r.IsDirty()));
            ShowInfo(WinTexts.NoteEditor_ThereAreNoPhotosToDescribe +
                (changed ? WinTexts.NoteEditor_IfYouChangedSomeOfThem : ""));
            return;
        }

        // The AI writes in the repository: what is new or changed here has to be saved first.
        var unsaved = candidates.Where(r => !NoteEditorCtrl.CanDescribeNow(r)).ToList();
        candidates = candidates.Except(unsaved).ToList();
        if (candidates.Count == 0)
        {
            ShowInfo(WinTexts.NoteEditor_SaveTheNoteFirstThePhotos);
            return;
        }

        // The photos need a model that sees images; the documents, any model.
        var (provider, describer) = await _ctrl.GetPhotoDescriberAsync();
        if (!describer.Available)
            candidates = describer.CanSummarize ? candidates.Where(r => !AiPhotoRules.IsPhoto(r)).ToList() : new List<ResourceDto>();
        if (candidates.Count == 0)
        {
            ShowInfo(describer.Message);
            return;
        }

        var choice = AskHowToDescribe(describer, candidates, single != null);
        if (choice == null)
            return;

        var errors = new List<string>();
        if (choice == EnumPersonDescriptions.Lock)
            errors.AddRange(await _ctrl.LockDescriptionsAsync(candidates.Where(r => AiDocumentRules.PlanResourceForNote(r, EnumPersonDescriptions.Lock) == EnumPhotoAction.Lock)));
        var photos = single != null
            ? candidates
            : candidates.Where(r => AiDocumentRules.PlanResourceForNote(r, choice.Value) == EnumPhotoAction.Describe).ToList();

        // While it runs, the header shows the progress, and the resources can't be changed here.
        _describing = new CancellationTokenSource();
        var text = buttonDescribePhotos.Text;
        var header = label12.Text;
        Control[] resourceButtons = [buttonResourceAdd, buttonResourceDelete, buttonResourceEdit, buttonInsertLink, buttonSaveResource];
        var visible = resourceButtons.Select(b => b.Visible).ToArray();
        foreach (var button in resourceButtons)
            button.Visible = false;
        buttonDescribePhotos.Text = WinTexts.LongDocumentSummaryForm_ButtonCancelRun;
        toolTipHelps.SetToolTip(buttonDescribePhotos, WinTexts.NoteEditor_StopAfterTheOneBeingDone);
        LayoutResourcesHeader();
        var described = 0;
        var cancelled = false;
        try
        {
            var progress = new Progress<string>(message => { if (!IsDisposed) label12.Text = message; });
            (described, var describeErrors) = await _ctrl.DescribePhotosAsync(provider, photos, progress, _describing.Token);
            errors.AddRange(describeErrors);
        }
        finally
        {
            cancelled = _describing.IsCancellationRequested;
            _describing.Dispose();
            _describing = null;
        }

        // The editor may have been closed meanwhile.
        if (!IsDisposed)
        {
            label12.Text = header;
            for (var i = 0; i < resourceButtons.Length; i++)
                resourceButtons[i].Visible = visible[i];
            buttonDescribePhotos.Text = text;
            buttonDescribePhotos.Enabled = true;
            toolTipHelps.SetToolTip(buttonDescribePhotos, WinTexts.NoteEditorForm_ButtonDescribePhotos_ToolTip);
            LayoutResourcesHeader();

            UpdatePreviewResource(_selectedResource);
            var summary = string.Format(cancelled ? WinTexts.NoteEditor_DoneSummaryCancelled : WinTexts.NoteEditor_DoneSummary, described, photos.Count);
            if (unsaved.Count > 0)
                summary += string.Format(WinTexts.NoteEditor_NotDoneNewOrWithChanges, unsaved.Count);
            if (errors.Count > 0)
                summary += Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, errors);
            ShowInfo(summary);
        }
    }

    // The model, whether it is paid and, if some photos or documents have a description a person wrote, what to do with them.
    // Null: cancelled.
    private EnumPersonDescriptions? AskHowToDescribe(ResourceDescriberDto describer, List<ResourceDto> resources, bool single)
    {
        var photos = resources.Where(AiPhotoRules.IsPhoto).ToList();
        var documents = resources.Where(r => !AiPhotoRules.IsPhoto(r)).ToList();
        var personPhotos = photos.Count(AiPhotoRules.HasPersonDescription);
        var personDocuments = documents.Count(AiDocumentRules.HasPersonDescription);
        var persons = personPhotos + personDocuments;
        var isDocument = single && documents.Count > 0;
        var what = new List<string>();
        if (photos.Count - personPhotos > 0)
            what.Add(ResourceProcessingTexts.Photos(photos.Count - personPhotos));
        if (documents.Count - personDocuments > 0)
            what.Add(ResourceProcessingTexts.Documents(documents.Count - personDocuments));
        var text = single
            ? string.Format(isDocument ? WinTexts.NoteEditor_DocumentSummaryWillBeWrittenBy : WinTexts.NoteEditor_PhotoWillBeDescribedBy, describer.Model)
            : what.Count == 0 ? string.Format(WinTexts.NoteEditor_ResourcesWillBeProcessedBy, describer.Model)
            : string.Format(WinTexts.NoteEditor_WillBeProcessedBy, what.Count == 1 ? what[0] : string.Format(WinTexts.NoteEditor_AndJoin, what[0], what[1]), describer.Model);
        if (documents.Count > 0)
            text += string.Format(WinTexts.NoteEditor_ADocumentNotReadYetIs, Environment.NewLine, Environment.NewLine);
        if (describer.IsPaid)
            text += Environment.NewLine + Environment.NewLine + string.Format(photos.Count > 0 && documents.Count > 0 ? WinTexts.NoteEditor_PaidPhotosAndDocuments
                : photos.Count > 0 ? WinTexts.NoteEditor_PaidPhotos : WinTexts.NoteEditor_PaidDocuments, describer.Model, describer.Provider);

        var describe = new TaskDialogButton(isDocument ? WinTexts.NoteEditor_Summarize : WinTexts.NoteEditor_Describe);
        var page = new TaskDialogPage
        {
            Caption = KntConst.AppName,
            Heading = single ? (isDocument ? WinTexts.NoteEditor_ShortSummaryOfTheDocument : WinTexts.NoteEditor_DescribePhoto) : ResourceProcessingTexts.DescribeWithAi,
            Text = text,
            Buttons = { describe, TaskDialogButton.Cancel },
            DefaultButton = describe
        };

        TaskDialogRadioButton skip = null, keep = null, replace = null;
        if (persons > 0 && single)
            page.Text += string.Format(WinTexts.NoteEditor_ItsDescriptionWasWrittenByA, Environment.NewLine, Environment.NewLine);
        else if (persons > 0)
        {
            page.Text += $"{Environment.NewLine}{Environment.NewLine}{ResourceProcessingTexts.PersonDescriptions(personPhotos, personDocuments)}";
            skip = page.RadioButtons.Add(ResourceProcessingTexts.PersonChoiceSkip);
            keep = page.RadioButtons.Add(ResourceProcessingTexts.PersonChoiceLock);
            replace = page.RadioButtons.Add(ResourceProcessingTexts.PersonChoiceReplace);
            skip.Checked = true;
        }

        if (TaskDialog.ShowDialog(this, page) != describe)
            return null;
        if (single || persons == 0 || replace?.Checked == true)
            return EnumPersonDescriptions.Replace;
        return keep?.Checked == true ? EnumPersonDescriptions.Lock : EnumPersonDescriptions.Skip;
    }

    #endregion

    private void buttonInsertLink_Click(object sender, EventArgs e)
    {
        if (listViewResources.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoResourceSelected, KntConst.AppName);
            return;
        }

        InsertLinkSelectedResource();
    }

    private void buttonSaveResource_Click(object sender, EventArgs e)
    {
        if (_selectedResource == null)
        {
            ShowInfo(WinTexts.NoteEditor_ThereIsNoSelectedResource);
            return;
        }

        saveFileDialog.Title = WinTexts.NoteEditor_SaveResourceFileAs;
        saveFileDialog.InitialDirectory = Path.GetTempPath();
        saveFileDialog.FileName = _selectedResource.NameOut;
        if (saveFileDialog.ShowDialog() == DialogResult.OK)
        {
            try
            {
                string fileName = saveFileDialog.FileName;
                if (_selectedResource.ContentInDB)
                    File.WriteAllBytes(fileName, _selectedResource.ContentArrayBytes);
                else
                {
                    string fullPath = _ctrl.Service.Notes.UtilGetResourceFilePath(_selectedResource);
                    File.Copy(fullPath, fileName);
                }
            }
            catch (Exception ex)
            {
                ShowInfo(string.Format(WinTexts.NoteEditor_FileCouldNotBeSavedThe, ex.Message));
            }
        }
    }

    private async void toolDescriptionUploadResource_Click(object sender, EventArgs e)
    {
        var resource = await AddResource();
        if (resource != null)
            InsertLinkSelectedResource();
    }

    private void toolDescriptionUploadResourceFromClipboard_Click(object sender, EventArgs e)
    {
        var resource = AddResourceFromClipboard();
        if (resource != null)
            InsertLinkSelectedResource();
    }

    private async void listViewTasks_SelectedIndexChanged(object sender, EventArgs e)
    {
        try
        {
            if (listViewTasks.SelectedItems.Count > 0)
            {
                var idTask = (Guid.Parse(listViewTasks.SelectedItems[0].Name));
                var selTask = _ctrl.Model.Tasks.Where(_ => _.NoteTaskId == idTask).FirstOrDefault();

                await UpdateTaskDescription(selTask.Description);
            }
        }
        catch (Exception ex)
        {
            KntMessageBox.Show($"OnSelectedTaskItemChanged error: {ex.Message}");
        }
    }

    private void listViewAttributes_DoubleClick(object sender, EventArgs e)
    {
        if (_ctrl.EditMode)
            EditNoteAttribute();
    }

    #endregion

    #endregion

    #region Private methods

    private void PersonalizeControls()
    {
        if (_ctrl.Model is null)
            return;

        kntEditView.Dock = DockStyle.Fill;
        kntEditView.EnableUrlBox = false;
        kntEditView.ShowNavigationTools = false;
        kntEditView.ShowStatusInfo = false;

        kntEditView.HtmlContentControl.BorderStyle = BorderStyle.None;
        kntEditView.MarkdownContentControl.BorderStyle = BorderStyle.FixedSingle;

        kntEditView.ContentType = _ctrl.Model.GetContentTypeExt().ForDescription;

        if (!_ctrl.EditMode)
        {
            // get all controls in principal tab to disable edition
            foreach (var tab in tabNoteData.TabPages)
            {
                foreach (Control conTmp in ((TabPage)tab).Controls)
                {
                    BlockControl(conTmp);
                }
            }

            // other controls out of principal tab
            // (BlockControl above can't reach these: they're nested inside SplitContainer
            // panels, which BlockControl doesn't recurse into)
            kntEditView.HtmlEditorEditMode = false;
            buttonTaskAdd.Visible = false;
            buttonTaskDelete.Visible = false;
            buttonTaskEdit.Visible = false;
            buttonDescribePhotos.Visible = false;
            buttonResourceAdd.Visible = false;
            buttonResourceDelete.Visible = false;
            buttonResourceEdit.Visible = false;
            buttonInsertLink.Visible = false;
            buttonSaveResource.Visible = false;
            buttonTraceFromAdd.Visible = false;
            buttonTraceFromRemove.Visible = false;
            buttonTraceFromEdit.Visible = false;
            buttonTraceToAdd.Visible = false;
            buttonTraceToRemove.Visible = false;
            buttonTraceToEdit.Visible = false;
        }
        AlignTraceFromHeader();

        panelDescription.Visible = true;

        webViewResource.ShowNavigationTools = false;

        textDescriptionResource.ReadOnly = true;
        textDescriptionResource.BackColor = SystemColors.Window;

        kntEditViewTask.ShowStatusInfo = false;
        kntEditViewTask.EnableUrlBox = false;
        kntEditViewTask.ShowNavigationTools = false;
        kntEditViewTask.BorderStyle = BorderStyle.FixedSingle;

        // ListView setup (PersonalizeListView + ListViewSortHelper.Attach) happens in the
        // constructor, not here - see the comment there.

        kntEditView.NavigationStart += KntEditView_NavigationStart;
        kntEditView.NavigationEnd += KntEditView_NavigationEnd; 
    }

    private void KntEditView_NavigationStart(object sender, EventArgs e)
    {
        ProgressBarOn();
    }

    private void KntEditView_NavigationEnd(object sender, EventArgs e)
    {
        ProgressBarOff();
    }

    private void ModelToControlsOnlyRequiredComponents()
    {
        textNoteNumber.Text = "#" + _ctrl.Model.NoteNumber.ToString();
        textFolderNumber.Text = "#" + _ctrl.Model.FolderDto.FolderNumber.ToString();
        textStatus.Text = _ctrl.Model.InternalTags;
        var ct = _ctrl.Model.GetContentTypeExt();
        buttonLockFormat.Checked = ct.DescriptionBlocked;
        ApplyDescriptionLockUI(ct.DescriptionBlocked);
        // An attribute saved for the first time (a note KNote created, a card, has no rows of its type's attributes) gets another
        // id when it is saved: the list is drawn again with the saved ones, or editing the attribute again didn't find it.
        ModelToControlsAttributes();

        this.Update();
        this.Refresh();
    }

    protected override async void ModelToControls()
    {
        var ct = _ctrl.Model.GetContentTypeExt();

        // The folder chosen in this editor was for the note shown before: the one loaded now (another note, or the same one read
        // again after restoring a version, H23) is where the model says. Without this, saving put it back in the chosen one.
        _changedFolder = null;
        // What is drawn now is the note as the model has it: nothing to discard yet.
        buttonUndo.Enabled = false;

        // Basic data
        textTopic.Text = _ctrl.Model.Topic;
        textNoteNumber.Text = "#" + _ctrl.Model.NoteNumber.ToString();

        await RefreshFolderAndRepositoryDisplayAsync();

        textFolderNumber.Text = "#" + _ctrl.Model.FolderDto.FolderNumber.ToString();
        textTags.Text = _ctrl.Model.Tags;
        textStatus.Text = _ctrl.Model.InternalTags;
        textPriority.Text = _ctrl.Model.Priority.ToString();

        kntEditView.SetMarkdownContent(_ctrl.Service?.Notes.UtilUpdateResourceInDescriptionForRead(_ctrl.Model?.Description, true));

        if (ct.ForDescription == "html")
        {
            ProgressBarOn();
            // The HTML editor (Internet Explorer's engine) gets the description made safe.
            kntEditView.ShowHtmlContent(_ctrl.Service.Notes.UtilSanitizeHtml(kntEditView.MarkdownText));
            ProgressBarOff();
            EnableHtmlView();
        }
        else if (ct.ForDescription == "navigation")
        {
            if (!string.IsNullOrEmpty(kntEditView.MarkdownText))
            {
                var url = _ctrl.Store.KntTextUtils.ExtractUrlFromText(kntEditView.MarkdownText);
                if (!string.IsNullOrEmpty(url))
                {
                    await kntEditView.ShowNavigationUrlContent(url);
                }
                else
                {
                    var htmlContent = _ctrl.Service.Notes.UtilMarkdownToHtml(kntEditView.MarkdownText.Replace(_ctrl.Service.RepositoryRef.ResourcesContainerRootUrl, KntConst.VirtualHostNameToFolderMapping));
                    await kntEditView.SetVirtualHostNameToFolderMapping(_ctrl.Service.RepositoryRef.ResourcesContainerRootPath);
                    await kntEditView.ShowNavigationContent(NoteCitationLinker.LinkForDesktop(htmlContent, _ctrl.Service.RepositoryRef?.CitationMark) + _ctrl.Store.KNoteWebViewStyle);
                }
            }
            else
            {
                await kntEditView.ShowNavigationContent("");
            }
            EnableNavigationView();
        }
        else
        {
            kntEditView.ShowMarkdownContent();
            EnableMarkdownView();
        }

        buttonLockFormat.Checked = ct.DescriptionBlocked;
        ApplyDescriptionLockUI(ct.DescriptionBlocked);

        // KAttributes
        textNoteType.Text = _ctrl.Model.NoteTypeDto.Name;
        ModelToControlsAttributes();

        // Resources
        ModelToControlsResources();
        if (_ctrl.Model.Resources.Count > 0)
            ListViewSelectionHelper.SelectFirst(listViewResources, _resourcesSorter);
        else
            UpdatePreviewResource(null);

        // Tasks
        ModelToControlsTasks();
        if (_ctrl.Model.Tasks.Count > 0)
            ListViewSelectionHelper.SelectFirst(listViewTasks, _tasksSorter);
        else
            await kntEditViewTask.ClearWebView();

        // Alarms
        ModelToControlsAlarms();

        // Trace notes
        await ModelToControlsTraceNotes();

        // Script
        textScriptCode.Text = _ctrl.Model.Script;
        SetScriptTypeCombo(ct.ForScript);

        // History: another note, or the same one just saved (its new row).
        if (tabNoteData.SelectedTab == tabHistory)
            await RefreshHistoryAsync();

        this.Update();
        this.Refresh();
    }

    private void ModelToControlsAttributes()
    {
        listViewAttributes.Clear();

        foreach (var atr in _ctrl.Model.KAttributesDto)
        {
            // Order (column 0) is intentionally hidden (Width=0 below). Unlike every other
            // ListView+CRUD screen, this list has no interactive column-click sort: it must always
            // stay ordered by the attribute's defined display sequence (Order), which editing a
            // note's attribute Value never changes - see the class-level exception noted where
            // listViewAttributes is set up in PersonalizeControls().
            var itemList = new ListViewItem(atr.Order.ToString());
            itemList.Name = atr.NoteKAttributeId.ToString();
            itemList.SubItems.Add(atr.Name);
            itemList.SubItems.Add(atr.Value);
            listViewAttributes.Items.Add(itemList);
        }

        // Width of -2 indicates auto-size.
        listViewAttributes.Columns.Add(WinTexts.AttributeEditor_Order, LogicalToDeviceUnits(0), HorizontalAlignment.Left);
        listViewAttributes.Columns.Add(WinTexts.AttributeEditor_Name, LogicalToDeviceUnits(250), HorizontalAlignment.Left);
        listViewAttributes.Columns.Add(WinTexts.NotesFilterParamForm_ColumnValue, -2, HorizontalAlignment.Left);
        // Always ascending by Order (column 0) - see the comment above; no user-driven sort to respect.
        ListViewSortHelper.ApplyDefaultSort(listViewAttributes);
        listView_Resize(listViewAttributes, EventArgs.Empty);
    }

    private void ModelToControlsResources()
    {
        listViewResources.Clear();
        panelPreview.Visible = true;
        linkViewFile.Visible = false;
        webViewResource.Visible = false;

        foreach (var res in _ctrl.Model.Resources)
        {
            if (!res.IsDeleted())
                listViewResources.Items.Add(ResourceDtoToListViewItem(res));
        }

        listViewResources.Columns.Add(WinTexts.AttributeEditor_Order, LogicalToDeviceUnits(70), HorizontalAlignment.Left);
        listViewResources.Columns.Add(WinTexts.AttributeEditor_Name, LogicalToDeviceUnits(200), HorizontalAlignment.Left);
        listViewResources.Columns.Add(WinTexts.NoteEditor_FileType, LogicalToDeviceUnits(100), HorizontalAlignment.Left);
        ListViewSortHelper.ApplyInitialOrder(listViewResources, _resourcesSorter);
        listViewResources_Resize(listViewResources, EventArgs.Empty);
    }

    private void ModelToControlsTasks()
    {
        listViewTasks.Clear();

        foreach (var task in _ctrl.Model.Tasks)
        {
            if (!task.IsDeleted())
                listViewTasks.Items.Add(NoteTaskDtoToListViewItem(task));
        }

        // Width of -2 indicates auto-size.
        listViewTasks.Columns.Add(WinTexts.FolderEditor_Priority, LogicalToDeviceUnits(50), HorizontalAlignment.Left);
        listViewTasks.Columns.Add("Topic/Tags", LogicalToDeviceUnits(250), HorizontalAlignment.Left);
        listViewTasks.Columns.Add(WinTexts.NoteEditor_Resolved, LogicalToDeviceUnits(60), HorizontalAlignment.Left);
        listViewTasks.Columns.Add(WinTexts.NoteEditor_Start, LogicalToDeviceUnits(120), HorizontalAlignment.Left);
        listViewTasks.Columns.Add(WinTexts.NoteEditor_End, LogicalToDeviceUnits(120), HorizontalAlignment.Left);
        listViewTasks.Columns.Add(WinTexts.NoteEditor_EstTime, LogicalToDeviceUnits(50), HorizontalAlignment.Left);
        listViewTasks.Columns.Add(WinTexts.NoteEditor_SpendTime, LogicalToDeviceUnits(50), HorizontalAlignment.Left);
        listViewTasks.Columns.Add("Dif.", LogicalToDeviceUnits(50), HorizontalAlignment.Left);
        listViewTasks.Columns.Add(WinTexts.NoteEditor_ExStart, LogicalToDeviceUnits(120), HorizontalAlignment.Left);
        listViewTasks.Columns.Add(WinTexts.NoteEditor_ExEnd, LogicalToDeviceUnits(120), HorizontalAlignment.Left);
        listViewTasks.Columns.Add(WinTexts.KntChatForm_ToolStripStatusUser, LogicalToDeviceUnits(250), HorizontalAlignment.Left);
        ListViewSortHelper.ApplyInitialOrder(listViewTasks, _tasksSorter);
        listView_Resize(listViewTasks, EventArgs.Empty);
    }

    private void ModelToControlsAlarms()
    {
        listViewAlarms.Clear();

        foreach (var msg in _ctrl.Model.Messages)
        {
            if (!msg.IsDeleted())
                listViewAlarms.Items.Add(MessageDtoToListViewItem(msg));
        }

        // Width of -2 indicates auto-size.
        listViewAlarms.Columns.Add(WinTexts.NoteEditor_DateTime, LogicalToDeviceUnits(130), HorizontalAlignment.Left);
        listViewAlarms.Columns.Add(WinTexts.KntChatForm_ToolStripStatusUser, LogicalToDeviceUnits(130), HorizontalAlignment.Left);
        listViewAlarms.Columns.Add(WinTexts.NoteEditor_Activated, LogicalToDeviceUnits(80), HorizontalAlignment.Left);
        listViewAlarms.Columns.Add(WinTexts.NoteEditor_AlarmPeriodicity, LogicalToDeviceUnits(120), HorizontalAlignment.Left);
        listViewAlarms.Columns.Add(WinTexts.NoteEditor_Min, LogicalToDeviceUnits(50), HorizontalAlignment.Left);
        listViewAlarms.Columns.Add(WinTexts.NoteEditor_NotificationType, LogicalToDeviceUnits(120), HorizontalAlignment.Left);
        listViewAlarms.Columns.Add(WinTexts.AppInfoAlarms_Comment, -2, HorizontalAlignment.Left);
        ListViewSortHelper.ApplyInitialOrder(listViewAlarms, _alarmsSorter);
        listView_Resize(listViewAlarms, EventArgs.Empty);
    }

    private async Task ModelToControlsTraceNotes()
    {
        var version = ++_traceNotesVersion;

        listViewTraceNoteFrom.Clear();
        listViewTraceNoteTo.Clear();

        // _ctrl.Service can be null the first time ModelToControls() runs (see the same "?."
        // treatment a few lines up, on _ctrl.ServiceRef/_ctrl.Service around textFolder/kntEditView
        // setup) - unlike the Resources/Tasks sections below, this line isn't inside a foreach over
        // an existing collection, so it can't rely on an empty list to skip touching Service.
        if (_ctrl.Service == null)
            return;

        // Everything read first, then shown at once, only by the last refresh (_traceNotesVersion).
        var service = _ctrl.Service;
        var traceNoteTypeNames = await TraceNoteRows.GetTypeNamesAsync(service);
        var rowsFrom = await TraceNoteRows.ResolveAllAsync(service, _ctrl.Model.TraceNotesFrom.ToList(), fromSide: true, traceNoteTypeNames);
        var rowsTo = await TraceNoteRows.ResolveAllAsync(service, _ctrl.Model.TraceNotesTo.ToList(), fromSide: false, traceNoteTypeNames);
        if (IsDisposed || version != _traceNotesVersion)
            return;

        listViewTraceNoteFrom.Clear();
        listViewTraceNoteTo.Clear();

        foreach (var row in rowsFrom)
            listViewTraceNoteFrom.Items.Add(TraceNoteRowToListViewItem(row));

        foreach (var row in rowsTo)
            listViewTraceNoteTo.Items.Add(TraceNoteRowToListViewItem(row));

        listViewTraceNoteFrom.Columns.Add(WinTexts.FolderEditor_Number, LogicalToDeviceUnits(60), HorizontalAlignment.Left);
        listViewTraceNoteFrom.Columns.Add(WinTexts.DeletedNotes_Topic, LogicalToDeviceUnits(300), HorizontalAlignment.Left);
        listViewTraceNoteFrom.Columns.Add(WinTexts.FolderEditor_Tags, LogicalToDeviceUnits(150), HorizontalAlignment.Left);
        listViewTraceNoteFrom.Columns.Add(WinTexts.NoteEditor_Type, LogicalToDeviceUnits(110), HorizontalAlignment.Left);
        listViewTraceNoteFrom.Columns.Add(WinTexts.AttributeEditor_Order, LogicalToDeviceUnits(55), HorizontalAlignment.Left);
        listViewTraceNoteFrom.Columns.Add(WinTexts.NoteEditor_Weight, LogicalToDeviceUnits(55), HorizontalAlignment.Left);

        listViewTraceNoteTo.Columns.Add(WinTexts.FolderEditor_Number, LogicalToDeviceUnits(60), HorizontalAlignment.Left);
        listViewTraceNoteTo.Columns.Add(WinTexts.DeletedNotes_Topic, LogicalToDeviceUnits(300), HorizontalAlignment.Left);
        listViewTraceNoteTo.Columns.Add(WinTexts.FolderEditor_Tags, LogicalToDeviceUnits(150), HorizontalAlignment.Left);
        listViewTraceNoteTo.Columns.Add(WinTexts.NoteEditor_Type, LogicalToDeviceUnits(110), HorizontalAlignment.Left);
        listViewTraceNoteTo.Columns.Add(WinTexts.AttributeEditor_Order, LogicalToDeviceUnits(55), HorizontalAlignment.Left);
        listViewTraceNoteTo.Columns.Add(WinTexts.NoteEditor_Weight, LogicalToDeviceUnits(55), HorizontalAlignment.Left);

        ListViewSortHelper.ApplyInitialOrder(listViewTraceNoteFrom, _traceNoteFromSorter);
        ListViewSortHelper.ApplyInitialOrder(listViewTraceNoteTo, _traceNoteToSorter);

        listViewTraceNote_Resize(listViewTraceNoteFrom, EventArgs.Empty);
        listViewTraceNote_Resize(listViewTraceNoteTo, EventArgs.Empty);

        // Another note, or its relations changed (a related note is not suggested any more).
        if (tabNoteData.SelectedTab == tabTraceNotes)
            await RefreshSuggestedRelationsAsync();
    }

    #region Suggested by KNote (KNote Atlas, stage 3b)

    // Under the two lists of relations, with a splitter: hidden (Panel2Collapsed) where KNote suggests nothing for the note (a new
    // note, the job off and no semantic index, a note of the system). Built here and not in the Designer: it wraps the Designer's
    // splitContainerTraceNotes. Folded, only its header is left (the splitter fixed at the bottom).
    private void CreateSuggestedRelationsSection()
    {
        listViewSuggested = new ListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, ShowItemToolTips = true };
        ListViewStyle.ApplyStandard(listViewSuggested);
        listViewSuggested.Columns.Add(WinTexts.AiProvidersManage_Kind, LogicalToDeviceUnits(150), HorizontalAlignment.Left);
        listViewSuggested.Columns.Add(WinTexts.NoteEditor_Direction, LogicalToDeviceUnits(130), HorizontalAlignment.Left);
        listViewSuggested.Columns.Add(WinTexts.FolderEditor_Number, LogicalToDeviceUnits(60), HorizontalAlignment.Left);
        listViewSuggested.Columns.Add(WinTexts.DeletedNotes_Topic, LogicalToDeviceUnits(300), HorizontalAlignment.Left);
        listViewSuggested.Resize += (s, e) => ListViewColumnResizer.Resize(listViewSuggested, SuggestedPrimaryColumnIndex);
        listViewSuggested.DoubleClick += async (s, e) => await OpenSuggestedNoteAsync();
        listViewSuggested.KeyDown += async (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                await OpenSuggestedNoteAsync();
        };

        // One line (not positions measured before the form is scaled): the fold button, the caption, the status filling what is left
        // (cut with «…» and its whole text as a tooltip if it doesn't fit), «Confirm ...» and «Dismiss». Anchored only left and right,
        // each one is centered in the height of the line, so the texts are on the same line at any scaling.
        buttonFoldSuggested = new Button
        {
            // Not AutoSize: it only grows from the default width (75), far too wide for an arrow; and fixed, the texts at its right
            // don't move when it changes from one arrow to the other.
            Anchor = AnchorStyles.Left, Size = LogicalToDeviceUnits(new Size(22, 22)), UseVisualStyleBackColor = true, FlatStyle = FlatStyle.Flat,
            Margin = new Padding(LogicalToDeviceUnits(2), 0, LogicalToDeviceUnits(2), 0)
        };
        buttonFoldSuggested.FlatAppearance.BorderSize = 0;
        buttonFoldSuggested.Click += (s, e) =>
        {
            _ctrl.SuggestedRelationsCollapsed = !_ctrl.SuggestedRelationsCollapsed;
            ApplySuggestedFold();
        };
        var labelSuggested = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Text = WinTexts.NoteEditor_SuggestedByKNote, Margin = Padding.Empty };
        labelSuggestedStatus = new SingleLineLabel
        {
            // As high as the line (its default height cut the text at 200 %) and its text centered in it, as the caption, centered in the
            // line too. A Label wrapped a long text and drew its first line higher than the caption.
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(LogicalToDeviceUnits(12), 0, LogicalToDeviceUnits(6), 0)
        };
        buttonConfirmSuggestion = new Button { Text = WinTexts.NoteEditor_Confirm, Anchor = AnchorStyles.Right, AutoSize = true, UseVisualStyleBackColor = true, Margin = new Padding(0, 0, LogicalToDeviceUnits(4), 0) };
        buttonConfirmSuggestion.Click += async (s, e) => await ConfirmSuggestionAsync();
        buttonDismissSuggestion = new Button { Text = WinTexts.NoteEditor_Dismiss, Anchor = AnchorStyles.Right, AutoSize = true, UseVisualStyleBackColor = true, Margin = Padding.Empty };
        buttonDismissSuggestion.Click += async (s, e) => await DismissSuggestionAsync();
        panelSuggestedHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = LogicalToDeviceUnits(34), ColumnCount = 5, RowCount = 1,
            Padding = new Padding(0, LogicalToDeviceUnits(4), LogicalToDeviceUnits(4), LogicalToDeviceUnits(4))
        };
        panelSuggestedHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panelSuggestedHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panelSuggestedHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panelSuggestedHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panelSuggestedHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panelSuggestedHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panelSuggestedHeader.Controls.Add(buttonFoldSuggested, 0, 0);
        panelSuggestedHeader.Controls.Add(labelSuggested, 1, 0);
        panelSuggestedHeader.Controls.Add(labelSuggestedStatus, 2, 0);
        panelSuggestedHeader.Controls.Add(buttonConfirmSuggestion, 3, 0);
        panelSuggestedHeader.Controls.Add(buttonDismissSuggestion, 4, 0);
        _suggestedToolTip = new ToolTip();
        _suggestedToolTip.SetToolTip(buttonConfirmSuggestion, WinTexts.NoteEditor_MakeTheSelectedSuggestionARelation);
        _suggestedToolTip.SetToolTip(buttonDismissSuggestion, WinTexts.NoteEditor_KNoteWonTSuggestTheSelected);

        splitContainerTraceSuggested = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, Size = tabTraceNotes.ClientSize };
        tabTraceNotes.Controls.Remove(splitContainerTraceNotes);
        splitContainerTraceSuggested.Panel1.Controls.Add(splitContainerTraceNotes);
        progressSuggested = new ProgressBar
        {
            Dock = DockStyle.Top, Height = LogicalToDeviceUnits(4), Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Visible = false
        };
        // Docked last to first: the header on top, the bar under it, the list filling the rest.
        splitContainerTraceSuggested.Panel2.Controls.Add(listViewSuggested);
        splitContainerTraceSuggested.Panel2.Controls.Add(progressSuggested);
        splitContainerTraceSuggested.Panel2.Controls.Add(panelSuggestedHeader);
        tabTraceNotes.Controls.Add(splitContainerTraceSuggested);
        splitContainerTraceSuggested.SplitterDistance = splitContainerTraceSuggested.Height * 62 / 100;
        splitContainerTraceSuggested.Panel2Collapsed = true;
        // Laid out again (the tab resized, the section shown): folded, the splitter follows the bottom.
        splitContainerTraceSuggested.SizeChanged += (s, e) => { if (_ctrl.SuggestedRelationsCollapsed) ApplySuggestedFold(); };
        ApplySuggestedFold();
    }

    // Folded: the list hidden and the splitter fixed so that only the header is left; unfolded: the height it had.
    private void ApplySuggestedFold()
    {
        var split = splitContainerTraceSuggested;
        var folded = _ctrl.SuggestedRelationsCollapsed;
        buttonFoldSuggested.Text = folded ? "▸" : "▾";
        _suggestedToolTip.SetToolTip(buttonFoldSuggested, folded ? WinTexts.NoteEditor_Unfold : WinTexts.NoteEditor_Fold);
        listViewSuggested.Visible = !folded;
        progressSuggested.Visible = !folded && _suggestedLoading;
        if (split.Panel2Collapsed || split.Height <= 0)
            return;

        if (folded)
        {
            if (!split.IsSplitterFixed)
                _suggestedUnfoldedDistance = split.SplitterDistance;
            split.FixedPanel = FixedPanel.Panel2;
            split.IsSplitterFixed = true;
            SetSplitterDistance(split, split.Height - split.SplitterWidth - panelSuggestedHeader.Height);
        }
        else if (split.IsSplitterFixed)
        {
            split.FixedPanel = FixedPanel.None;
            split.IsSplitterFixed = false;
            SetSplitterDistance(split, _suggestedUnfoldedDistance > 0 ? _suggestedUnfoldedDistance : split.Height * 62 / 100);
        }
    }

    private static void SetSplitterDistance(SplitContainer split, int distance)
    {
        var max = split.Height - split.SplitterWidth - split.Panel2MinSize;
        split.SplitterDistance = Math.Max(split.Panel1MinSize, Math.Min(distance, Math.Max(split.Panel1MinSize, max)));
    }

    private async Task RefreshSuggestedRelationsAsync(string notice = null)
    {
        var version = ++_suggestedVersion;
        buttonConfirmSuggestion.Visible = buttonDismissSuggestion.Visible = _ctrl.EditMode && !_ctrl.ConsultMode;
        labelSuggestedStatus.Text = WinTexts.NoteEditor_LookingForSuggestions;
        _suggestedLoading = true;
        progressSuggested.Visible = !_ctrl.SuggestedRelationsCollapsed && !splitContainerTraceSuggested.Panel2Collapsed;

        Result<NoteSuggestionsDto> result;
        try
        {
            result = await _ctrl.GetSuggestedRelationsAsync();
        }
        catch (Exception ex)
        {
            result = new Result<NoteSuggestionsDto>();
            result.AddErrorMessage(ex.Message);
        }
        if (IsDisposed || version != _suggestedVersion)
            return; // another note, or asked again meanwhile (that one hides the bar)

        _suggestedLoading = false;
        progressSuggested.Visible = false;
        _suggested = new();
        listViewSuggested.Items.Clear();
        var available = result != null && (!result.IsValid || result.Entity?.Available == true);
        var wasCollapsed = splitContainerTraceSuggested.Panel2Collapsed;
        splitContainerTraceSuggested.Panel2Collapsed = !available;
        if (wasCollapsed && available)
            ApplySuggestedFold();
        if (!available)
            return;
        if (!result.IsValid)
        {
            labelSuggestedStatus.Text = result.ErrorMessage;
            _suggestedToolTip.SetToolTip(labelSuggestedStatus, result.ErrorMessage);
            return;
        }

        var group = result.Entity;
        _suggested = group.Relations;
        foreach (var line in _suggested)
        {
            var kind = RelationSuggestionRules.KindText(line);
            if (line.Similarity is double similarity && SemanticSearchRules.IsPossibleDuplicate((float)similarity))
                kind += WinTexts.NoteEditor_PossibleDuplicate;
            var item = new ListViewItem(kind) { Name = line.NoteId.ToString(), ToolTipText = line.Fragment };
            item.SubItems.Add(RelationSuggestionRules.DirectionText(line));
            item.SubItems.Add($"#{line.NoteNumber}");
            item.SubItems.Add(line.Topic);
            listViewSuggested.Items.Add(item);
        }

        var status = new List<string>();
        if (!string.IsNullOrEmpty(notice))
            status.Add(notice);
        if (group.NotSavedYet)
            status.Add(WinTexts.NoteEditor_NotSavedYetTheNoteChanged);
        if (!string.IsNullOrEmpty(group.SimilarNotice))
            status.Add(group.SimilarNotice);
        if (_suggested.Count == 0)
            status.Add(group.JobOn
                ? WinTexts.NoteEditor_NoSuggestionsNoNoteThisOne
                : string.Format(WinTexts.NoteEditor_NoSuggestionsNoOtherNoteNot, SemanticSearchRules.MinSimilarNotes));
        labelSuggestedStatus.Text = string.Join("  ·  ", status);
        _suggestedToolTip.SetToolTip(labelSuggestedStatus, labelSuggestedStatus.Text);
        ListViewColumnResizer.Resize(listViewSuggested, SuggestedPrimaryColumnIndex);
    }

    private SuggestedRelationDto SelectedSuggestion() =>
        listViewSuggested.SelectedItems.Count == 0
            ? null
            : _suggested.FirstOrDefault(n => n.NoteId.ToString() == listViewSuggested.SelectedItems[0].Name);

    // Not gated on _ctrl.EditMode: it navigates, it doesn't edit this note (as the relations' double click).
    private async Task OpenSuggestedNoteAsync()
    {
        var line = SelectedSuggestion();
        if (line != null)
            await _ctrl.OpenNoteAsync(line.NoteId);
    }

    private async Task ConfirmSuggestionAsync()
    {
        var line = SelectedSuggestion();
        if (line == null)
        {
            ShowInfo(WinTexts.NoteEditor_SelectTheSuggestionToConfirm);
            return;
        }

        // Saved at once (the rest of the changes of the note, not): the relation is added as saved and the group read again.
        var confirmed = await _ctrl.ConfirmSuggestionAsync(line);
        if (confirmed == null)
            return;
        await ModelToControlsTraceNotes();
        var list = confirmed.FromId == _ctrl.Model.NoteId ? listViewTraceNoteTo : listViewTraceNoteFrom;
        ListViewSelectionHelper.SelectByKey(list, confirmed.TraceNoteId.ToString(),
            list == listViewTraceNoteTo ? _traceNoteToSorter : _traceNoteFromSorter);
    }

    private async Task DismissSuggestionAsync()
    {
        var line = SelectedSuggestion();
        if (line == null)
        {
            ShowInfo(WinTexts.NoteEditor_SelectTheSuggestionToDismiss);
            return;
        }

        if (await _ctrl.DismissSuggestionAsync(line))
            await RefreshSuggestedRelationsAsync(string.Format(WinTexts.NoteEditor_KNoteWonTSuggestAgainFor, line.NoteNumber));
    }

    #endregion

    #region History (H.3)

    // The last tab, built here and not in the Designer: who changed what and when, the newest first; «See this version» (and
    // double click, Enter) opens the note as it was after the selected change (H18). Each row says in «State», with the tone of its
    // row and the legend under the list, why its version can't be restored or how (HistoryRowStates).
    private void CreateHistoryTab()
    {
        listViewHistory = new ListView { Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false, ShowItemToolTips = true };
        ListViewStyle.ApplyStandard(listViewHistory);
        listViewHistory.Columns.Add(WinTexts.BackgroundJobs_When, LogicalToDeviceUnits(170), HorizontalAlignment.Left);
        listViewHistory.Columns.Add(WinTexts.NoteEditor_Who, LogicalToDeviceUnits(100), HorizontalAlignment.Left);
        listViewHistory.Columns.Add(WinTexts.Common_Origin, LogicalToDeviceUnits(80), HorizontalAlignment.Left);
        listViewHistory.Columns.Add(WinTexts.NoteEditor_Change, LogicalToDeviceUnits(400), HorizontalAlignment.Left);
        listViewHistory.Columns.Add(WinTexts.AtlasForm_ColumnState, LogicalToDeviceUnits(160), HorizontalAlignment.Left);
        listViewHistory.Resize += (s, e) => ListViewColumnResizer.Resize(listViewHistory, HistoryPrimaryColumnIndex);
        listViewHistory.DoubleClick += async (s, e) => await SeeVersionAsync();
        listViewHistory.KeyDown += async (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                await SeeVersionAsync();
        };

        labelHistoryStatus = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Location = new Point(LogicalToDeviceUnits(5), LogicalToDeviceUnits(12)) };
        buttonSeeVersion = new Button { Text = WinTexts.DeletedNotes_SeeThisVersion, Dock = DockStyle.Right, AutoSize = true, UseVisualStyleBackColor = true };
        buttonSeeVersion.Click += async (s, e) => await SeeVersionAsync();
        var buttonRefreshHistory = new Button { Text = WinTexts.BackgroundJobs_Refresh, Dock = DockStyle.Right, AutoSize = true, UseVisualStyleBackColor = true };
        buttonRefreshHistory.Click += async (s, e) => await RefreshHistoryAsync();
        buttonMoreHistory = new Button { Text = WinTexts.BackgroundJobs_ShowMore, Dock = DockStyle.Right, AutoSize = true, UseVisualStyleBackColor = true, Visible = false };
        buttonMoreHistory.Click += async (s, e) => await LoadHistoryPageAsync(_historyRows.Count);
        var panelHistoryHeader = new Panel { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(34), Padding = new Padding(0, LogicalToDeviceUnits(4), LogicalToDeviceUnits(4), LogicalToDeviceUnits(4)) };
        panelHistoryHeader.Controls.Add(labelHistoryStatus);
        panelHistoryHeader.Controls.Add(buttonMoreHistory);
        panelHistoryHeader.Controls.Add(buttonRefreshHistory);
        panelHistoryHeader.Controls.Add(buttonSeeVersion);
        buttonCompareVersion = new Button { Text = WinTexts.NoteEditor_Compare, Dock = DockStyle.Right, AutoSize = true, UseVisualStyleBackColor = true, Enabled = false };
        buttonCompareVersion.Click += async (s, e) => await CompareVersionAsync();
        panelHistoryHeader.Controls.Add(buttonCompareVersion);
        buttonRestoreVersion = new Button { Text = WinTexts.NoteEditor_Restore, Dock = DockStyle.Right, AutoSize = true, UseVisualStyleBackColor = true, Enabled = false };
        buttonRestoreVersion.Click += async (s, e) => await RestoreVersionAsync();
        panelHistoryHeader.Controls.Add(buttonRestoreVersion);
        listViewHistory.SelectedIndexChanged += (s, e) => UpdateHistoryButtons();
        var toolTip = new ToolTip();
        toolTip.SetToolTip(buttonSeeVersion, WinTexts.NoteEditor_TheNoteAsItWasAfter);
        toolTip.SetToolTip(buttonCompareVersion, WinTexts.NoteEditor_WhatTheSelectedChangeDidOr);
        toolTip.SetToolTip(buttonRestoreVersion, WinTexts.NoteEditor_TheNoteAsItWasAfter2);
        toolTip.SetToolTip(buttonMoreHistory, WinTexts.NoteEditor_TheOlderChanges);

        tabHistory = new TabPage(WinTexts.NoteEditor_History) { ImageIndex = 7, Padding = tabTraceNotes.Padding, UseVisualStyleBackColor = false };
        tabHistory.Controls.Add(listViewHistory);
        // What the states of the rows mean (the tones of their rows), under the list.
        _historyLegend = new HistoryStatesLegend { Dock = DockStyle.Bottom, Padding = new Padding(LogicalToDeviceUnits(4), LogicalToDeviceUnits(4), LogicalToDeviceUnits(4), LogicalToDeviceUnits(2)) };
        tabHistory.Controls.Add(_historyLegend);
        tabHistory.Controls.Add(panelHistoryHeader);
        tabNoteData.TabPages.Add(tabHistory);
    }

    private Task RefreshHistoryAsync() => LoadHistoryPageAsync(0);

    // From skip 0, the list again; from the rows shown, the next page («Show more»).
    private async Task LoadHistoryPageAsync(int skip)
    {
        var version = skip == 0 ? ++_historyVersion : _historyVersion;
        if (skip == 0)
        {
            _historyRows = new();
            _historyRestorable.Clear();
            _historyStates.Clear();
            _historyLegend.SetStates(_historyStates.Values);
            listViewHistory.Items.Clear();
            UpdateHistoryButtons();
        }
        labelHistoryStatus.Text = WinTexts.NoteEditor_LoadingTheHistory;
        buttonMoreHistory.Visible = false;

        Result<NoteHistoryPageDto> result;
        try
        {
            result = await _ctrl.GetHistoryAsync(skip);
        }
        catch (Exception ex)
        {
            result = new Result<NoteHistoryPageDto>();
            result.AddErrorMessage(ex.Message);
        }
        if (IsDisposed || version != _historyVersion)
            return; // another note, or asked again meanwhile

        if (result == null)
        {
            labelHistoryStatus.Text = WinTexts.NoteEditor_SaveTheNoteToStartIts;
            return;
        }
        if (!result.IsValid)
        {
            labelHistoryStatus.Text = result.ErrorMessage;
            return;
        }

        _historyTotal = result.Entity.Total;
        _historyRestorable.UnionWith(result.Entity.Restorable ?? new());
        foreach (var state in result.Entity.States ?? new())
            _historyStates.TryAdd(state.KLogId, state.State);
        listViewHistory.BeginUpdate();
        foreach (var row in result.Entity.Rows.Where(r => _historyRows.All(k => k.KLogId != r.KLogId)))
        {
            _historyRows.Add(row);
            var item = new ListViewItem(KNote.Model.Core.HistoryRules.WhenText(row)) { Name = row.KLogId.ToString(), ToolTipText = row.RegistryMessage };
            item.SubItems.Add(row.UserName ?? "");
            item.SubItems.Add(row.Origin ?? "");
            item.SubItems.Add(row.RegistryMessage ?? "");
            var rowState = _historyStates.GetValueOrDefault(row.KLogId);
            item.SubItems.Add(KNote.Model.Core.HistoryRowStates.Text(rowState));
            HistoryRowColors.Paint(item, rowState);
            listViewHistory.Items.Add(item);
        }
        listViewHistory.EndUpdate();
        _historyLegend.SetStates(_historyStates.Values);
        labelHistoryStatus.Text = _historyTotal == 0
            ? WinTexts.NoteEditor_NoChangesNotedYetTheHistory
            : _historyTotal == 1 ? WinTexts.NoteEditor_1Change : string.Format(WinTexts.NoteEditor_Changes, _historyTotal);
        buttonMoreHistory.Visible = _historyRows.Count < _historyTotal;
        ListViewColumnResizer.Resize(listViewHistory, HistoryPrimaryColumnIndex);
    }

    private KLogDto SelectedHistoryRow() => listViewHistory.SelectedItems.Count == 0
        ? null
        : _historyRows.FirstOrDefault(r => r.KLogId.ToString() == listViewHistory.SelectedItems[0].Name);

    private bool CanRestoreHistoryRow(KLogDto row) => row != null && _ctrl.CanRestoreVersions && _historyRestorable.Contains(row.KLogId);

    private void UpdateHistoryButtons()
    {
        var row = SelectedHistoryRow();
        buttonCompareVersion.Enabled = KNote.Model.Core.HistoryRules.CanCompare(row);
        buttonRestoreVersion.Enabled = CanRestoreHistoryRow(row);
    }

    // Not gated on _ctrl.EditMode: it only reads («Restore» in its window, only in edit mode).
    private async Task SeeVersionAsync()
    {
        var row = SelectedHistoryRow();
        if (row == null)
        {
            ShowInfo(WinTexts.NoteEditor_SelectTheChangeWhoseVersionYou);
            return;
        }
        await _ctrl.ShowVersionAsync(row, CanRestoreHistoryRow(row));
    }

    private async Task CompareVersionAsync()
    {
        var row = SelectedHistoryRow();
        if (KNote.Model.Core.HistoryRules.CanCompare(row))
            await _ctrl.CompareAsync(row);
    }

    // H23: the controller asks, saves the changes first, restores and reads the note again (the list then too).
    private async Task RestoreVersionAsync()
    {
        var row = SelectedHistoryRow();
        if (!CanRestoreHistoryRow(row))
            return;
        buttonRestoreVersion.Enabled = false;
        try
        {
            await _ctrl.RestoreVersionAsync(row);
        }
        finally
        {
            if (!IsDisposed)
                UpdateHistoryButtons();
        }
    }

    #endregion

    // Each row shows the OTHER note in the relation (Number/Topic/Tags), not the TraceNoteDto's own
    // fields, plus Order/Weight/Type, which DO belong to the TraceNoteDto itself - see TraceNoteRows.
    private static ListViewItem TraceNoteRowToListViewItem(TraceNoteRow row)
    {
        var itemList = new ListViewItem(row.Number);
        itemList.Name = row.TraceNoteId.ToString();
        itemList.SubItems.Add(row.Topic);
        itemList.SubItems.Add(row.Tags);
        itemList.SubItems.Add(row.Type);
        itemList.SubItems.Add(row.Order.ToString());
        itemList.SubItems.Add(row.Weight.ToString());
        return itemList;
    }

    #region Trace notes management

    private async void buttonTraceFromAdd_Click(object sender, EventArgs e)
    {
        var added = await _ctrl.NewTraceNote(ownerIsFromSide: false);
        if (added != null)
        {
            MarkUnsaved();
            await ModelToControlsTraceNotes();
            ListViewSelectionHelper.SelectByKey(listViewTraceNoteFrom, added.TraceNoteId.ToString(), _traceNoteFromSorter);
        }
    }

    private async void buttonTraceFromEdit_Click(object sender, EventArgs e)
    {
        await EditTraceNote(listViewTraceNoteFrom, ownerIsFromSide: false);
    }

    private async void buttonTraceFromRemove_Click(object sender, EventArgs e)
    {
        await RemoveTraceNote(listViewTraceNoteFrom, ownerIsFromSide: false);
    }

    private async void buttonTraceToAdd_Click(object sender, EventArgs e)
    {
        var added = await _ctrl.NewTraceNote(ownerIsFromSide: true);
        if (added != null)
        {
            MarkUnsaved();
            await ModelToControlsTraceNotes();
            ListViewSelectionHelper.SelectByKey(listViewTraceNoteTo, added.TraceNoteId.ToString(), _traceNoteToSorter);
        }
    }

    private async void buttonTraceToEdit_Click(object sender, EventArgs e)
    {
        await EditTraceNote(listViewTraceNoteTo, ownerIsFromSide: true);
    }

    private async void buttonTraceToRemove_Click(object sender, EventArgs e)
    {
        await RemoveTraceNote(listViewTraceNoteTo, ownerIsFromSide: true);
    }

    // Double-click opens the related note itself (not the relation editor - that's the "Edit" button).
    // Not gated on _ctrl.EditMode, unlike the other lists: it navigates, it doesn't edit this note.
    private async void listViewTraceNoteFrom_DoubleClick(object sender, EventArgs e)
    {
        await EditRelatedNote(listViewTraceNoteFrom, ownerIsFromSide: false);
    }

    private async void listViewTraceNoteTo_DoubleClick(object sender, EventArgs e)
    {
        await EditRelatedNote(listViewTraceNoteTo, ownerIsFromSide: true);
    }

    private async Task EditRelatedNote(ListView listView, bool ownerIsFromSide)
    {
        if (listView.SelectedItems.Count == 0)
            return;
        var traceNoteId = Guid.Parse(listView.SelectedItems[0].Name);
        await _ctrl.EditRelatedNote(traceNoteId, ownerIsFromSide);
    }

    private async Task EditTraceNote(ListView listView, bool ownerIsFromSide)
    {
        if (listView.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoTraceNoteSelected, KntConst.AppName);
            return;
        }
        var traceNoteId = Guid.Parse(listView.SelectedItems[0].Name);
        var edited = await _ctrl.EditTraceNote(traceNoteId, ownerIsFromSide);
        if (edited != null)
        {
            MarkUnsaved();
            await ModelToControlsTraceNotes();
            ListViewSelectionHelper.SelectByKey(listView, edited.TraceNoteId.ToString(), TraceNoteSorterFor(listView));
        }
    }

    private async Task RemoveTraceNote(ListView listView, bool ownerIsFromSide)
    {
        if (listView.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoTraceNoteSelected, KntConst.AppName);
            return;
        }
        var traceNoteId = Guid.Parse(listView.SelectedItems[0].Name);
        var res = _ctrl.DeleteTraceNote(traceNoteId, ownerIsFromSide);
        if (res)
        {
            MarkUnsaved();
            await ModelToControlsTraceNotes();
            ListViewSelectionHelper.SelectFirst(listView, TraceNoteSorterFor(listView));
        }
    }

    // EditTraceNote/RemoveTraceNote are shared by both the "From" and "To" lists (called with either
    // as the listView parameter) - each list has its own ListViewColumnSorter, so look up the right one.
    private ListViewColumnSorter TraceNoteSorterFor(ListView listView) =>
        listView == listViewTraceNoteFrom ? _traceNoteFromSorter : _traceNoteToSorter;

    #endregion

    private async void UpdatePreviewResource(ResourceDto resource)
    {
        _selectedResource = resource;

        if (webViewResource.Visible)
            await webViewResource.ClearWebView();
        textDescriptionResource.Text = "";

        if (_selectedResource == null)
            return;

        // The whole description; who wrote it is only in the resource's editor.
        textDescriptionResource.Text = ResourceDescriptionRules.HasOwnDescription(_selectedResource.Description, _selectedResource.Name)
            ? _selectedResource.Description : "";

        if (_ctrl.Store.KntTextUtils.IsSupportedFileTypeForPreview(_selectedResource.FileType))
        {
            webViewResource.Visible = true;
            panelPreview.Visible = false;
            if (!string.IsNullOrEmpty(_selectedResource.FullUrl))
                await webViewResource.ShowNavigationUrlContent(_selectedResource.FullUrl);
        }
        else
        {
            _ctrl.Service.Notes.UtilManageResourceContent(_selectedResource, false);
            webViewResource.Visible = false;
            panelPreview.Visible = true;
            linkViewFile.Visible = true;
        }
    }

    private async Task ControlsToModelAsync()
    {
        // Basic data
        var ct = _ctrl.Model.GetContentTypeExt();

        _ctrl.Model.Topic = textTopic.Text;

        if (_changedFolder != null)
        {
            _ctrl.Model.FolderId = _changedFolder.FolderId;
            _ctrl.Model.FolderDto = _changedFolder;
        }

        _ctrl.Model.Tags = textTags.Text;
        // The status (InternalTags) is not read back: textStatus only shows it, and the Service computes it from the tasks
        // and alarms when the note is saved. Writing it here made a status change look like a change of the note (KNote
        // Atlas, stage 2, D6).

        if (!ct.DescriptionBlocked)
        {
            if (ct.ForDescription == "html")
                _ctrl.Model.Description = _ctrl.Service?.Notes.UtilUpdateResourceInDescriptionForWrite(kntEditView.BodyHtml, true);
            else
                _ctrl.Model.Description = _ctrl.Service?.Notes.UtilUpdateResourceInDescriptionForWrite(kntEditView.MarkdownText, true);
        }

        int p;
        if (int.TryParse(textPriority.Text, out p))
            _ctrl.Model.Priority = p;

        _ctrl.Model.Script = textScriptCode.Text;
    }

    // A save that fails keeps the changes, and «Undo» can still discard them.
    private async Task<bool> SaveModel()
    {
        var saved = await _ctrl.SaveModel();
        if (saved)
            buttonUndo.Enabled = false;
        return saved;
    }

    private async Task DeleteModel()
    {
        var res = await _ctrl.DeleteModel();
        if (res)
            _ctrl.Finalize();
    }

    // «Undo»: discards everything not saved yet (NoteEditorCtrl.DiscardChangesAsync reads the note again, or a new one back to blank,
    // and redraws the editor, which disables the button).
    private async Task UndoChanges()
    {
        await _ctrl.DiscardChangesAsync();
    }

    // Something of the note changed in the editor and is not saved yet: «Undo» can discard it. Disabled again when the note is
    // saved or drawn again (ModelToControls: another note, discarded, restored).
    private void MarkUnsaved()
    {
        buttonUndo.Enabled = true;
    }

    private async Task<bool> PostItEdit()
    {
        var res = await SaveModel();
        _ctrl.FinalizeAndPostItEdit();
        return res;
    }

    private void BlockControl(Control c)
    {
        if (c is TextBox)
        {
            TextBox t = (TextBox)c;
            t.ReadOnly = true;
            // Read-only, but with the normal (not the grayed read-only) background: White in light mode,
            // dark in dark mode. A fixed Color.White left light text over a white box in dark mode.
            t.BackColor = SystemColors.Window;
            return;
        }
        else if (c is Button)
        {
            Button b = (Button)c;
            b.Visible = false;
            return;
        }
        else if (c is CheckBox)
        {
            CheckBox cb = (CheckBox)c;
            cb.Enabled = false;
            return;
        }
        else if (c is RadioButton)
        {
            RadioButton cb = (RadioButton)c;
            cb.Enabled = false;
            return;
        }
        else if (c is ComboBox)
        {
            ComboBox comB = (ComboBox)c;
            comB.Enabled = false;
            return;
        }
        else if (c is ToolStrip)
        {
            ToolStrip tb = (ToolStrip)c;
            tb.Visible = false;
            return;
        }
        else if (c is Panel)
        {
            Panel tb = (Panel)c;
            foreach (Control conTmp in tb.Controls)
            {
                BlockControl(conTmp);
            }
            return;
        }
    }

    private ListViewItem MessageDtoToListViewItem(KMessageDto message)
    {
        var itemList = new ListViewItem(message.AlarmDateTime.ToString());
        itemList.Name = message.KMessageId.ToString();
        itemList.SubItems.Add(message.UserFullName);
        itemList.SubItems.Add(message.AlarmActivated.ToString());
        itemList.SubItems.Add(KntConst.AlarmType[message.AlarmType]);
        itemList.SubItems.Add(message.AlarmMinutes.ToString());
        itemList.SubItems.Add(KntConst.NotificationType[message.NotificationType]);
        itemList.SubItems.Add(message.Comment.ToString());
        return itemList;
    }

    private ListViewItem NoteTaskDtoToListViewItem(NoteTaskDto task)
    {
        //var itemList = new ListViewItem(task.UserFullName);
        //itemList.Name = task.NoteTaskId.ToString();
        //itemList.SubItems.Add(task.Priority.ToString());
        //itemList.SubItems.Add(task.Resolved.ToString());
        //itemList.SubItems.Add(task.StartDate.ToString());
        //itemList.SubItems.Add(task.EndDate.ToString());
        //itemList.SubItems.Add(task.EstimatedTime.ToString());
        //itemList.SubItems.Add(task.SpentTime.ToString());
        //itemList.SubItems.Add(task.DifficultyLevel.ToString());
        //itemList.SubItems.Add(task.ExpectedStartDate.ToString());
        //itemList.SubItems.Add(task.ExpectedEndDate.ToString());
        //return itemList;

        var itemList = new ListViewItem(task.Priority.ToString());
        itemList.Name = task.NoteTaskId.ToString();
        // Without a topic, the first line of its description.
        itemList.SubItems.Add(task.GetTopic());
        itemList.SubItems.Add(task.Resolved.ToString());
        itemList.SubItems.Add(task.StartDate.ToString());
        itemList.SubItems.Add(task.EndDate.ToString());
        itemList.SubItems.Add(task.EstimatedTime.ToString());
        itemList.SubItems.Add(task.SpentTime.ToString());
        itemList.SubItems.Add(task.DifficultyLevel.ToString());
        itemList.SubItems.Add(task.ExpectedStartDate.ToString());
        itemList.SubItems.Add(task.ExpectedEndDate.ToString());
        itemList.SubItems.Add(task.UserFullName.ToString());
        return itemList;

    }

    private ListViewItem ResourceDtoToListViewItem(ResourceDto resource)
    {
        var itemList = new ListViewItem(resource.Order.ToString());
        itemList.Name = resource.ResourceId.ToString();
        itemList.SubItems.Add(resource.NameOut);
        itemList.SubItems.Add(resource.FileType);
        return itemList;
    }

    // Note: buttonEditMarkdown/buttonViewHtml/buttonNavigate are intentionally left alone here -
    // their Enabled flag doubles as a mode proxy read from several other places (InsertLinkSelectedResource,
    // TextSearch, InsertTemplate, ...), so this method must not repurpose it for the lock state.
    // Mode switching while locked is instead rejected inside each button's own Click handler.
    private const string LockedTitleIndicator = " \U0001F512 Locked";

    private void ApplyDescriptionLockUI(bool locked)
    {
        // In embedded mode (e.g. the note shown inside KNoteManagement, EditMode == false) the
        // description control must stay read-only regardless of the note's own DescriptionBlocked
        // flag - otherwise this method (re-run on every ModelToControls()/RefreshViewOnlyRequiredCtrl())
        // would unlock it again as soon as an unlocked note is loaded.
        kntEditView.ContentLocked = locked || !_ctrl.EditMode;
        toolDescription.Enabled = !locked;
        buttonInsertLink.Enabled = !locked;
        buttonInsertTemplate.Enabled = !locked;
        buttonAddTaskSelectedText.Enabled = !locked;

        // RefreshFolderAndRepositoryDisplayAsync() resets Text to its base form on every
        // ModelToControls() run, before this method is called - so this only ever adds/removes
        // the suffix once, regardless of how many times it runs.
        if (locked && !Text.EndsWith(LockedTitleIndicator))
            Text += LockedTitleIndicator;
        else if (!locked && Text.EndsWith(LockedTitleIndicator))
            Text = Text.Substring(0, Text.Length - LockedTitleIndicator.Length);
    }

    private void EnableHtmlView()
    {
        buttonEditMarkdown.Enabled = true;
        buttonViewHtml.Enabled = false;
        buttonNavigate.Enabled = true;
        if (_ctrl.EditMode)
        {
            toolDescription.Visible = true;
            toolDescriptionHtml.Visible = true;
            toolDescriptionMarkdown.Visible = false;
        }
        kntEditView.BorderStyle = BorderStyle.None;
    }

    private void EnableMarkdownView()
    {
        buttonEditMarkdown.Enabled = false;
        buttonViewHtml.Enabled = true;
        buttonNavigate.Enabled = true;
        if (_ctrl.EditMode)
        {
            toolDescription.Visible = true;
            toolDescriptionHtml.Visible = false;
            toolDescriptionMarkdown.Visible = true;
        }
        kntEditView.BorderStyle = BorderStyle.None;
    }

    private void EnableNavigationView()
    {
        buttonEditMarkdown.Enabled = true;
        buttonViewHtml.Enabled = true;
        buttonNavigate.Enabled = false;
        if (_ctrl.EditMode)
        {
            toolDescription.Visible = false;
        }
        kntEditView.BorderStyle = BorderStyle.FixedSingle;
    }

    private void EditAlarm()
    {
        if (listViewAlarms.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoAlertSelected, KntConst.AppName);
            return;
        }
        var messageId = Guid.Parse(listViewAlarms.SelectedItems[0].Name);
        var message = _ctrl.EditMessage(messageId);
        if (message != null)
        {
            UpdateMessage(message);
            MarkUnsaved();
        }
    }

    private void UpdateMessage(KMessageDto message)
    {
        var item = listViewAlarms.Items[message.KMessageId.ToString()];
        // SubItems[1] (User) is left untouched, same as before this reorder - it was never patched
        // here (not editable via the message/alarm editor).
        item.Text = message.AlarmDateTime.ToString();
        item.SubItems[2].Text = message.AlarmActivated.ToString();
        item.SubItems[3].Text = KntConst.AlarmType[message.AlarmType];
        item.SubItems[4].Text = message.AlarmMinutes.ToString();
        item.SubItems[5].Text = KntConst.NotificationType[message.NotificationType];
        item.SubItems[6].Text = message.Comment.ToString();
    }

    private async void EditTask()
    {
        if (listViewTasks.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoTaskSelected2, KntConst.AppName);
            return;
        }
        var idTask = Guid.Parse(listViewTasks.SelectedItems[0].Name);
        var task = _ctrl.EditTask(idTask);
        if (task != null)
        {
            MarkUnsaved();
            await UpdateTask(task);
        }
    }

    private async Task UpdateTask(NoteTaskDto task)
    {
        var item = listViewTasks.Items[task.NoteTaskId.ToString()];
        item.SubItems[0].Text = task.Priority.ToString();
        item.SubItems[1].Text = task.GetTopic();
        item.SubItems[2].Text = task.Resolved.ToString();
        item.SubItems[3].Text = task.StartDate.ToString();
        item.SubItems[4].Text = task.EndDate.ToString();
        item.SubItems[5].Text = task.EstimatedTime.ToString();
        item.SubItems[6].Text = task.SpentTime.ToString();
        item.SubItems[7].Text = task.DifficultyLevel.ToString();
        item.SubItems[8].Text = task.ExpectedStartDate.ToString();
        item.SubItems[9].Text = task.ExpectedEndDate.ToString();
        item.SubItems[10].Text = task.UserFullName.ToString();
        listViewTasks.Scrollable = true;

        ListViewSelectionHelper.SelectByKey(listViewTasks, task.NoteTaskId.ToString(), _tasksSorter);
        await UpdateTaskDescription(task.Description);
    }

    private async Task EditResource()
    {
        if (_selectedResource == null)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoResourceSelected, KntConst.AppName);
            return;
        }
        var idResource = _selectedResource.ResourceId;
        var resource = await _ctrl.EditResource(idResource);
        if (resource != null)
        {
            _selectedResource = resource;
            UpdateResource(resource);
            MarkUnsaved();
        }
    }

    private void EditNoteAttribute()
    {
        if (listViewAttributes.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.KAttributesManage_ThereIsNoAttributeSelected, KntConst.AppName);
            return;
        }
        var idAttribute = Guid.Parse(listViewAttributes.SelectedItems[0].Name);
        var noteAttribute = _ctrl.Model.KAttributesDto.Where(_ => _.NoteKAttributeId == idAttribute).SingleOrDefault();
        var noteAttributeEdited = _ctrl.EditAttribute(noteAttribute);
        if (noteAttributeEdited != null)
        {
            // Refrescar listView
            UpdateNoteAttribute(noteAttributeEdited);
            MarkUnsaved();
        }
    }

    private async Task<ResourceDto> AddResource()
    {
        var resource = await _ctrl.NewResource();
        if (resource != null)
        {
            AddItemToListViewResources(resource);
        }
        return resource;
    }

    private ResourceDto AddResourceFromClipboard()
    {
        var resource = _ctrl.NewResourceFromClipboard();
        if (resource != null)
        {
            AddItemToListViewResources(resource);
        }
        return resource;
    }

    private ResourceDto AddResourceFromFile(string filePath)
    {
        var resource = _ctrl.NewResourceFromFile(filePath);
        if (resource != null)
        {
            AddItemToListViewResources(resource);
        }
        return resource;
    }

    private void Content_DragEnter(object sender, DragEventArgs e)
    {
        // ConfigureEmbededMode() (e.g. the note shown inside KNoteManagement) sets EditMode = false
        // and makes the description read-only - dropping a file there would silently attach a
        // resource nobody could reference into the text, so reject the drop outright. Same reasoning
        // applies when the note itself is locked for editing.
        var allowDrop = _ctrl.EditMode && !_ctrl.Model.GetContentTypeExt().DescriptionBlocked && e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effect = allowDrop ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void Content_DragDrop(object sender, DragEventArgs e)
    {
        if (!_ctrl.EditMode || _ctrl.Model.GetContentTypeExt().DescriptionBlocked || !e.Data.GetDataPresent(DataFormats.FileDrop))
            return;

        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        for (int i = 0; i < files.Length; i++)
        {
            var resource = AddResourceFromFile(files[i]);
            if (resource != null)
                InsertLinkSelectedResource(prependSeparator: i > 0);
        }
    }

    private void AddItemToListViewResources(ResourceDto resource)
    {
        // Only for a resource added in the editor (the three Add* above): not saved until the note is.
        MarkUnsaved();
        listViewResources.Items.Add(ResourceDtoToListViewItem(resource));
        _selectedResource = resource;
        ListViewSelectionHelper.SelectByKey(listViewResources, resource.ResourceId.ToString(), _resourcesSorter);
    }

    private void InsertLinkSelectedResource(bool prependSeparator = false)
    {
        // Reached both from toolbar buttons (already disabled while locked) and from
        // Content_DragDrop (a drag&drop is not gated by any button's Enabled state).
        if (_ctrl.Model.GetContentTypeExt().DescriptionBlocked)
        {
            ShowInfo(WinTexts.NoteEditor_ThisNoteIsLockedAndCannot);
            return;
        }

        // If navigate mode then msgbox and return
        if (!buttonNavigate.Enabled)
        {
            _ctrl.ShowMessage(WinTexts.NoteEditor_CannotInsertAResourceIntoThe, KntConst.AppName);
            return;
        }

        var tmpFile = _ctrl.Service.Notes.UtilGetResourceFileUrl(_selectedResource.Container, _selectedResource.Name);
        // The title, made safe for the link: a description may have quotes or brackets.
        var title = ResourceDescriptionRules.ForLink(_selectedResource.GetTitle());
        var fileName = ResourceDescriptionRules.ForLink(_selectedResource.NameOut);

        tabNoteData.SelectedIndex = 0;

        if (!buttonViewHtml.Enabled)
        {
            string strLink = (_selectedResource.FileType.Contains("image")) ?
                $"<img src='{tmpFile}' alt='{title}'/>" :
                $"<a href='{tmpFile}' target='_blank'>{fileName}</a>";
            kntEditView.HtmlContentControl.SelectedHtml = strLink;
            kntEditView.HtmlContentControl.Focus();
        }
        else
        {
            string strLink = (_selectedResource.FileType.Contains("image")) ?
                $"![alt text]({tmpFile} '{title}')" : $"[{fileName}]({tmpFile} '{title}')";
            // Dropping several files at once inserts them one after another at the same caret
            // position (each insertion advances it) - a blank line between them (not just after
            // the first) keeps the list readable instead of running the links together. A plain
            // "\n" is not enough here: a WinForms TextBox only renders a line break for "\r\n".
            if (prependSeparator)
                strLink = "\r\n\r\n" + strLink;
            var selStart = kntEditView.MarkdownContentControl.SelectionStart;
            kntEditView.MarkdownContentControl.Text = kntEditView.MarkdownContentControl.Text.Insert(selStart, strLink);
            kntEditView.MarkdownContentControl.SelectionStart = selStart + strLink.Length;
            kntEditView.MarkdownContentControl.BeginInvoke(new Action(() => kntEditView.MarkdownContentControl.ScrollToCaret()));
        }
    }

    private void TextSearch()
    {
        // If navigate mode then msgbox and return
        if (!buttonNavigate.Enabled)
        {
            _ctrl.ShowMessage(WinTexts.NoteEditor_CannotSearchTextWhenEditingMode, KntConst.AppName);
            return;
        }

        // Context for new search
        _textSearch = "";
        _indexTextSearch = 0;

        var listVars = new List<ReadVarItem> {new ReadVarItem
        {
            Label = WinTexts.NoteEditor_TextForSearch,
            VarIdent = "textSearch",
            VarValue = "",
            VarNewValueText = ""
        }};

        // Form for capture text to search
        var formReadVar = new ReadVarForm(listVars);

        formReadVar.Text = WinTexts.NoteEditor_SearchForTextInTheNote;
        formReadVar.Width = formReadVar.LogicalToDeviceUnits(500);   // its height is the one of its rows

        var result = formReadVar.ShowDialog();

        if (result == DialogResult.Cancel)
            return;
        else
            _textSearch = listVars[0].VarNewValueText;

        if (string.IsNullOrEmpty(_textSearch))
        {
            _ctrl.ShowMessage(WinTexts.NoteEditor_PleaseInsertTextForFind, KntConst.AppName);
            return;
        }

        DoTextSearch();
    }

    private void TextSearchNext()
    {
        // If navigate mode then msgbox and return
        if (!buttonNavigate.Enabled)
        {
            _ctrl.ShowMessage(WinTexts.NoteEditor_CannotSearchTextWhenEditingMode, KntConst.AppName);
            return;
        }

        if (string.IsNullOrEmpty(_textSearch))
        {
            _ctrl.ShowMessage(WinTexts.NoteEditor_YouHaveNotEnteredTextTo, KntConst.AppName);
            return;
        }

        DoTextSearch();
    }

    private void DoTextSearch()
    {
        string text = kntEditView.MarkdownContentControl.Text;
        var _indexTextSearchNew = text.IndexOf(_textSearch, _indexTextSearch, StringComparison.CurrentCultureIgnoreCase);

        if (_indexTextSearchNew != -1)
        {
            // Seleccionar la subcadena encontrada en textBox1
            kntEditView.MarkdownContentControl.Focus();
            kntEditView.MarkdownContentControl.SelectionStart = _indexTextSearchNew;
            kntEditView.MarkdownContentControl.SelectionLength = _textSearch.Length;
            kntEditView.MarkdownContentControl.BeginInvoke(new Action(() => kntEditView.MarkdownContentControl.ScrollToCaret()));
        }
        else
        {
            _ctrl.ShowMessage(WinTexts.NoteEditor_SearchTextNotFound, KntConst.AppName);
        }

        _indexTextSearch = _indexTextSearchNew + _textSearch.Length;
    }

    private async Task InsertTemplate()
    {
        if (_ctrl.Model.GetContentTypeExt().DescriptionBlocked)
        {
            ShowInfo(WinTexts.NoteEditor_ThisNoteIsLockedAndCannot);
            return;
        }

        // If navigate mode then msgbox and return
        if (!buttonNavigate.Enabled)
        {
            _ctrl.ShowMessage(WinTexts.NoteEditor_CannotInsertATemplateIntoThe, KntConst.AppName);
            return;
        }

        var noteTemplate = (await _ctrl.GetCatalogTemplate());
        if (noteTemplate == null || string.IsNullOrEmpty(noteTemplate.Description))
            return;

        tabNoteData.SelectedIndex = 0;

        if (!buttonViewHtml.Enabled)
        {
            kntEditView.HtmlContentControl.SelectedHtml = noteTemplate.Description;
            kntEditView.HtmlContentControl.Focus();
        }
        else
        {
            var selStart = kntEditView.MarkdownContentControl.SelectionStart;
            kntEditView.MarkdownContentControl.Text = kntEditView.MarkdownContentControl.Text.Insert(selStart, noteTemplate.Description);
            kntEditView.MarkdownContentControl.Focus();
            kntEditView.MarkdownContentControl.SelectionStart = selStart + noteTemplate.Description.Length;
            kntEditView.MarkdownContentControl.BeginInvoke(new Action(() => kntEditView.MarkdownContentControl.ScrollToCaret()));
        }
    }

    // KNote Atlas, stage 2 (2.1b2): the text selected in the text of a document of the note (DocumentTextForm), copied to the
    // description where its cursor is, in its own paragraph; from the navigation view, the Markdown editor is opened first. The note
    // is saved as always. Null if done, or why not.
    private string InsertTextInDescription(string selected)
    {
        if (!_ctrl.EditMode)
            return WinTexts.NoteEditor_TheNoteIsOpenToRead;
        if (_ctrl.Model.GetContentTypeExt().DescriptionBlocked)
            return WinTexts.NoteEditor_ThisNoteIsLockedAndCannot;
        var text = DocumentTexts.ForDescription(selected);
        if (text.Length == 0)
            return DocumentTexts.SelectTextFirst;

        if (!buttonNavigate.Enabled)
            buttonEditMarkdown_Click(this, EventArgs.Empty);
        tabNoteData.SelectedIndex = 0;

        if (!buttonViewHtml.Enabled)
            kntEditView.HtmlContentControl.SelectedHtml =
                string.Join("", text.Split("\n\n").Select(p => $"<p>{System.Net.WebUtility.HtmlEncode(p).Replace("\n", "<br>")}</p>"));
        else
        {
            var box = kntEditView.MarkdownContentControl;
            var (newText, caret) = DocumentTexts.InsertBlock(box.Text, box.SelectionStart + box.SelectionLength, text, Environment.NewLine);
            box.Text = newText;
            box.SelectionStart = caret;
            box.BeginInvoke(new Action(() => box.ScrollToCaret()));
        }
        return null;
    }

    private async Task InsertCode()
    {
        var codeTemplate = (await _ctrl.GetCatalogCode());
        
        if (codeTemplate == null || string.IsNullOrEmpty(codeTemplate.Script))
            return;

        tabNoteData.SelectedIndex = 5;

        var ct = codeTemplate.GetContentTypeExt();
        SetScriptTypeCombo(ct?.ForScript);

        var selStart = textScriptCode.SelectionStart;
        textScriptCode.Text = textScriptCode.Text.Insert(selStart, codeTemplate.Script);
        textScriptCode.SelectionStart = selStart + codeTemplate.Script.Length;
        textScriptCode.BeginInvoke(new Action(() => textScriptCode.ScrollToCaret()));
    }

    private async void ExecKNoteAssistant()
    {
        ProgressBarOn();
        await ControlsToModelAsync();
        await _ctrl.ExecKNoteAssistant();
        RefreshView();
        ProgressBarOff();
    }

    private void UpdateResource(ResourceDto resource)
    {
        var item = listViewResources.Items[resource.ResourceId.ToString()];
        item.Text = resource.Order.ToString();
        item.SubItems[1].Text = resource.NameOut;
        item.SubItems[2].Text = resource.FileType;
        ListViewSelectionHelper.SelectByKey(listViewResources, resource.ResourceId.ToString(), _resourcesSorter);
        UpdatePreviewResource(resource);
    }

    private void UpdateNoteAttribute(NoteKAttributeDto noteAttribute)
    {
        var item = listViewAttributes.Items[noteAttribute.NoteKAttributeId.ToString()];
        // item.Text (column 0, Order) is left untouched - editing a note attribute's Value never
        // changes its defined Order, and this list has no interactive sort to reapply (see
        // ModelToControlsAttributes), so the row's position never needs to move.
        item.SubItems[1].Text = noteAttribute.Name;
        item.SubItems[2].Text = noteAttribute.Value;
        ListViewSelectionHelper.SelectByKey(listViewAttributes, noteAttribute.NoteKAttributeId.ToString());
    }

    private bool OpenCitedNote(string url) => NoteCitations.TryOpen(url, this, _ctrl.Store, _ctrl.Service, message => ShowInfo(message));

    private async Task UpdateTaskDescription(string description)
    {
        kntEditViewTask.SetMarkdownContent(_ctrl.Service?.Notes.UtilUpdateResourceInDescriptionForRead(description, true));
        var htmlContent = _ctrl.Service.Notes.UtilMarkdownToHtml(kntEditViewTask.MarkdownText.Replace(_ctrl.Service.RepositoryRef.ResourcesContainerRootUrl, KntConst.VirtualHostNameToFolderMapping));
        await kntEditViewTask.SetVirtualHostNameToFolderMapping(_ctrl.Service.RepositoryRef.ResourcesContainerRootPath);
        await kntEditViewTask.ShowNavigationContent(NoteCitationLinker.LinkForDesktop(htmlContent, _ctrl.Service.RepositoryRef?.CitationMark) + _ctrl.Store.KNoteWebViewStyle);
    }

    private async Task AddTaskFromSelectedText()
    {
        if (_ctrl.Model.GetContentTypeExt().DescriptionBlocked)
        {
            ShowInfo(WinTexts.NoteEditor_ThisNoteIsLockedAndCannot);
            return;
        }

        var selText = kntEditView.MarkdownContentControl.SelectedText;
        if (!string.IsNullOrEmpty(selText))
        {
            selText = _ctrl.Service?.Notes.UtilUpdateResourceInDescriptionForWrite(selText, true);
        }
        var taskSaved = await AddTask(selText);
        if (taskSaved)
        {
            // Remove selected text
            var selStart = kntEditView.MarkdownContentControl.SelectionStart;
            kntEditView.MarkdownContentControl.Text = kntEditView.MarkdownContentControl.Text.Remove(selStart, kntEditView.MarkdownContentControl.SelectedText.Length);
            kntEditView.MarkdownContentControl.Focus();
            kntEditView.MarkdownContentControl.SelectionStart = selStart;
        }
    }

    private async Task<bool> AddTask(string defaultDescription = "")
    {
        NoteTaskDto task = await _ctrl.NewTask(defaultDescription, listViewTasks.Items.Count);
        if (task != null)
        {
            MarkUnsaved();
            listViewTasks.Items.Add(NoteTaskDtoToListViewItem(task));
            ListViewSelectionHelper.SelectByKey(listViewTasks, task.NoteTaskId.ToString(), _tasksSorter);
            await UpdateTaskDescription(task.Description);
            return true;
        }
        return false;
    }

    private async Task ResourceDelete()
    {
        if (listViewResources.SelectedItems.Count == 0)
        {
            KntMessageBox.Show(WinTexts.NoteEditor_ThereIsNoTaskSelected, KntConst.AppName);
            return;
        }
        var delRes = listViewResources.SelectedItems[0].Name;
        var res = _ctrl.DeleteResource(Guid.Parse(delRes));
        if (res)
        {
            MarkUnsaved();
            listViewResources.Items[delRes].Remove();
            _selectedResource = null;
            await webViewResource.ClearWebView();
            webViewResource.Visible = false;
            panelPreview.Visible = true;
            textDescriptionResource.Text = "";
            if (listViewResources.Items.Count > 0)
                ListViewSelectionHelper.SelectFirst(listViewResources, _resourcesSorter);
            else
            {
                await webViewResource.ShowNavigationContent("");
                webViewResource.Visible = true;
                panelPreview.Visible = false;
            }
        }
    }

    private void ProgressBarOn()
    {
        progressStatus.Visible = true;
        progressStatus.MarqueeAnimationSpeed = 40;
    }

    private void ProgressBarOff()
    {
        progressStatus.Visible = false;
        progressStatus.MarqueeAnimationSpeed = 0;
    }

    #endregion
}