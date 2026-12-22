using KNote.ClientWin.Core;
using KNote.ClientWin.Resources;
using KNote.Model.Dto;
using KntWebView;

namespace KNote.ClientWin.Views;

// The assistant's «What can the assistant do?» (the ? menu, F1, or the link of the welcome of an empty conversation): the whole guide
// of the conversation (KNote.Ai's AiAssistantGuide), read only, in a web view without scripts. Not modal, one per assistant window
// (owned by it), built here and not in the Designer. No Ctrl of its own: it only shows what KNoteAIAssistantCtrl.GetGuideAsync gives.
public class AiAssistantGuideForm : KntForm
{
    private readonly string _markdownStyle;
    private readonly KntEditView _view;

    public AiAssistantGuideForm(string markdownStyle)
    {
        _markdownStyle = markdownStyle;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(760, 640);
        MinimumSize = new Size(420, 320);
        ShowInTaskbar = false;
        MinimizeBox = false;

        _view = new KntEditView { Dock = DockStyle.Fill, ContentScriptsEnabled = false, NavigationBorder = true };

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        var close = FooterButtons.Create(WinTexts.ReportPreviewForm_ButtonClose);
        close.Click += (s, e) => Close();
        buttons.Controls.Add(close);
        CancelButton = close;

        // The page doesn't touch the sides of the window.
        var viewPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 8, 8, 0) };
        viewPanel.Controls.Add(_view);
        Controls.Add(viewPanel);
        Controls.Add(buttons);
        ResumeLayout(true);
    }

    // The guide of this moment: shown again each time it is asked for (a provider or a repository may have changed).
    public async Task ShowGuideAsync(AiAssistantGuideDto guide)
    {
        Text = string.IsNullOrEmpty(guide.RepositoryName) ? guide.Title : $"{guide.Title} - {guide.RepositoryName}";
        await _view.ShowNavigationContent(AiChatHtml.GuidePage(guide, _markdownStyle));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FooterButtons.FitTexts(this);
        // Not modal: CenterParent only works with ShowDialog. Centered on its owner, inside the owner's screen.
        if (Owner != null)
        {
            var screen = Screen.FromControl(Owner).WorkingArea;
            var left = Owner.Left + (Owner.Width - Width) / 2;
            var top = Owner.Top + (Owner.Height - Height) / 2;
            Location = new Point(Math.Clamp(left, screen.Left, Math.Max(screen.Left, screen.Right - Width)),
                Math.Clamp(top, screen.Top, Math.Max(screen.Top, screen.Bottom - Height)));
        }
    }
}
