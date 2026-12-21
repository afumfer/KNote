using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KntIcons;
using KntWebView;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The graph of a note (NoteGraphCtrl, KNote Atlas, stage 3b, B15): a window of its own, not modal, built here and not in the Designer. On
// top, «Suggested», «One more level», the zoom and what to know (how to read it, or why it couldn't be read); below, the drawing in a web
// view: a page with the scripts of the diagrams only (KntDiagrams.GraphPage), which posts the note clicked («open:n3») to open it in its
// editor. Ctrl + mouse wheel on the drawing also zooms it (kntRelationGraph.js). Each control of the header has its icon
// before its text (KntIcons).
public class NoteGraphForm : KntForm, IViewNoteGraph
{
    #region Private fields

    private static string Hint => WinTexts.NoteGraph_ClickANoteToOpenIt;

    private readonly NoteGraphCtrl _ctrl;
    private readonly KntEditView _graphView;
    private readonly CheckBox _suggested;
    private readonly Button _level;
    private readonly Button _zoomOut;
    private readonly Button _zoomIn;
    private readonly Button _fit;
    private readonly Panel _header;
    private readonly Label _status;
    private CoreWebView2 _core;
    private readonly ToolTip _toolTip = new();
    private bool _loading;

    #endregion

    #region Constructor

    public NoteGraphForm(NoteGraphCtrl ctrl)
    {
        _ctrl = ctrl;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(960, 680);
        MinimumSize = new Size(480, 360);
        ShowInTaskbar = true;

        // The header, without AutoSize (Docs/Dev/ClientWin-UI.md, «Escalado»): its height and the sizes of its controls are the ones at
        // 96 dpi, scaled once with the form; the buttons, as FooterButtons (wider in OnLoad if their text doesn't fit). Laid out from left
        // to right in LayoutHeader, with the sizes already scaled; the status takes what is left.
        _header = new Panel { Dock = DockStyle.Top, Height = 41 };
        _suggested = new CheckBox { Text = WinTexts.NoteGraph_Suggested, Checked = _ctrl.Suggested, AutoSize = false, Size = new Size(112, 29) };
        WithIcon(_suggested, KntIcon.Suggested);
        _suggested.CheckedChanged += async (s, e) => await ReloadAsync(() => _ctrl.SetSuggestedAsync(_suggested.Checked));
        // Created with the longest of its texts, which FitTexts measures.
        _level = FooterButtons.Create(WinTexts.NoteGraph_OneMoreLevel);
        WithIcon(_level, KntIcon.Add);
        _level.Click += async (s, e) => await ReloadAsync(_ctrl.ToggleLevelAsync);
        // The zoom as in the web app: icons only (what they do, in their tooltips), «Fit» between «Zoom out» and «Zoom in».
        _zoomOut = ZoomButton(KntIcon.ZoomOut, WinTexts.ReportPreviewForm_ButtonZoomOut, -1);
        _fit = ZoomButton(KntIcon.ZoomFit, WinTexts.NoteGraph_FitAsWideAsTheWindow, 0);
        _zoomIn = ZoomButton(KntIcon.ZoomIn, WinTexts.ReportPreviewForm_ButtonZoomIn, 1);
        _status = new Label
        {
            AutoSize = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = SystemColors.GrayText, Text = Hint
        };
        _header.Controls.AddRange([_suggested, _level, _zoomOut, _fit, _zoomIn, _status]);
        _header.Layout += (s, e) => LayoutHeader();

        _graphView = new KntEditView { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, ContentScriptsEnabled = true };

        Controls.Add(_graphView);
        Controls.Add(_header);
        ResumeLayout(true);
    }

    #endregion

    #region IViewNoteGraph implementation

    public override void RefreshView()
    {
        Text = _ctrl.Title;
        _level.Text = _ctrl.LevelText;
        _level.SetKntIcon(_ctrl.Levels == 1 ? KntIcon.Add : KntIcon.Remove);
        var status = _ctrl.Error ?? (string.IsNullOrEmpty(_ctrl.Graph?.SuggestedNotice) ? Hint : string.Format(WinTexts.NoteGraph_WithoutTheSuggestions, _ctrl.Graph.SuggestedNotice));
        _status.Text = status;
        _toolTip.SetToolTip(_status, status);
    }

    #endregion

