using KNote.ClientWin.Core;
using KNote.Model;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>IViewBackgroundJobs test double: it counts how many times it was shown, refreshed and activated.</summary>
internal sealed class FakeBackgroundJobsView : IViewBackgroundJobs
{
    public int ShowViewCallCount { get; private set; }
    public int RefreshViewCallCount { get; private set; }
    public int ActivateViewCallCount { get; private set; }

    public void ShowView() => ShowViewCallCount++;

    public Result<EControllerResult> ShowModalView() => new(EControllerResult.Executed);

    public void RefreshView() => RefreshViewCallCount++;

    public void ActivateView() => ActivateViewCallCount++;

    public void OnClosingView() { }

    public DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.Information) => DialogResult.OK;
}
