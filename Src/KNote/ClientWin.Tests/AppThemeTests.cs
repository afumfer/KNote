using KNote.ClientWin.Utils;
using KNote.Model;

namespace KNote.ClientWin.Tests;

[TestClass]
public class AppThemeTests
{
    [TestMethod]
    [DataRow(AppColorMode.Light, SystemColorMode.Classic)]
    [DataRow(AppColorMode.Dark, SystemColorMode.Dark)]
    [DataRow(AppColorMode.System, SystemColorMode.System)]
    public void ToSystemColorMode_MapsEachSettingToItsWinFormsMode(AppColorMode mode, SystemColorMode expected)
    {
        Assert.AreEqual(expected, AppTheme.ToSystemColorMode(mode));
    }

    [TestMethod]
    public void AdjustControls_FlattensNested3DBordersAndTabPageBackgrounds()
    {
        using var form = new Form();
        var tabs = new TabControl();
        var page = new TabPage { UseVisualStyleBackColor = true };
        var textBox = new TextBox();                                          // Fixed3D by default
        var tree = new TreeView();                                            // Fixed3D by default
        var panel = new Panel { BorderStyle = BorderStyle.Fixed3D };
        var list = new ListView();
        panel.Controls.Add(list);
        page.Controls.AddRange(new Control[] { textBox, tree, panel });
        tabs.TabPages.Add(page);
        form.Controls.Add(tabs);

        AppTheme.AdjustControls(form);

        Assert.IsFalse(page.UseVisualStyleBackColor);
        Assert.AreEqual(BorderStyle.FixedSingle, textBox.BorderStyle);
        Assert.AreEqual(BorderStyle.FixedSingle, tree.BorderStyle);
        Assert.AreEqual(BorderStyle.FixedSingle, panel.BorderStyle);
        Assert.AreEqual(BorderStyle.FixedSingle, list.BorderStyle);
    }

    [TestMethod]
    public void AdjustControls_SingleLineTextBox_ShrinksOnePixelPerSideOnlyOnce()
    {
        using var form = new Form();
        var textBox = new TextBox { Location = new Point(10, 20) };
        form.Controls.Add(textBox);
        int height = textBox.Height;

        AppTheme.AdjustControls(form);
        AppTheme.AdjustControls(form);   // e.g. KNoteManagementForm: on Load and again after LinkComponents

        Assert.AreEqual(21, textBox.Top);
        Assert.AreEqual(height - 2, textBox.Height);
    }

    [TestMethod]
    public void AdjustControls_SingleLineTextBoxWithItsDesignerHeight_ShrinksFromItsAutomaticHeight()
    {
        // In a hidden panel (no handle yet) the box still has the Designer's height, smaller than its
        // automatic one: shrinking that would leave it too short for its font.
        using var form = new Form();
        var panel = new Panel { Visible = false };
        var textBox = new TextBox { Location = new Point(7, 4), Size = new Size(300, 20) };
        panel.Controls.Add(textBox);
        form.Controls.Add(panel);

        AppTheme.AdjustControls(form);

        Assert.AreEqual(textBox.PreferredHeight - 2, textBox.Height);
        Assert.AreEqual(5, textBox.Top);
    }

    [TestMethod]
    public void AdjustControls_MultilineTextBox_KeepsItsBounds()
    {
        using var form = new Form();
        var textBox = new TextBox { Multiline = true, Bounds = new Rectangle(10, 20, 200, 100) };
        form.Controls.Add(textBox);

        AppTheme.AdjustControls(form);

        Assert.AreEqual(BorderStyle.FixedSingle, textBox.BorderStyle);
        Assert.AreEqual(new Rectangle(10, 20, 200, 100), textBox.Bounds);
    }

    [TestMethod]
    public void AdjustControls_LinkLabel_GetsTheDarkModeLinkColor()
    {
        using var form = new Form();
        var link = new LinkLabel();
        form.Controls.Add(link);

        AppTheme.AdjustControls(form);

        Assert.AreEqual(AppTheme.DarkLinkColor, link.LinkColor);
        Assert.AreEqual(AppTheme.DarkLinkColor, link.ActiveLinkColor);
        Assert.AreEqual(AppTheme.DarkLinkColor, link.VisitedLinkColor);
    }

    [TestMethod]
    public void AdjustControls_DropDownListCombo_BecomesFlatAndEditableComboKeepsItsStyle()
    {
        using var form = new Form();
        var list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        var editable = new ComboBox();
        form.Controls.AddRange(new Control[] { list, editable });

        AppTheme.AdjustControls(form);

        Assert.AreEqual(FlatStyle.Flat, list.FlatStyle);
        Assert.AreEqual(FlatStyle.Standard, editable.FlatStyle);
    }

    [TestMethod]
    public void AdjustControls_FlatCombos_RepaintWhenResizedOnceEvenAdjustedTwice()
    {
        // Flat in the Designer or made flat here: WinForms paints its flat arrow, and a resize left the old one.
        using var form = new Form();
        var designerFlat = new CountingCombo { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
        var madeFlat = new CountingCombo { DropDownStyle = ComboBoxStyle.DropDownList };
        form.Controls.AddRange(new Control[] { designerFlat, madeFlat });
        // What a resize invalidates without the hook.
        using var other = new Form();
        var notAdjusted = new CountingCombo { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
        other.Controls.Add(notAdjusted);
        foreach (var combo in new[] { designerFlat, madeFlat, notAdjusted })
            _ = combo.Handle;   // Invalidate does nothing without a window, and the forms aren't shown

        AppTheme.AdjustControls(form);
        AppTheme.AdjustControls(form);   // again on the same controls
        foreach (var combo in new[] { designerFlat, madeFlat, notAdjusted })
        {
            combo.Invalidations = 0;
            combo.Width += 40;
        }

        Assert.AreEqual(notAdjusted.Invalidations + 1, designerFlat.Invalidations, $"not adjusted: {notAdjusted.Invalidations}");
        Assert.AreEqual(notAdjusted.Invalidations + 1, madeFlat.Invalidations, $"not adjusted: {notAdjusted.Invalidations}");
    }

    private sealed class CountingCombo : ComboBox
    {
        public int Invalidations;

        protected override void OnInvalidated(InvalidateEventArgs e)
        {
            Invalidations++;
            base.OnInvalidated(e);
        }
    }

    [TestMethod]
    public void AdjustControls_LeavesBorderlessControlsWithoutBorder()
    {
        using var form = new Form();
        var tree = new TreeView { BorderStyle = BorderStyle.None };
        var textBox = new TextBox { BorderStyle = BorderStyle.None };
        form.Controls.AddRange(new Control[] { tree, textBox });

        AppTheme.AdjustControls(form);

        Assert.AreEqual(BorderStyle.None, tree.BorderStyle);
        Assert.AreEqual(BorderStyle.None, textBox.BorderStyle);
    }
}
