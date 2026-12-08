namespace KNote.ClientWin.Utils;

/// <summary>
/// A ListView for the lists that are filled again while the user clicks them (the panel «Background jobs», read again with each change
/// of a job, up to 4 times a second). WinForms (.NET 10) handles a mouse button in WmMouseDown: OnMouseDown, the native handling (which
/// pumps messages until the button is released, so the list can be filled again meanwhile) and, only if its accessibility object
/// exists (Narrator, Voice access, any UI Automation client), a hit test of the point to raise a focus event. That last hit test, on a
/// list filled again, can get a sub-item -1 from the native control and throw ArgumentOutOfRangeException in
/// ListViewSubItemCollection[-1] (seen 2026-12-07, a click on the first column). The click is already handled by then: only that
/// accessibility event is lost, so the exception is swallowed there and nowhere else.
/// </summary>
public class KntListView : ListView
{
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONDBLCLK = 0x0206;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_MBUTTONDBLCLK = 0x0209;

    protected override void WndProc(ref Message m)
    {
        if (!IsMouseDown(m.Msg))
        {
            base.WndProc(ref m);
            return;
        }
        try
        {
            base.WndProc(ref m);
        }
        catch (ArgumentOutOfRangeException ex) when (IsAccessibilityHitTest(ex))
        {
        }
    }

    internal static bool IsMouseDown(int msg) =>
        msg is WM_LBUTTONDOWN or WM_LBUTTONDBLCLK or WM_RBUTTONDOWN or WM_RBUTTONDBLCLK or WM_MBUTTONDOWN or WM_MBUTTONDBLCLK;

    // Only the failure of WinForms' hit test, not any other error of a handler of the list.
    internal static bool IsAccessibilityHitTest(Exception ex) =>
        ex.StackTrace?.Contains("ListViewAccessibleObject.HitTest", StringComparison.Ordinal) == true;
}
