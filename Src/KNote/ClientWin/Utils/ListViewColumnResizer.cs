namespace KNote.ClientWin.Utils;

/// <summary>
/// Replaces the app's previous, inconsistent per-Form column-resize handlers (three different ad-hoc
/// strategies: "stretch the last column via Width=-2", and two bespoke manual-width computations) with
/// one: a single "primary" column - the entity's identifying/descriptive column - grows or shrinks to
/// absorb whatever width the other, fixed-width columns don't use.
/// </summary>
public static class ListViewColumnResizer
{
    /// <summary>
    /// Wires the resize on every ListView.Resize. Also call Resize(...) once explicitly right after the
    /// list is first populated: a panel reparented into a TabPage (RepositoryEditorForm's tabs) does not
    /// reliably raise Resize the first time it becomes visible.
    /// </summary>
    public static void Attach(ListView listView, int primaryColumnIndex, int minPrimaryWidth = 80)
    {
        listView.Resize += (s, e) => Resize(listView, primaryColumnIndex, minPrimaryWidth);
    }

    public static void Resize(ListView listView, int primaryColumnIndex, int minPrimaryWidth = 80)
    {
        if (primaryColumnIndex < 0 || primaryColumnIndex >= listView.Columns.Count)
            return;

        try
        {
            var otherWidths = new List<int>(listView.Columns.Count - 1);
            for (int i = 0; i < listView.Columns.Count; i++)
            {
                if (i != primaryColumnIndex)
                    otherWidths.Add(listView.Columns[i].Width);
            }

            listView.Columns[primaryColumnIndex].Width =
                CalculatePrimaryWidth(listView.ClientSize.Width, otherWidths, minPrimaryWidth);
        }
        catch (Exception)
        {
            // Defensive: assigning a column Width can throw while the control's handle is being
            // created/torn down (same guard the previous per-Form resize handlers relied on).
        }
    }

    /// <summary>
    /// Pure width calculation, unit-testable without a live Control: the primary column gets whatever
    /// client width is left after the other, fixed-width columns, never shrinking below minPrimaryWidth.
    /// </summary>
    public static int CalculatePrimaryWidth(int clientWidth, IReadOnlyList<int> otherColumnWidths, int minPrimaryWidth)
    {
        int othersTotal = 0;
        foreach (var width in otherColumnWidths)
            othersTotal += width;

        return Math.Max(clientWidth - othersTotal, minPrimaryWidth);
    }

    // The widths each list fitted to its texts last time: a column does not shrink while the window is open, so the columns do not jump
    // each time a row comes or goes (the panel «Background jobs» refreshes with every change of a job).
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ListView, int[]> _fitted = new();

    /// <summary>
    /// Fits the columns to what they show: each one as wide as its header and its longest cell (measured with the list's font, so at any
    /// scale of Windows), at most maxShare of the list; the primary column takes the rest. Call it after filling the list and on Resize.
    /// </summary>
    public static void FitToContent(ListView listView, int primaryColumnIndex, double maxShare = 0.3)
    {
        // Without its size yet (a tab not laid out): its Resize fits it later.
        if (primaryColumnIndex < 0 || primaryColumnIndex >= listView.Columns.Count || listView.ClientSize.Width <= 0)
            return;

        try
        {
            var padding = listView.LogicalToDeviceUnits(16);
            var needed = new int[listView.Columns.Count];
            for (var i = 0; i < needed.Length; i++)
                needed[i] = TextWidth(listView, listView.Columns[i].Text) + padding;
            foreach (ListViewItem item in listView.Items)
            {
                for (var i = 0; i < Math.Min(item.SubItems.Count, needed.Length); i++)
                    needed[i] = Math.Max(needed[i], TextWidth(listView, item.SubItems[i].Text) + padding);
            }

            if (_fitted.TryGetValue(listView, out var before) && before.Length == needed.Length)
            {
                for (var i = 0; i < needed.Length; i++)
                    needed[i] = Math.Max(needed[i], before[i]);
            }
            _fitted.AddOrUpdate(listView, needed);

            var widths = CalculateFittedWidths(listView.ClientSize.Width, needed, primaryColumnIndex, maxShare, listView.LogicalToDeviceUnits(80));
            for (var i = 0; i < widths.Length; i++)
            {
                if (listView.Columns[i].Width != widths[i])
                    listView.Columns[i].Width = widths[i];
            }
        }
        catch (Exception)
        {
            // Defensive, as in Resize: the handle can be being created or torn down.
        }
    }

    private static int TextWidth(ListView listView, string text) =>
        string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, listView.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;

    /// <summary>
    /// Pure: every column but the primary gets what its texts need, at most maxShare of the client width; the primary takes what is
    /// left, never less than minPrimaryWidth (then the list scrolls sideways).
    /// </summary>
    public static int[] CalculateFittedWidths(int clientWidth, IReadOnlyList<int> neededWidths, int primaryColumnIndex, double maxShare, int minPrimaryWidth)
    {
        var widths = new int[neededWidths.Count];
        var cap = (int)(clientWidth * maxShare);
        var others = 0;
        for (var i = 0; i < widths.Length; i++)
        {
            if (i == primaryColumnIndex)
                continue;
            widths[i] = Math.Min(neededWidths[i], Math.Max(cap, 1));
            others += widths[i];
        }
        widths[primaryColumnIndex] = Math.Max(clientWidth - others, minPrimaryWidth);
        return widths;
    }
}
