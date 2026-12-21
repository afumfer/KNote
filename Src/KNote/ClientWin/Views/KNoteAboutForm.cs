using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.Model;
using KNote.ClientWin.Utils;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

public partial class KNoteAboutForm : KntForm, IViewBase
{
    #region Private fields 

    private readonly KNoteManagementCtrl _ctrl;

    #endregion

    #region Constructor

    public KNoteAboutForm(KNoteManagementCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();
        AppIcon.ShowIn(iconoANotas);
        Text = KntConst.AppName;
        labelAppName.Text = KntConst.AppName;

        _ctrl = ctrl;
    }

    #endregion 

    #region IViewBase implementation

    public override void OnClosingView()
    {

    }

    #endregion 

    #region Form events handlers 

    private void KNoteAboutForm_Load(object sender, EventArgs e)
    {
        labelRepository.Text = KntConst.GithubProject;
        labelVersion.Text = string.Format(WinTexts.About_Version, _ctrl.Store.AppVersion);
        labelInfo.Text = KntConst.License;
    }

    private void buttonAccept_Click(object sender, EventArgs e)
    {
        this.DialogResult = DialogResult.OK;
    }

    public override void RefreshView()
    {
        throw new NotImplementedException();
    }

    #endregion
}