    #region Form event handlers

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        FitSuggested();
        _header.PerformLayout();
        RefreshView();
    }

    // The web view starts when the window is shown, not inside its own callbacks.
    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await ShowGraphAsync();
    }

    protected override void OnUserClosing(FormClosingEventArgs e) => _ctrl.Finalize();

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (_core != null)
            _core.WebMessageReceived -= Core_WebMessageReceived;
        base.OnFormClosed(e);
    }

    #endregion

    #region Private methods

    // «Suggested» or «One more level»: read again and drawn again; one at a time.
    private async Task ReloadAsync(Func<Task<bool>> load)
    {
        if (_loading)
            return;
        _loading = true;
        _suggested.Enabled = _level.Enabled = false;
        using var wait = new WaitCursor();
        try
        {
            await load();
            if (IsDisposed)
                return;
            RefreshView();
            await ShowGraphAsync();
        }
        finally
        {
            _loading = false;
            if (!IsDisposed)
                _suggested.Enabled = _level.Enabled = true;
        }
    }

    // A square button with only its icon, 29 × 29 at 96 dpi (as high as the others), scaled with the form; step for ZoomAsync.
    private Button ZoomButton(KntIcon icon, string text, int step)
    {
        var button = new Button { Size = new Size(29, 29), UseVisualStyleBackColor = true, AccessibleName = text };
        button.SetKntIcon(icon);
        button.Click += async (s, e) => await ZoomAsync(step);
        _toolTip.SetToolTip(button, text);
        return button;
    }

    private static void WithIcon(ButtonBase control, KntIcon icon)
    {
        control.SetKntIcon(icon);
        control.TextImageRelation = TextImageRelation.ImageBeforeText;
    }

    // «Suggested», wider if its box, icon and text don't fit (as FooterButtons.FitTexts, once the form is scaled).
    private void FitSuggested()
    {
        var needed = LogicalToDeviceUnits(24) + _suggested.Image.Width + LogicalToDeviceUnits(4)
            + TextRenderer.MeasureText(_suggested.Text, _suggested.Font).Width + LogicalToDeviceUnits(6);
        if (_suggested.Width < needed)
            _suggested.Width = needed;
    }

    // From left to right, centred in the header's height, with the sizes already scaled; the status takes the rest of the width.
    private void LayoutHeader()
    {
        var gap = LogicalToDeviceUnits(8);
        var x = LogicalToDeviceUnits(8);
        foreach (Control control in new Control[] { _suggested, _level, _zoomOut, _fit, _zoomIn })
        {
            control.Location = new Point(x, (_header.ClientSize.Height - control.Height) / 2);
            x += control.Width + (control == _level || control == _zoomIn ? 2 * gap : gap / 4);
        }
        _status.Bounds = new Rectangle(x, 0, Math.Max(0, _header.ClientSize.Width - x - gap), _header.ClientSize.Height);
    }

    // The drawing bigger (1), smaller (-1) or as wide as the window (0), by kntRelationGraph.js. From the host, so the page's
    // Content-Security-Policy (no inline scripts) doesn't stop it.
    private async Task ZoomAsync(int step)
    {
        var core = _graphView.WebViewControl?.CoreWebView2;
        if (core == null)
            return;
        try
        {
            await core.ExecuteScriptAsync($"window.kntRelationGraph && window.kntRelationGraph.zoom(document, {step});");
        }
        catch (Exception ex)
        {
            _ctrl.Store.Logger?.LogError(ex, "The graph of a note could not be zoomed.");
        }
    }

    private async Task ShowGraphAsync()
    {
        try
        {
            var text = _ctrl.MermaidText;
            await _graphView.ShowNavigationContent(text == null ? "" : KntDiagrams.GraphPage(text, _ctrl.Store.KNoteWebViewStyle));
            var core = _graphView.WebViewControl?.CoreWebView2;
            if (core != null && core != _core)
            {
                if (_core != null)
                    _core.WebMessageReceived -= Core_WebMessageReceived;
                _core = core;
                _core.WebMessageReceived += Core_WebMessageReceived;
            }
        }
        catch (Exception ex)
        {
            _ctrl.Store.Logger?.LogError(ex, "The graph of a note could not be shown.");
        }
    }

    // The page only posts «open:<key>» (kntRelationGraph.js); anything else is ignored. Opened outside the WebView2 callback.
    private void Core_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        string message;
        try
        {
            message = e.TryGetWebMessageAsString();
        }
        catch (ArgumentException)
        {
            return;  // Not a string.
        }
        if (message == null || !message.StartsWith("open:", StringComparison.Ordinal))
            return;

        var key = message["open:".Length..];
        BeginInvoke(async () =>
        {
            try
            {
                await _ctrl.OpenNoteAsync(key);
            }
            catch (Exception ex)
            {
                _ctrl.Store.Logger?.LogError(ex, "A note of the graph could not be opened.");
            }
        });
    }

    #endregion
}
