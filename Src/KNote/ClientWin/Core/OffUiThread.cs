namespace KNote.ClientWin.Core;

/// <summary>
/// A call to the Service off the UI thread (KNote's background jobs, T.0, rule F3). With Sqlite, the async methods of the repositories
/// run synchronously: awaited from a handler of WinForms, the whole query runs on the UI thread and the window does not answer until it
/// ends. Here the call runs on the thread pool and what goes after the await comes back to the UI thread, as always, so the controllers
/// and the views do not change. The ambits of the Service (KntAuthorizationBypass, KntHistoryOrigin) are AsyncLocal and go with the
/// call; each operation of the repositories opens its own connection.
/// </summary>
public static class OffUiThread
{
    public static Task<T> RunAsync<T>(Func<Task<T>> call) => Task.Run(call);

    public static Task RunAsync(Func<Task> call) => Task.Run(call);
}
