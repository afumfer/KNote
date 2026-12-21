using KNote.ClientWin.Utils;
using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.Model.Dto;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

public partial class UserRegisterForm : KntForm, IViewEditor<UserRegisterDto>
{
    #region Fields

    private readonly UserRegisterCtrl _ctrl;

    #endregion

    #region Constructor

    public UserRegisterForm(UserRegisterCtrl ctrl)
    {
        InitializeComponent();
        ApplyTexts();
        TextsLayout.FitWindow(this, this);

        _ctrl = ctrl;
    }

    #endregion

    #region Form events handler

    private async void buttonAccept_Click(object sender, EventArgs e)
    {
        var res = await _ctrl.SaveModel();
        if (res)
        {
            this.DialogResult = DialogResult.OK;
        }
    }

    private void buttonCancel_Click(object sender, EventArgs e)
    {
        this.DialogResult = DialogResult.Cancel;
    }

    protected override void OnUserClosing(FormClosingEventArgs e)
        => _ctrl.CancelEdition();

    #endregion

    #region Private methods

    protected override void ModelToControls()
    {
        var alias = _ctrl.RepositoryName ?? WinTexts.UserRegister_ThisRepository;
        labelInfo.Text = string.Format(WinTexts.UserRegister_TheUserIsNotRegisteredIn, _ctrl.Model.UserName, alias);

        textUserName.Text = _ctrl.Model.UserName;
        textFullName.Text = _ctrl.Model.FullName;
        textEMail.Text = _ctrl.Model.EMail;
        textPassword.Text = _ctrl.Model.Password;
        textPassword.ReadOnly = _ctrl.PasswordFromSignIn;
    }

    protected override void ControlsToModel()
    {
        _ctrl.Model.FullName = textFullName.Text;
        _ctrl.Model.EMail = textEMail.Text;
        _ctrl.Model.Password = textPassword.Text;
    }

    #endregion
}
