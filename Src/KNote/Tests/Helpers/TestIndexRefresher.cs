using KNote.Service.Core;

namespace KNote.Tests.Helpers;

/// <summary>
/// The host's refresher of the semantic index in the service tests (J6, T14): it only counts the requests (the search never indexes
/// inside the request). The update itself, as IndexRefreshJob does it, is SemanticIndexFixture.RefreshAsync.
/// </summary>
internal sealed class TestIndexRefresher : IKntIndexRefresher
{
    public int Requests { get; private set; }

    public bool Request(IKntService service)
    {
        Requests++;
        return true;
    }

    // Stage 3a, A3: the notes marked as changed (each save of a note that is indexed).
    public int Nudges { get; private set; }

    public void Nudge(IKntService service) => Nudges++;
}
