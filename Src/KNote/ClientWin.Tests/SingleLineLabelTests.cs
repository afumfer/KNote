using KNote.ClientWin.Utils;

namespace KNote.ClientWin.Tests;

[TestClass]
public class SingleLineLabelTests
{
    [TestMethod]
    [DataRow("Not saved yet: the note changed, calculated now; KNote will save them soon.  ·  No suggestions: no note this one cites.")]
    [DataRow("Not saved yet\r\nthe note changed\r\ncalculated now")]
    public void ATextThatDoesNotFit_IsDrawnInTheSameLineAsOneThatFits(string text)
    {
        Assert.AreEqual(InkRows("Not saved yet"), InkRows(text));
    }

    // The first and last rows with text. All the texts start the same, and only that start is looked at.
    private static (int First, int Last) InkRows(string text)
    {
        using var label = new SingleLineLabel { Text = text, Size = new Size(200, 26), BackColor = Color.White, ForeColor = Color.Black };
        using var bitmap = new Bitmap(label.Width, label.Height);
        label.DrawToBitmap(bitmap, label.ClientRectangle);
        var rows = Enumerable.Range(0, bitmap.Height)
            .Where(y => Enumerable.Range(0, 40).Any(x => bitmap.GetPixel(x, y).GetBrightness() < 0.5f))
            .ToList();
        Assert.AreNotEqual(0, rows.Count, "nothing drawn");
        return (rows[0], rows[^1]);
    }
}
