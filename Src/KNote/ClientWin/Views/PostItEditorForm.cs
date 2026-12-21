using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;
using KNote.ClientWin.Utils;
using KntIcons;
using KNote.ClientWin.Resources;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace KNote.ClientWin.Views;

public partial class PostItEditorForm : KntForm, IViewPostItEditor<NoteDto>
{
    #region Private fields

    private readonly PostItEditorCtrl _ctrl;

    private int _leftPosition;
    private int _topPosition;
    private int _heightRedim;
    private int _widthRedim;

    private Guid _selectedFolderId;

    private readonly string _url;

    // picMenu sits on the caption (true) or floats over the navigation URL bar (false).
    private bool _menuOverCaption;

    // picMenu floats over the URL box (navigation mode in a window), and must follow it (see
    // PositionNavigationModePicMenu).
    private bool _menuOverUrlBox;

    #endregion

    #region Constructor

    public PostItEditorForm(PostItEditorCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();

        // Room for the caption, a few lines of text and the status bar with its resize grip. Also applies to
        // a saved size smaller than this, which grows when the PostIt is opened.
        MinimumSize = LogicalToDeviceUnits(new Size(360, 240));

        // kntEditView hosts a WebView2 control, which - unlike plain GDI-rendered siblings -
        // owns its own native child window and can end up painting over the menu/resize icons
        // regardless of their position in the Controls collection. Forcing them to the front
        // guarantees they stay visible on top of it.
        picMenu.BringToFront();
        picResize.BringToFront();

        // The note's HTML (made safe by Service.Notes.UtilMarkdownToHtml) doesn't need scripts: none runs there, only
        // the ones that draw its Mermaid diagrams (see KntDiagrams).
        kntEditView.ContentScriptsEnabled = false;
        kntEditView.RenderDiagrams = true;
        kntEditView.LinkHandler = url => NoteCitations.TryOpen(url, this, _ctrl.Store, _ctrl.Service, message => ShowInfo(message));

        // In navigation mode picMenu is placed from the URL box's bounds, first while this form is still being
        // built: the URL box keeps moving and growing afterwards (kntEditView finishes its own scaling later,
        // e.g. at 200%), so picMenu is placed again whenever it does.
        kntEditView.UrlBox.SizeChanged += (s, e) => RepositionNavigationModePicMenu();
        kntEditView.UrlBox.LocationChanged += (s, e) => RepositionNavigationModePicMenu();
        kntEditView.SizeChanged += (s, e) => RepositionNavigationModePicMenu();
        kntEditView.LocationChanged += (s, e) => RepositionNavigationModePicMenu();

        _ctrl = ctrl;

        // These lines are here to avoid the sensation of double visual refresh
        // when the posit is activated in navigation mode
        if (_ctrl.Model != null)
        {
            if (_ctrl.Model.GetContentTypeExt().ForDescription == "navigation")
            {
                _url = _ctrl.Store.KntTextUtils.ExtractUrlFromText(_ctrl.Model?.Description);
                ConfigurePostItView(true);
            }
            else
            {
                ConfigurePostItView(false);
            }
        }
        else
            ConfigurePostItView(false);

        // Drag & drop a file onto the post-it or its markdown editor uploads it as a resource.
        // Unlike NoteEditorForm there is no resource list to fall back on here, so Content_DragDrop
        // rejects the drop while in read-only "navigation" content (see ModelToControls) instead of
        // attaching a resource the user could never find again. HtmlContentControl (MSHTML) and
        // WebViewControl (WebView2) are intentionally left out - both manage OS drag&drop natively
        // on their own embedded surface, and we want that native behavior instead of intercepting it.
        foreach (Control dropTarget in new Control[] { this, kntEditView, kntEditView.MarkdownContentControl })
        {
            dropTarget.AllowDrop = true;
            dropTarget.DragEnter += Content_DragEnter;
            dropTarget.DragDrop += Content_DragDrop;
        }
    }

    #endregion

    #region IView interface

    public void HideView()
    {
        this.Hide();
    }

