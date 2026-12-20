using KNote.ClientWin.Views;
using KNote.Model;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The filter over the lists of conversations: what the user does in it reaches its ConversationFilter, what changes the filter from code
/// is seen in it, and the notice only takes room when there is one.
/// </summary>
[TestClass]
public class ConversationFilterPanelTests
{
    private sealed class Window : IDisposable
    {
        private readonly Form _form = new() { StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), ShowInTaskbar = false };

        public Window(int width = 260)
        {
            _form.ClientSize = new Size(width, 400);
            List = new ListView { Dock = DockStyle.Fill, TabIndex = 1 };
            Header = new Panel { Dock = DockStyle.Top, Height = 30 };
            _form.Controls.Add(List);
            _form.Controls.Add(Header);
            Filter = new ConversationFilter(_ => Task.FromResult(new Result<List<Guid>>(new List<Guid>())));
            Panel = new ConversationFilterPanel(Filter);
            Panel.AttachOver(List);
            Filter.Changed += () => Panel.ShowState(Shown, 10);
            _form.Show();
            Application.DoEvents();
        }

        public int Shown { get; set; } = 3;
        public ListView List { get; }
        public Panel Header { get; }
        public ConversationFilter Filter { get; }
        public ConversationFilterPanel Panel { get; }
        public TextBox Text => Panel.Controls.OfType<TextBox>().Single();
        public Button Clear => Panel.Controls.OfType<Button>().Single();
        public CheckBox InMessages => Panel.Controls.OfType<CheckBox>().Single();
        public Label Notice => Panel.Controls.OfType<Label>().Last();

        public void Dispose() => _form.Dispose();
    }

    private static void OnStaThread(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null)
            throw new AssertFailedException($"The panel failed: {error}");
    }

    [TestMethod]
    public void WhatTheUserWrites_IsTheFilter_AndTheButtonClearsIt() => OnStaThread(() =>
    {
        using var window = new Window();
        Assert.IsFalse(window.Clear.Enabled);

        window.Text.Text = "grid";
        window.InMessages.Checked = true;
        Assert.AreEqual("grid", window.Filter.Text);
        Assert.IsTrue(window.Filter.InMessages);
        Assert.IsTrue(window.Clear.Enabled);

        window.Clear.PerformClick();
        Assert.AreEqual("", window.Filter.Text);
        Assert.AreEqual("", window.Text.Text);
        Assert.IsFalse(window.Clear.Enabled);
        Assert.IsTrue(window.Filter.InMessages, "only the text");
    });

    [TestMethod]
    public void AFilterClearedFromCode_IsClearedInTheBox() => OnStaThread(() =>
    {
        using var window = new Window();
        window.Text.Text = "grid";

        window.Filter.Clear();

        Assert.AreEqual("", window.Text.Text);
    });

    [TestMethod]
    public void ItIsBetweenTheHeaderAndTheList_AndFitsItsWidth() => OnStaThread(() =>
    {
        foreach (var width in new[] { 160, 260, 600 })
        {
            using var window = new Window(width);
            Assert.AreEqual(window.Header.Bottom, window.Panel.Top, $"at {width}");
            Assert.AreEqual(window.Panel.Bottom, window.List.Top, $"at {width}");
            Assert.IsTrue(window.Clear.Right <= window.Panel.Width, $"at {width}");
            Assert.IsTrue(window.Text.Right < window.Clear.Left, $"at {width}");
            Assert.IsTrue(window.InMessages.Bottom <= window.Panel.Height, $"at {width}");
        }
    });

    [TestMethod]
    public void TheNotice_OnlyTakesRoomWhenNothingIsFound() => OnStaThread(() =>
    {
        using var window = new Window();
        var height = window.Panel.Height;

        window.Shown = 0;
        window.Text.Text = "zzz";
        Assert.AreEqual(ConversationFilterRules.NothingFound, window.Notice.Text);
        Assert.IsTrue(window.Panel.Height > height);
        Assert.IsTrue(window.Notice.Bottom <= window.Panel.Height);

        window.Shown = 10;
        window.Filter.Clear();
        Assert.AreEqual(height, window.Panel.Height);
    });
}
