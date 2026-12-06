using KNote.ClientWin.Core;
using KNote.Model;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>IViewJobSettings test double: shown as a modal, it runs what the test sets (the user editing and saving).</summary>
internal sealed class FakeJobSettingsView : IViewJobSettings
{
    public Func<Result<EControllerResult>>? OnShowModal { get; set; }
    public List<string> Infos { get; } = new();

    public void ShowView() { }

    public Result<EControllerResult> ShowModalView() => OnShowModal?.Invoke() ?? new(EControllerResult.Canceled);

    public void RefreshView() { }

    public void ActivateView() { }

    public void OnClosingView() { }

    public DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        Infos.Add(info);
        return DialogResult.OK;
    }
}
