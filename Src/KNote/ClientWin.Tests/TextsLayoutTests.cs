using System.Drawing;
using System.Windows.Forms;
using KNote.ClientWin.Utils;

namespace KNote.ClientWin.Tests;

/// <summary>
/// TextsLayout: the room for the texts of a form in the languages that need more than English. A label doesn't go under its field, the
/// fields of a column stay together, and what already fits is not moved.
/// </summary>
[TestClass]
public class TextsLayoutTests
{
    private readonly Label _label = new() { AutoSize = true, Location = new Point(10, 12) };
    private readonly TextBox _field = new() { Bounds = new Rectangle(100, 10, 200, 23) };
    private readonly TextBox _sameColumn = new() { Bounds = new Rectangle(100, 50, 200, 23) };

    private Panel Container(params Control[] others)
    {
        var panel = new Panel { Size = new Size(320, 200) };
        panel.Controls.AddRange([_label, _field, _sameColumn, .. others]);
        return panel;
    }

    [TestMethod]
    public void WhatFits_StaysWhereTheDesignerPutIt()
    {
        _label.Text = "Port:";
        var button = new Button { Text = "Ok", Bounds = new Rectangle(100, 90, 85, 25) };
        using var panel = Container(button);

        Assert.AreEqual(0, TextsLayout.Fit(panel));

        Assert.AreEqual(new Point(100, 10), _field.Location);
        Assert.AreEqual(new Rectangle(100, 90, 85, 25), button.Bounds);
    }

    [TestMethod]
    public void ALabelThatWouldCoverItsField_MovesTheColumn_AndTheContainerNeedsThatWidth()
    {
        _label.Text = "Enviar un correo electrónico de prueba a esta dirección:";
        using var panel = Container();

        var extra = TextsLayout.Fit(panel);

        Assert.IsTrue(_field.Left >= _label.Left + _label.PreferredSize.Width, "The label still covers its field.");
        Assert.AreEqual(_field.Left, _sameColumn.Left);
        Assert.AreEqual(_field.Left - 100, extra);
        Assert.AreEqual(200, _field.Width);
    }

    [TestMethod]
    public void ARadioButtonBesideAnother_IsNotCovered_NotEvenByAPixel()
    {
        var words = new RadioButton { Text = "Palabras", AutoSize = true, Location = new Point(100, 90) };
        var meaning = new RadioButton { Text = "Significado", AutoSize = true, Location = new Point(100 + words.PreferredSize.Width - 2, 90) };
        using var panel = Container(words, meaning);

        TextsLayout.Fit(panel);

        Assert.AreEqual(100, words.Left);
        Assert.IsTrue(meaning.Left >= words.Left + words.PreferredSize.Width, "The circle of the second one is still covered.");
    }

    [TestMethod]
    public void AFieldThatFollowsTheWindow_KeepsItsWidth_AndItsRightMargin()
    {
        _label.Text = "Enviar un correo electrónico de prueba a esta dirección:";
        using var form = new Form { ClientSize = new Size(340, 220) };
        var panel = Container();
        panel.Anchor = _field.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        form.Controls.Add(panel);

        TextsLayout.FitWindow(form, panel);

        Assert.IsTrue(form.ClientSize.Width > 340);
        Assert.AreEqual(200, _field.Width);
        Assert.AreEqual(20, panel.Width - _field.Right);
    }

    [TestMethod]
    public void ATextOfSeveralLines_GetsItsHeight_AndTheRestGoesDown()
    {
        var text = new Label { Bounds = new Rectangle(10, 10, 200, 20), Text = string.Join(" ", Enumerable.Repeat("documento", 30)) };
        var below = new TextBox { Bounds = new Rectangle(10, 40, 200, 23) };
        var foot = new Button { Bounds = new Rectangle(10, 80, 80, 25), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
        using var form = new Form { ClientSize = new Size(220, 110) };
        form.Controls.AddRange([text, below, foot]);

        TextsLayout.FitWindowHeight(form, text);

        var extra = text.Height - 20;
        Assert.IsTrue(extra > 0);
        Assert.AreEqual(40 + extra, below.Top);
        Assert.AreEqual(80 + extra, foot.Top);
        Assert.AreEqual(110 + extra, form.ClientSize.Height);
    }

    [TestMethod]
    public void ALabelBesideAField_IsCenteredOnIt_AndFollowsIt()
    {
        _label.Text = "Port:";
        _label.Top = 16;
        using var panel = Container();

        TextsLayout.Fit(panel);
        Assert.AreEqual(_field.Top + (_field.Height - _label.Height) / 2, _label.Top);

        _field.Top += 6;
        Assert.AreEqual(_field.Top + (_field.Height - _label.Height) / 2, _label.Top);
    }

    [TestMethod]
    public void ALabelBesideItsRadioButtons_IsCenteredOnThem()
    {
        var label = new Label { Text = "Search by:", AutoSize = true, Location = new Point(10, 95) };
        var words = new RadioButton { Text = "Words", AutoSize = true, Location = new Point(100, 90) };
        using var panel = Container(label, words);

        TextsLayout.Fit(panel);

        Assert.AreEqual(90, words.Top);
        Assert.AreEqual(words.Top + (words.Height - label.Height) / 2, label.Top);
    }

    [TestMethod]
    public void AButtonWhoseTextDoesNotFit_GrowsToTheLeft_WhenItIsOnTheRight()
    {
        _label.Text = "Port:";
        var button = new Button { Text = "Restablecer la contraseña del usuario", Bounds = new Rectangle(230, 90, 70, 25), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        using var panel = Container(button);

        TextsLayout.Fit(panel);

        Assert.AreEqual(300, button.Right);
        Assert.IsTrue(button.Width > TextRenderer.MeasureText(button.Text, button.Font).Width);
    }
}
