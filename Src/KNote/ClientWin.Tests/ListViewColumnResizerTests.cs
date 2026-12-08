using KNote.ClientWin.Utils;

namespace KNote.ClientWin.Tests;

[TestClass]
public class ListViewColumnResizerTests
{
    [TestMethod]
    public void CalculatePrimaryWidth_ExtraSpace_GrowsPrimaryColumn()
    {
        var width = ListViewColumnResizer.CalculatePrimaryWidth(clientWidth: 500, otherColumnWidths: [100, 100], minPrimaryWidth: 80);

        Assert.AreEqual(300, width);
    }

    [TestMethod]
    public void CalculatePrimaryWidth_NotEnoughSpace_ShrinksDownToMinimum()
    {
        var width = ListViewColumnResizer.CalculatePrimaryWidth(clientWidth: 150, otherColumnWidths: [100, 100], minPrimaryWidth: 80);

        Assert.AreEqual(80, width);
    }

    [TestMethod]
    public void CalculatePrimaryWidth_NoOtherColumns_UsesFullClientWidth()
    {
        var width = ListViewColumnResizer.CalculatePrimaryWidth(clientWidth: 300, otherColumnWidths: [], minPrimaryWidth: 80);

        Assert.AreEqual(300, width);
    }

    [TestMethod]
    public void Resize_InvalidPrimaryColumnIndex_DoesNotThrow()
    {
        using var listView = new ListView();
        listView.Columns.Add("Only");

        ListViewColumnResizer.Resize(listView, primaryColumnIndex: 5);
        ListViewColumnResizer.Resize(listView, primaryColumnIndex: -1);
    }

    [TestMethod]
    public void Resize_ValidPrimaryColumn_SetsItsWidthFromClientSize()
    {
        using var listView = new ListView { ClientSize = new Size(400, 200) };
        listView.Columns.Add("Fixed", 100);
        listView.Columns.Add("Primary", 100);

        ListViewColumnResizer.Resize(listView, primaryColumnIndex: 1, minPrimaryWidth: 50);

        Assert.AreEqual(300, listView.Columns[1].Width);
        Assert.AreEqual(100, listView.Columns[0].Width);
    }

    // The panel «Background jobs»: each column as wide as its texts, at most a share of the list; the primary, the rest.
    [TestMethod]
    public void CalculateFittedWidths_EachColumnWhatItNeeds_ThePrimaryTheRest()
    {
        var widths = ListViewColumnResizer.CalculateFittedWidths(clientWidth: 1000, neededWidths: [120, 300, 60], primaryColumnIndex: 1, maxShare: 0.3, minPrimaryWidth: 80);

        CollectionAssert.AreEqual(new[] { 120, 820, 60 }, widths);
    }

    [TestMethod]
    public void CalculateFittedWidths_ALongColumn_IsCappedAtItsShare()
    {
        var widths = ListViewColumnResizer.CalculateFittedWidths(clientWidth: 1000, neededWidths: [600, 100, 50], primaryColumnIndex: 1, maxShare: 0.3, minPrimaryWidth: 80);

        CollectionAssert.AreEqual(new[] { 300, 650, 50 }, widths);
    }

    [TestMethod]
    public void CalculateFittedWidths_ANarrowList_ThePrimaryKeepsItsMinimum()
    {
        var widths = ListViewColumnResizer.CalculateFittedWidths(clientWidth: 300, neededWidths: [90, 400, 90, 90], primaryColumnIndex: 1, maxShare: 0.3, minPrimaryWidth: 80);

        CollectionAssert.AreEqual(new[] { 90, 80, 90, 90 }, widths);
    }

    [TestMethod]
    public void FitToContent_TheColumnsFollowTheirTexts_AndDoNotShrinkWhenARowGoes()
    {
        using var listView = new ListView { View = View.Details, Width = 900, Height = 200 };
        listView.Columns.Add("Job", 50);
        listView.Columns.Add("State", 50);
        listView.Columns.Add("Since", 50);
        listView.CreateControl();
        listView.Items.Add(new ListViewItem(new[] { "Semantic index, quick update", "Running", "10:00" }));

        ListViewColumnResizer.FitToContent(listView, 1);
        var fitted = listView.Columns[0].Width;
        Assert.IsGreaterThan(TextRenderer.MeasureText("Semantic index, quick update", listView.Font).Width, fitted, "the job's name fits");
        Assert.IsLessThan(fitted, listView.Columns[2].Width, "a short column stays short");
        Assert.AreEqual(listView.ClientSize.Width, listView.Columns.Cast<ColumnHeader>().Sum(c => c.Width), "the primary takes the rest");

        listView.Items.Clear();
        ListViewColumnResizer.FitToContent(listView, 1);
        Assert.AreEqual(fitted, listView.Columns[0].Width, "it does not jump while the window is open");
    }
}
