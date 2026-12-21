using KNote.Model;
using KNote.Model.Dto;
using KNote.ClientWin.Utils;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// An attribute and the value its notes have in it. The value of a list (Tabulated Value or Tags Value) is chosen from its values: a
// note with a Tags Value «A, B» is found by «A» or «B» (the repositories' filter); it can be typed too, as the value of any other type.
public partial class NoteAttributeFilterSelectorForm : KntForm
{
    #region Properties

    public AtrFilterDto Result { get; private set; }

    #endregion

    #region Fields

    private readonly Func<KAttributeInfoDto, Task<List<string>>> _listValues;
    private int _valuesVersion;

    #endregion

    #region Constructor

    public NoteAttributeFilterSelectorForm(List<KAttributeInfoDto> kAttributes, AtrFilterDto existing = null,
        Func<KAttributeInfoDto, Task<List<string>>> listValues = null)
    {
        InitializeComponent();
        ApplyTexts();

        _listValues = listValues;
        comboValue.DropDownStyle = ComboBoxStyle.DropDown;
        comboAttribute.DisplayMember = "Name";
        foreach (var kAttribute in kAttributes)
            comboAttribute.Items.Add(kAttribute);
        comboAttribute.SelectedIndexChanged += async (s, e) => await LoadValuesAsync();

        if (existing != null)
        {
            comboAttribute.SelectedItem = kAttributes.FirstOrDefault(a => a.KAttributeId == existing.AtrId);
            comboValue.Text = existing.Value;
        }
        else if (comboAttribute.Items.Count > 0)
        {
            comboAttribute.SelectedIndex = 0;
        }
    }

    #endregion

    #region Form events handlers

    private void buttonAccept_Click(object sender, EventArgs e)
    {
        var selected = comboAttribute.SelectedItem as KAttributeInfoDto;
        if (selected == null || string.IsNullOrWhiteSpace(comboValue.Text))
        {
            KntMessageBox.Show(this, WinTexts.NoteAttributeFilterSelector_SelectAnAttributeAndEnterA, "KNote", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Result = new AtrFilterDto
        {
            AtrId = selected.KAttributeId,
            AtrName = selected.Name,
            Value = comboValue.Text.Trim()
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private void buttonCancel_Click(object sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    #endregion

    #region Private methods

    // The values of the chosen attribute if it is a list; none otherwise. The text typed is kept. Only the last attribute chosen
    // fills the list (an answer that arrives late is ignored).
    private async Task LoadValuesAsync()
    {
        var version = ++_valuesVersion;
        var text = comboValue.Text;
        comboValue.Items.Clear();
        comboValue.Text = text;
        if (_listValues == null || comboAttribute.SelectedItem is not KAttributeInfoDto attribute || !IsList(attribute))
            return;
        List<string> values;
        try { values = await _listValues(attribute); }
        catch { return; }
        if (version != _valuesVersion || IsDisposed)
            return;
        foreach (var value in values ?? new List<string>())
            comboValue.Items.Add(value);
        comboValue.Text = text;
    }

    public static bool IsList(KAttributeInfoDto attribute) =>
        attribute.KAttributeDataType is EnumKAttributeDataType.TabulatedValue or EnumKAttributeDataType.TagsValue;

    #endregion
}