    public void ActivateView()
    {
        this.Show();
    }

    public Task RefreshFolderAndRepositoryDisplayAsync()
    {
        RefreshStatus();
        return Task.CompletedTask;
    }

    #endregion

    #region Form events handlers

    private void PostItEditorForm_Load(object sender, EventArgs e)
    {
        ModelToControlsPostIt(true, _ctrl.ForceAlwaysTop);
    }

    private async void PostItEditorForm_FormClosing(object sender, FormClosingEventArgs e)
    {
        if (!ViewFinalized)
        {
            bool savedOk;
            if (e.CloseReason == CloseReason.WindowsShutDown)
                savedOk = await _ctrl.SaveAndFinalize();
            else
                savedOk = await _ctrl.SaveAndHideAndFinalize();

            if (!savedOk)
                ShowInfo(WinTexts.PostItEditor_TheNoteCouldNotBeSaved);

            _ctrl.Finalize();
        }
    }

    private async void postItMenu_Click(object sender, EventArgs e)
    {
        ToolStripItem menuSel;
        menuSel = (ToolStripItem)sender;

        if (menuSel == menuHide)
        {
            await _ctrl.SaveAndHideAndFinalize();
        }
        else if (menuSel == menuSaveNow)
        {
            await _ctrl.SaveModel();
        }
        else if (menuSel == menuDelete)
        {
            await _ctrl.DeleteAndFinalize();
        }
        else if (menuSel == menuAlwaysFront)
        {
            AlwaysFront();
        }
        else if (menuSel == menuExtendedEdition)
        {
            await _ctrl.ExtendedNoteEdit();
        }
        else if (menuSel == menuPostItProperties)
        {
            PostItPropertiesEdit();
        }
        else if (menuSel == menuWindowsFormView)
        {
            WindowsFormView();
        }
        else if (menuSel == menuAddResolvedTask)
        {
            await _ctrl.FastTaskAndHide();
        }
        else if (menuSel == menuFastAlarm10m)
        {
            await _ctrl.FastAlarmAndHide("m", 10);
        }
        else if (menuSel == menuFastAlarm30m)
        {
            await _ctrl.FastAlarmAndHide("m", 30);
        }
        else if (menuSel == menuFastAlarm1h)
        {
            await _ctrl.FastAlarmAndHide("h", 1);
        }
        else if (menuSel == menuFastAlarm2h)
        {
            await _ctrl.FastAlarmAndHide("h", 2);
        }
        else if (menuSel == menuFastAlarm4h)
        {
            await _ctrl.FastAlarmAndHide("h", 4);
        }
        else if (menuSel == menuFastAlarm8h)
        {
            await _ctrl.FastAlarmAndHide("h", 8);
        }
        else if (menuSel == menuFastAlarm10h)
        {
            await _ctrl.FastAlarmAndHide("h", 10);
        }
        else if (menuSel == menuFastAlarm12h)
        {
            await _ctrl.FastAlarmAndHide("h", 12);
        }
        else if (menuSel == menuFastAlarm24h)
        {
            await _ctrl.FastAlarmAndHide("h", 24);
        }
        else if (menuSel == menuFastAlarm1week)
        {
            await _ctrl.FastAlarmAndHide("week", 1);
        }
        else if (menuSel == menuFastAlarm1month)
        {
            await _ctrl.FastAlarmAndHide("month", 1);
        }
        else if (menuSel == menuFastAlarm1year)
        {
            await _ctrl.FastAlarmAndHide("year", 1);
        }
    }

