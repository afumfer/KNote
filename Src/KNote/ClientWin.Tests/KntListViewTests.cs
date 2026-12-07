using KNote.ClientWin.Utils;

namespace KNote.ClientWin.Tests;

/// <summary>
/// KntListView (3a.2): the lists of «Background jobs» swallow only WinForms' failure in the accessibility hit test of a mouse button
/// (ListViewSubItemCollection[-1] on a list filled again while it was clicked, seen 2026-12-07), never any other error.
/// </summary>
[TestClass]
public class KntListViewTests
{
    [TestMethod]
    public void OnlyTheMouseButtons_AreGuarded()
    {
        foreach (var msg in new[] { 0x0201, 0x0203, 0x0204, 0x0206, 0x0207, 0x0209 })
            Assert.IsTrue(KntListView.IsMouseDown(msg), $"0x{msg:X4}");
        foreach (var msg in new[] { 0x0200, 0x0202, 0x0205, 0x000F, 0x0100 })
            Assert.IsFalse(KntListView.IsMouseDown(msg), $"0x{msg:X4}");
    }

    [TestMethod]
    public void AnOtherErrorOfTheList_IsNotSwallowed()
    {
        ArgumentOutOfRangeException error;
        try
        {
            _ = new List<int>()[-1];
            throw new InvalidOperationException("not reached");
        }
        catch (ArgumentOutOfRangeException ex)
        {
            error = ex;
        }

        Assert.IsFalse(KntListView.IsAccessibilityHitTest(error));
        Assert.IsFalse(KntListView.IsAccessibilityHitTest(new ArgumentOutOfRangeException("index")), "without a stack trace");
    }
}
