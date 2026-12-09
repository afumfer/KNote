using KNote.ClientWin.Core;
using KNote.Model;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>
/// IViewScheduledSummaries test double (RepositoryScheduledSummariesCtrl): keeps every message shown, answers the questions with
/// ShowInfoImpl (OK when not set) and counts the refreshes.
/// </summary>
internal class FakeScheduledSummariesView : IViewScheduledSummaries
{
    public List<string> ShownInfo { get; } = new();
    public Func<string, MessageBoxButtons, DialogResult>? ShowInfoImpl { get; set; }
    public int RefreshViewCount { get; private set; }

    public void ShowView() { }
    public Result<EControllerResult> ShowModalView() => new(EControllerResult.Executed);
    public void RefreshView() => RefreshViewCount++;
    public void OnClosingView() { }

    public DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        ShownInfo.Add(info);
        return ShowInfoImpl?.Invoke(info, buttons) ?? DialogResult.OK;
    }

    public Control PanelView() => throw new NotSupportedException($"{nameof(PanelView)} not configured for this test");
    public void ConfigureEmbededMode() { }
    public void ConfigureWindowMode() { }
}

/// <summary>IViewScheduledSummaryEditor test double (ScheduledSummaryEditorCtrl): keeps every message shown and counts the refreshes.</summary>
internal class FakeScheduledSummaryEditorView : IViewScheduledSummaryEditor
{
    public List<string> ShownInfo { get; } = new();
    public int RefreshViewCount { get; private set; }

    public void ShowView() { }
    public Result<EControllerResult> ShowModalView() => new(EControllerResult.Executed);
    public void RefreshView() => RefreshViewCount++;
    public void OnClosingView() { }

    public DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        ShownInfo.Add(info);
        return DialogResult.OK;
    }
}