    private async void PostItEditorForm_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Control)
        {
            switch (e.KeyCode)
            {
                case Keys.S:
                    await _ctrl.SaveModel();
                    break;
                case Keys.Q:
                    await _ctrl.SaveAndHideAndFinalize();
                    break;
                case Keys.D:
                    await _ctrl.DeleteAndFinalize();
                    break;
                case Keys.F:
                    AlwaysFront();
                    break;
                case Keys.E:
                    await _ctrl.ExtendedNoteEdit();
                    break;
                case Keys.P:
                    PostItPropertiesEdit();
                    break;
                case Keys.W:
                    WindowsFormView();
                    break;
            }
        }
    }

    private void labelCaption_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _leftPosition = e.X;
            _topPosition = e.Y;
        }
    }

    private void labelCaption_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            this.Left = this.Left - (_leftPosition - e.X);
            this.Top = this.Top - (_topPosition - e.Y);
        }
    }

    private void picResize_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _heightRedim = e.Y;
            _widthRedim = e.X;
        }
    }

    private void picResize_MouseMove(object sender, MouseEventArgs e)
    {
        try
        {
            int widthTmp = this.Width;
            int heightTmp = this.Height;
            if (e.Button == MouseButtons.Left)
            {
                widthTmp = widthTmp - (_widthRedim - e.X);
                heightTmp = heightTmp - (_heightRedim - e.Y);
                this.Width = widthTmp;
                this.Height = heightTmp;
                DrawFormBorder();
            }
        }
        catch { }
    }

    private void picMenu_MouseUp(object sender, MouseEventArgs e)
    {
        menuPostIt.Show(picMenu, new Point(e.X, e.Y));
    }

    private void PostItEditorForm_Paint(object sender, PaintEventArgs e)
    {
        DrawFormBorder();
    }

    private async void labelCaption_DoubleClick(object sender, EventArgs e)
    {
        await _ctrl.ExtendedNoteEdit();
    }

    private void labelStatus_DoubleClick(object sender, EventArgs e)
    {
        var tmpTopMost = TopMost;
        TopMost = false;
        Refresh();

        var folder = _ctrl.GetFolder(_selectedFolderId);
        if (folder != null)
        {
            _selectedFolderId = folder.FolderId;
            _ctrl.Model.FolderDto = folder.GetSimpleDto<FolderDto>();
            RefreshStatus();
        }

        TopMost = tmpTopMost;
    }

    #endregion

    #region Private Methods

    private const string LockedCaptionIndicator = " \U0001F512 Locked";

    protected override async void ModelToControls()
    {
        if (_ctrl.Model is null)
            return;

        var ct = _ctrl.Model.GetContentTypeExt();
        kntEditView.ContentLocked = ct.DescriptionBlocked;

        labelCaption.Text = _ctrl.Model.Topic + (ct.DescriptionBlocked ? LockedCaptionIndicator : "");
        RefreshStatus();
        _selectedFolderId = _ctrl.Model.FolderId;

        kntEditView.SetMarkdownContent(_ctrl.Service?.Notes.UtilUpdateResourceInDescriptionForRead(_ctrl.Model?.Description, true));
        kntEditView.MarkdownContentControl.SelectionStart = 0;

        if (ct.ForDescription == "html")
        {
            Text = KntConst.AppName + WinTexts.PostItEditor_HtmlEditor;
            // The HTML editor (Internet Explorer's engine) gets the description made safe.
            kntEditView.ShowHtmlContent(_ctrl.Service.Notes.UtilSanitizeHtml(kntEditView.MarkdownText));
            kntEditView.BorderStyle = BorderStyle.None;
            kntEditView.HtmlContentControl.BorderStyle = BorderStyle.None;
            kntEditView.HtmlContentControl.ToolbarVisible = false;
            kntEditView.HtmlContentControl.Focus();
        }
        else if (ct.ForDescription == "navigation")
        {
            Text = KntConst.AppName + WinTexts.PostItEditor_WebView;
            if (!string.IsNullOrEmpty(kntEditView.MarkdownText))
            {
                if (!string.IsNullOrEmpty(_url))
                {
                    menuWindowsFormView.Checked = true;
                    await kntEditView.ShowNavigationUrlContent(_url);
                    Text += " - " + _ctrl.Model?.Topic;
                }
                else
                {
                    kntEditView.TextUrl = "";
                    var htmlContent = _ctrl.Service.Notes.UtilMarkdownToHtml(kntEditView.MarkdownText.Replace(_ctrl.Service.RepositoryRef.ResourcesContainerRootUrl, KntConst.VirtualHostNameToFolderMapping));
                    await kntEditView.SetVirtualHostNameToFolderMapping(_ctrl.Service.RepositoryRef.ResourcesContainerRootPath);
                    await kntEditView.ShowNavigationContent(NoteCitationLinker.LinkForDesktop(htmlContent, _ctrl.Service.RepositoryRef?.CitationMark) + _ctrl.Store.KNoteWebViewStyle);
                }
            }
            kntEditView.BorderStyle = BorderStyle.None;
            kntEditView.WebViewControl.Focus();
        }
        else
        {
            Text = KntConst.AppName + WinTexts.PostItEditor_MarkdownEditor;
            kntEditView.ShowMarkdownContent();
            kntEditView.BorderStyle = BorderStyle.None;
            kntEditView.MarkdownContentControl.BorderStyle = BorderStyle.None;
            kntEditView.MarkdownContentControl.Focus();
        }
    }

    // WindowPostIt is only null while PostItEditorCtrl.LoadModelById hasn't completed (or failed).
    private void ModelToControlsPostIt(bool updateSizeAndLocation = true, bool forceAlwaysTop = false)
    {
        if (_ctrl.Model is null || _ctrl.WindowPostIt is null)
            return;

        kntEditView.StatusInfoBackcolor = _ctrl.WindowPostIt.NoteColor;

        if (_ctrl.Model.GetContentTypeExt().ForDescription == "markdown")
        {
            FontStyle style = new FontStyle();
            if (_ctrl.WindowPostIt.FontBold)
                style = FontStyle.Bold;
            if (_ctrl.WindowPostIt.FontItalic)
                style = style | FontStyle.Italic;
            if (_ctrl.WindowPostIt.FontUnderline)
                style = style | FontStyle.Underline;
            if (_ctrl.WindowPostIt.FontStrikethru)
                style = style | FontStyle.Strikeout;
            Font font = new Font(_ctrl.WindowPostIt.FontName, _ctrl.WindowPostIt.FontSize, style);
            kntEditView.MarkdownContentControl.Font = font;
            kntEditView.MarkdownContentControl.BackColor = ColorTranslator.FromHtml(_ctrl.WindowPostIt.NoteColor);
            kntEditView.MarkdownContentControl.ForeColor = ColorTranslator.FromHtml(_ctrl.WindowPostIt.TextNoteColor);
            kntEditView.MarkdownContentControl.Visible = true;
        }

        if (updateSizeAndLocation)
        {
            // The saved position can be off every current screen (monitor or Windows scale changed).
            var window = _ctrl.WindowPostIt;
            var bounds = WindowPlacement.EnsureVisible(new Rectangle(window.PosX, window.PosY, window.Width, window.Height));
            window.PosX = bounds.X;
            window.PosY = bounds.Y;
            window.Width = bounds.Width;
            window.Height = bounds.Height;

            this.Location = bounds.Location;
            this.Size = bounds.Size;

            if (forceAlwaysTop)
                _ctrl.WindowPostIt.AlwaysOnTop = true;
            this.TopMost = menuAlwaysFront.Checked = _ctrl.WindowPostIt.AlwaysOnTop;
        }

        labelCaption.BackColor = ColorTranslator.FromHtml(_ctrl.WindowPostIt.TitleColor);
        labelCaption.ForeColor = ColorTranslator.FromHtml(_ctrl.WindowPostIt.TextTitleColor);
        BackColor = ColorTranslator.FromHtml(_ctrl.WindowPostIt.NoteColor);
        labelStatus.BackColor = ColorTranslator.FromHtml(_ctrl.WindowPostIt.NoteColor);

        // The caption icon is a yellow picked for the title color, the resize grip follows the note's text
        // color: both stay visible on any Post-It colors.
        SetMenuIcon();
        picResize.SetKntIcon(KntIcon.ResizeGrip, 20,ColorTranslator.FromHtml(_ctrl.WindowPostIt.TextNoteColor));
    }

    protected override void ControlsToModel()
    {
        if (_ctrl.Model is null)
            return;

        if (!_ctrl.Model.GetContentTypeExt().DescriptionBlocked)
        {
            if (_ctrl.Model.GetContentTypeExt().ForDescription == "html")
                _ctrl.Model.Description = _ctrl.Service?.Notes.UtilUpdateResourceInDescriptionForWrite(kntEditView.BodyHtml, true);
            else
                _ctrl.Model.Description = _ctrl.Service?.Notes.UtilUpdateResourceInDescriptionForWrite(kntEditView.MarkdownText, true);
        }

        // Topic is deliberately not read back from labelCaption: it's a display-only mirror of
        // Model.Topic that may carry the lock indicator suffix.
        _ctrl.Model.FolderId = _selectedFolderId;

        ControlsToModelPostIt();
    }

    private void ControlsToModelPostIt()
    {
        if (_ctrl.WindowPostIt is null)
            return;

        // Top and Left are shifted to -32000 when the post - it in navigation mode is minimized.
        // So we need to prevent those incorrect values ​​from being saved.
        if (this.Top >= 0 && this.Left >= 0)
        {
            _ctrl.WindowPostIt.PosY = this.Top;
            _ctrl.WindowPostIt.PosX = this.Left;
            _ctrl.WindowPostIt.Width = this.Width;
            _ctrl.WindowPostIt.Height = this.Height;
        }

        _ctrl.WindowPostIt.AlwaysOnTop = menuAlwaysFront.Checked;
    }

    private void Content_DragEnter(object sender, DragEventArgs e)
    {
        e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void Content_DragDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return;

        var ct = _ctrl.Model.GetContentTypeExt();

        if (ct.DescriptionBlocked)
        {
            ShowInfo(WinTexts.NoteEditor_ThisNoteIsLockedAndCannot, KntConst.AppName);
            return;
        }

        // "navigation" content shows a read-only rendered URL/webpage - there is no caret to
        // insert a link into and, with no resource list in this window, an attached-but-unlinked
        // resource would be effectively invisible to the user.
        if (ct.ForDescription == "navigation")
        {
            ShowInfo(WinTexts.PostItEditor_SwitchThisPostItToEdit, KntConst.AppName);
            return;
        }

        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        for (int i = 0; i < files.Length; i++)
        {
            var resource = _ctrl.NewResourceFromFile(files[i]);
            if (resource != null)
                InsertResourceLink(resource, prependSeparator: i > 0);
        }
    }

    private void InsertResourceLink(ResourceDto resource, bool prependSeparator = false)
    {
        var tmpFile = _ctrl.Service.Notes.UtilGetResourceFileUrl(resource.Container, resource.Name);
        // The title, made safe for the link: a description may have quotes or brackets.
        var title = ResourceDescriptionRules.ForLink(resource.GetTitle());
        var fileName = ResourceDescriptionRules.ForLink(resource.NameOut);

        if (kntEditView.ContentType == "html")
        {
            string strLink = resource.FileType.Contains("image") ?
                $"<img src='{tmpFile}' alt='{title}'/>" :
                $"<a href='{tmpFile}' target='_blank'>{fileName}</a>";
            kntEditView.HtmlContentControl.SelectedHtml = strLink;
            kntEditView.HtmlContentControl.Focus();
        }
        else
        {
            string strLink = resource.FileType.Contains("image") ?
                $"![alt text]({tmpFile} '{title}')" : $"[{fileName}]({tmpFile} '{title}')";
            // Same rationale as NoteEditorForm.InsertLinkSelectedResource: several files dropped
            // at once insert one after another at the same caret, so a blank line between them
            // keeps the list readable.
            // A plain "\n" is not enough here: a WinForms TextBox only renders a line break for "\r\n".
            if (prependSeparator)
                strLink = "\r\n\r\n" + strLink;
            var selStart = kntEditView.MarkdownContentControl.SelectionStart;
            kntEditView.MarkdownContentControl.Text = kntEditView.MarkdownContentControl.Text.Insert(selStart, strLink);
            kntEditView.MarkdownContentControl.SelectionStart = selStart + strLink.Length;
            kntEditView.MarkdownContentControl.Focus();
        }
    }

    private void PostItPropertiesEdit()
    {
        var copyTopMost = TopMost;
        TopMost = false;
        var window = _ctrl.GetWindow();
        if (window != null)
        {
            _ctrl.WindowPostIt = window;
            ModelToControlsPostIt(false);
        }
        TopMost = copyTopMost;
    }

    private void WindowsFormView()
    {
        ConfigurePostItView(!menuWindowsFormView.Checked);
    }

    private void ConfigurePostItView(bool showInWindowsFormView)
    {
        // kntEditView is Dock=Fill and labelCaption is Dock=Top, so hiding/showing the caption
        // is enough for kntEditView to reclaim/give back that space - no manual Location/Size math.
        if (showInWindowsFormView)
        {
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.ControlBox = true;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.ShowInTaskbar = true;
            menuWindowsFormView.Checked = true;

            if (!string.IsNullOrEmpty(_url))
            {
                panelCaptionHeader.Visible = false;
                kntEditView.ShowNavigationTools = true;
                // panelCaptionHeader is hidden here, so panelContent.Padding.Top is what separates
                // the toolbar/URL bar from the form's top border - trimmed by 2px for this mode only.
                panelContent.Padding = new Padding(4, 2, 4, 4);
                panelForm.PerformLayout(); // force kntEditView's Dock=Fill bounds to resolve now

                _menuOverUrlBox = true;
                PositionNavigationModePicMenu();
            }
            else
            {
                panelCaptionHeader.Visible = true;
                panelContent.Padding = new Padding(4);
                PositionCaptionModePicMenu();
                kntEditView.ShowNavigationTools = false;
            }
        }
        else
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ControlBox = false;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            menuWindowsFormView.Checked = false;

            panelCaptionHeader.Visible = true;
            panelContent.Padding = new Padding(4);
            PositionCaptionModePicMenu();
            kntEditView.ShowNavigationTools = false;
        }

        kntEditView.ShowStatusInfo = false;
        kntEditView.MarkdownContentControl.ScrollBars = ScrollBars.None;
        // panelContent's padding already keeps the text off the post-it's borders.
        kntEditView.MarkdownContentPadding = Padding.Empty;

        kntEditView.NavigationStart += KntEditView_NavigationStart;
        kntEditView.NavigationEnd += KntEditView_NavigationEnd;
    }

    private void RepositionNavigationModePicMenu()
    {
        if (_menuOverUrlBox)
            PositionNavigationModePicMenu();
    }

    // Sizes picMenu to the URL box's height (as tall as the back/forward/reload buttons beside it) and floats it
    // as an overlay on top of the box's right edge, inside its border, instead of shrinking the box to make room
    // for it. It's then shrunk by ~20% around that same center point, so it doesn't fill the whole box.
    private void PositionNavigationModePicMenu()
    {
        var urlBox = kntEditView.UrlBox;

        // The URL box is nested inside kntEditView (itself inside panelContent), so its bounds aren't directly
        // relative to panelForm (picMenu's own parent) - convert via screen coordinates instead of assuming a
        // fixed nesting depth.
        Rectangle urlBoxBounds = panelForm.RectangleToClient(urlBox.RectangleToScreen(urlBox.ClientRectangle));

        int fullSize = urlBoxBounds.Height;
        int picMenuSize = (int)(fullSize * 0.8);
        int centerX = urlBoxBounds.Right - 2 - fullSize / 2;

        picMenu.Size = new Size(picMenuSize, picMenuSize);
        // Centered on the box: rounded from its exact middle, so an odd leftover pixel doesn't always go below.
        picMenu.Top = urlBoxBounds.Top + (int)Math.Round((fullSize - picMenuSize) / 2.0);
        picMenu.Left = centerX - picMenuSize / 2;
        // Same background as the URL box it overlays.
        picMenu.BackColor = urlBox.BackColor;
        picMenu.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top
            | System.Windows.Forms.AnchorStyles.Right));
        picMenu.BringToFront();
        _menuOverCaption = false;
        SetMenuIcon();
    }

    private void PositionCaptionModePicMenu()
    {
        _menuOverUrlBox = false;
        // Sized/positioned from labelCaption's own (AutoScale-tracked) height instead of a
        // hardcoded pixel value, so it stays correctly proportioned at any Windows scale factor -
        // mirrors the same approach already used for picMenu in navigation mode. Nearly the full
        // caption height: the Fluent glyph already carries its own inner margin.
        int iconSize = labelCaption.Height - LogicalToDeviceUnits(2);
        Point captionOrigin = panelForm.PointToClient(labelCaption.PointToScreen(Point.Empty));

        picMenu.Size = new Size(iconSize, iconSize);
        picMenu.Top = captionOrigin.Y + (labelCaption.Height - iconSize) / 2;
        picMenu.Left = captionOrigin.X + 3;
        picMenu.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top
            | System.Windows.Forms.AnchorStyles.Left));
        picMenu.BringToFront();
        _menuOverCaption = true;
        SetMenuIcon();
    }

    // picMenu's size follows the caption / URL bar height (see above), so its icon is drawn for that size.
    // Over the caption it takes the caption's background (picMenu is a sibling of the caption, not its child,
    // so it doesn't inherit it) and a yellow that stands out on any Post-It title color.
    private void SetMenuIcon()
    {
        int logicalSize = (int)Math.Round(picMenu.Height * 96.0 / DeviceDpi);
        if (logicalSize <= 0)
            return;
        Color? color = null;
        if (_menuOverCaption)
        {
            picMenu.BackColor = labelCaption.BackColor;
            color = PostItCaptionIcon.GetColor(labelCaption.BackColor);
        }
        picMenu.SetKntIcon(KntIcon.PostIt, logicalSize, color);
    }

    private void KntEditView_NavigationStart(object sender, EventArgs e)
    {
        progressStatus.Visible = true;        
        progressStatus.MarqueeAnimationSpeed = 40;
    }

    private void KntEditView_NavigationEnd(object sender, EventArgs e)
    {
        progressStatus.Visible = false;
        progressStatus.MarqueeAnimationSpeed = 0;
    }

    public void AlwaysFront()
    {
        menuAlwaysFront.Checked = !menuAlwaysFront.Checked;
        TopMost = menuAlwaysFront.Checked;
        // It is necessary set focus or select this form
        kntEditView.MarkdownContentControl.Focus();
    }

    private void DrawFormBorder()
    {
        if (menuWindowsFormView.Checked)
            return;

        Graphics grfx = this.CreateGraphics();
        Pen pn = new Pen(Color.Black);
        grfx.Clear(this.BackColor);
        grfx.DrawRectangle(pn, 0, 0, this.Width - 1, this.Height - 1);
    }

    private async void RefreshStatus()
    {
        var status = string.IsNullOrEmpty(_ctrl.Model.InternalTags) ? "" : $" - ({_ctrl.Model.InternalTags})";

        // Guid.Empty (no folder assigned yet) or no ServiceRef can never resolve to a real folder -
        // skip the round-trip instead of asking Store.GetKNoteFolerPath to look up "no folder" (same
        // reasoning as NoteEditorForm.RefreshFolderAndRepositoryDisplayAsync).
        var folderPath = _ctrl.ServiceRef == null || _ctrl.Model.FolderId == Guid.Empty
            ? string.Empty
            : await _ctrl.Store.GetKNoteFolerPath(_ctrl.ServiceRef, _ctrl.Model.FolderId);

        labelStatus.Text = $"{_ctrl.ServiceRef?.Name} >> [{folderPath}] {status}";
    }

    #endregion

    private void progressStatus_Click(object sender, EventArgs e)
    {
        progressStatus.Style = ProgressBarStyle.Marquee;
        
        if(progressStatus.MarqueeAnimationSpeed == 0)        
            progressStatus.MarqueeAnimationSpeed = 40;        
        else                
            progressStatus.MarqueeAnimationSpeed = 0;        

    }
}