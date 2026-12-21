using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class PostItEditorForm
{
    private void ApplyTexts()
    {
        menuHide.Text = WinTexts.PostItEditorForm_MenuHide;
        menuAlwaysFront.Text = WinTexts.PostItEditorForm_MenuAlwaysFront;
        menuSaveNow.Text = WinTexts.PostItEditorForm_MenuSaveNow;
        menuDelete.Text = WinTexts.PostItEditorForm_MenuDelete;
        menuExtendedEdition.Text = WinTexts.PostItEditorForm_MenuExtendedEdition;
        menuPostItProperties.Text = WinTexts.PostItEditorForm_MenuPostItProperties;
        menuWindowsFormView.Text = WinTexts.PostItEditorForm_MenuWindowsFormView;
        menuAlarmWithin.Text = WinTexts.PostItEditorForm_MenuAlarmWithin;
        menuFastAlarm10m.Text = WinTexts.PostItEditorForm_MenuFastAlarm10m;
        menuFastAlarm30m.Text = WinTexts.PostItEditorForm_MenuFastAlarm30m;
        menuFastAlarm1h.Text = WinTexts.PostItEditorForm_MenuFastAlarm1h;
        menuFastAlarm2h.Text = WinTexts.PostItEditorForm_MenuFastAlarm2h;
        menuFastAlarm4h.Text = WinTexts.PostItEditorForm_MenuFastAlarm4h;
        menuFastAlarm8h.Text = WinTexts.PostItEditorForm_MenuFastAlarm8h;
        menuFastAlarm10h.Text = WinTexts.PostItEditorForm_MenuFastAlarm10h;
        menuFastAlarm12h.Text = WinTexts.PostItEditorForm_MenuFastAlarm12h;
        menuFastAlarm24h.Text = WinTexts.PostItEditorForm_MenuFastAlarm24h;
        menuFastAlarm1week.Text = WinTexts.PostItEditorForm_MenuFastAlarm1week;
        menuFastAlarm1month.Text = WinTexts.PostItEditorForm_MenuFastAlarm1month;
        menuFastAlarm1year.Text = WinTexts.PostItEditorForm_MenuFastAlarm1year;
        menuMoreActions.Text = WinTexts.PostItEditorForm_MenuMoreActions;
        menuAddResolvedTask.Text = WinTexts.PostItEditorForm_MenuAddResolvedTask;
        Text = WinTexts.PostItEditorForm_Text;
    }
}
