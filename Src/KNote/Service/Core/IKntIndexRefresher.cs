namespace KNote.Service.Core;

/// <summary>
/// Who brings the semantic index up to date in the background (KNote's background jobs, J6, T5, T14): the host of each app (its job
/// engine, the IndexRefreshJob of the repository of the service: one at most, queued or running). The search by meaning, the similar notes
/// of a note and «Talks about…» of a selection ask it instead of indexing inside the request.
/// </summary>
public interface IKntIndexRefresher
{
    /// <summary>Asks for the quick update of the pending notes of the repository of the service. True: it is queued or running.</summary>
    bool Request(IKntService service);

    /// <summary>
    /// A note of the repository of the service changed (stage 3a, A3): the maintenance of the index (IndexMaintenanceJob) runs a while
    /// after, and each change postpones it (the index waits until the editing ends). The engine does nothing with it while the maintenance
    /// is off or another installation holds it.
    /// </summary>
    void Nudge(IKntService service)
    {
    }
}
