namespace KNote.ClientWin.Utils;

public static class ControlLayout
{
    /// <summary>
    /// Width of a button placed right of the control it acts on ("...", "X"), and its gap to that control, in
    /// logical (96 DPI) pixels. The reference is the note editor's folder button; the Designer files use the
    /// same values, and code placing one of these buttons passes them through LogicalToDeviceUnits.
    /// </summary>
    public const int SideButtonWidth = 27;
    public const int SideButtonGap = 5;

    /// <summary>
    /// Gives a button placed right of the text box it acts on ("...", "X") the same height and vertical
    /// position, so both read as one field. Call it after InitializeComponent(), or after placing the text box
    /// in code: a single-line TextBox's real height comes from its font at run time, not from the Designer.
    /// The button keeps following the text box if it is moved or resized later (e.g. in dark mode, see
    /// AppTheme.AdjustControlsForDarkMode).
    /// </summary>
    public static void AlignToTextBox(this ButtonBase button, Control textBox)
    {
        void Align()
        {
            button.Top = textBox.Top;
            button.Height = textBox.Height;
        }

        Align();
        textBox.LocationChanged += (s, e) => Align();
        textBox.SizeChanged += (s, e) => Align();
    }

    /// <summary>
    /// Centers a text (a label, or the text of a check box) on the field of one line it goes with: the real height of the field comes
    /// from its font at run time, lower than the Designer's at some scales of Windows. It keeps following the field, as AlignToTextBox.
    /// </summary>
    public static void CenterOnField(this Control text, Control field)
    {
        void Center()
        {
            // A label with the size of the Designer writes its text at its top.
            var height = text is Label { AutoSize: false, TextAlign: ContentAlignment.TopLeft } ? text.Font.Height : text.Height;
            text.Top = field.Top + (field.Height - height) / 2;
        }

        Center();
        field.LocationChanged += (s, e) => Center();
        field.SizeChanged += (s, e) => Center();
    }

    /// <summary>
    /// Moves a label left by the padding GDI draws before its text, so its text (not its edge) starts at <paramref name="left"/>
    /// (in the label's parent coordinates): over a box, a list or a combo, the text lines up with its border.
    /// </summary>
    public static void AlignTextTo(this Label label, int left)
    {
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.SingleLine;
        var padded = TextRenderer.MeasureText(label.Text, label.Font, Size.Empty, flags).Width;
        var unpadded = TextRenderer.MeasureText(label.Text, label.Font, Size.Empty, flags | TextFormatFlags.NoPadding).Width;
        label.Left = left - (padded - unpadded) / 2;
    }
}
