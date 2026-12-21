using KNote.ClientWin.Utils;
using KNote.Model;

namespace KNote.ClientWin.Views;

// The name of a saved filter of the notes, new or renamed, asked by NotesFilterParamForm (it is saved by NotesFilterParamCtrl).
public partial class SavedFilterNameForm : KntForm
{
    private readonly Func<string, string> _nameError;

    // nameError: what is wrong with a name; null if nothing.
    public SavedFilterNameForm(string title, string name, Func<string, string> nameError)
    {
        InitializeComponent();
        ApplyTexts();
        TextsLayout.FitWindow(this, this);
        _nameError = nameError;
        Text = title;
        labelHelp.Text = SavedNotesFilterRules.NewHelp;
        textName.MaxLength = SavedNotesFilterRules.MaxNameLength;
        textName.Text = name;
        textName.SelectAll();
    }

    public string FilterName => SavedNotesFilterRules.NormalizeName(textName.Text);

    private void buttonAccept_Click(object sender, EventArgs e)
    {
        if (_nameError(textName.Text) is { } error)
        {
            ShowInfo(error);
            textName.Focus();
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
