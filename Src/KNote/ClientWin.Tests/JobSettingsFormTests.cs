using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.ClientWin.Views;
using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The window «Scheduled jobs settings» (JobSettingsForm): an empty box is shown empty (the hours it suggested looked like data), the help
/// is in labels, and the boxes of the option not chosen are empty but come back with what they had.
/// </summary>
[TestClass]
public class JobSettingsFormTests
{
    private static void Run(JobSettingsEdit job, Action<JobSettingsForm> test)
    {
        Exception error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var ctrl = new JobSettingsCtrl(new Store(new TestFactoryViews()), new FakeKntService());
                ctrl.Jobs.Add(job);
                using var form = new JobSettingsForm(ctrl) { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
                form.Show();
                test(form);
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null)
            throw new AssertFailedException(error.ToString(), error);
    }

    private static IEnumerable<Control> All(Control parent) => parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(All(c)));

    // The hour of the day, the window (from, to) and the minutes, as they are seen.
    private static (string At, string From, string To, string Minutes) Seen(Form form)
    {
        var boxes = Boxes(form);
        return (boxes[0].Text, boxes[1].Text, boxes[2].Text, All(form).OfType<NumericUpDown>().Single().Text);
    }

    private static TextBox[] Boxes(Form form) => All(form).OfType<TextBox>().Where(t => t.Parent is FlowLayoutPanel).ToArray();

    private static RadioButton Option(Form form, string text) => All(form).OfType<RadioButton>().Single(r => r.Text == text);

    private static bool Says(Form form, string text) => All(form).OfType<Label>().Any(l => l.Text == text);

    [TestMethod]
    public void NoBoxSuggestsAnHour_TheHelpIsInLabels() => Run(new JobSettingsEdit { Kind = JobKinds.HistoryPurge, Daily = true }, form =>
    {
        Assert.AreEqual(3, Boxes(form).Length);
        Assert.IsTrue(Boxes(form).All(b => b.PlaceholderText == ""), "an hour in an empty box looks like data");
        Assert.AreEqual(("", "", "", ""), Seen(form), "nothing written, nor the minutes of the option not chosen");
        Assert.IsTrue(Says(form, JobTexts.TimeHelp));
        Assert.IsTrue(Says(form, JobTexts.WindowOnlyEveryMinutes));

        Option(form, "Every N minutes").Checked = true;

        Assert.IsTrue(Says(form, JobTexts.MinutesHelp));
        Assert.IsTrue(Says(form, JobTexts.WindowHelp));
    });

    [TestMethod]
    public void TheOptionNotChosen_IsShownEmpty_AndComesBackWithWhatItHad()
    {
        var job = new JobSettingsEdit { Kind = JobKinds.HistoryPurge, Daily = true, At = "04:15", Minutes = 90, WindowFrom = "21:00", WindowTo = "05:00" };
        Run(job, form =>
        {
            Assert.AreEqual(("04:15", "", "", ""), Seen(form));

            Option(form, "Every N minutes").Checked = true;
            Assert.AreEqual(("", "21:00", "05:00", "90"), Seen(form));
            All(form).OfType<NumericUpDown>().Single().Value = 45;

            Option(form, "Every day at").Checked = true;
            Assert.AreEqual(("04:15", "", "", ""), Seen(form));
            Boxes(form)[0].Text = "06:30";

            Option(form, "Every N minutes").Checked = true;
            Assert.AreEqual(("", "21:00", "05:00", "45"), Seen(form));
        });
        Assert.AreEqual((false, "06:30", 45, "21:00", "05:00"), (job.Daily, job.At, job.Minutes, job.WindowFrom, job.WindowTo), "hidden, not lost");
    }
}
