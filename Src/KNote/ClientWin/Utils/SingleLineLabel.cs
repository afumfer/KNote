namespace KNote.ClientWin.Utils;

/// <summary>
/// A label that always draws its text in one line, centered in its height and cut with «…» if it doesn't fit. A Label with
/// AutoEllipsis wraps a long text instead, and if its lines don't fit in its height it draws them from the top: the first one
/// out of line with its neighbours. It has no tooltip of its own: set one with the whole text.
/// </summary>
public class SingleLineLabel : Label
{
    private const TextFormatFlags Flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left
        | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

    public SingleLineLabel()
    {
        AutoSize = false;
    }

    protected override void OnPaint(PaintEventArgs e) =>
        TextRenderer.DrawText(e.Graphics, Text.ReplaceLineEndings(" "), Font, ClientRectangle, ForeColor, Flags);
}
