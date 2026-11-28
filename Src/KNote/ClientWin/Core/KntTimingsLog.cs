using System.Diagnostics;
using KNote.Service.Core;

namespace KNote.ClientWin.Core;

/// <summary>
/// The measure of what blocks the app (KNote's background jobs, T.0), only with the environment variable KNOTE_TIMINGS=1. It
/// writes to KNoteTimings.log, in the user's data folder (AppUserDataPath), one line for each of these:
/// - «blocked»: the UI thread did not answer for more than BlockedThreshold (a thread of its own asks it every 100 ms);
/// - «command»: a command of the Service that took MinCommandDuration or more, and whether it ended on the UI thread;
/// - «phase»: a long phase inside a command or a use case (KntTimings.Measure).
/// Off, nothing of this exists: KntTimings has no listener and no thread is started.
/// </summary>
public sealed class KntTimingsLog : IDisposable
{
    public const string Variable = "KNOTE_TIMINGS";
    public const string FileName = "KNoteTimings.log";

    public static readonly TimeSpan BlockedThreshold = TimeSpan.FromMilliseconds(250);
    public static readonly TimeSpan MinCommandDuration = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly object _lock = new();
    private readonly StreamWriter _writer;
    private readonly Store _store;
    private readonly SynchronizationContext _uiContext;
    private readonly int _uiThreadId;
    private readonly Thread _watch;
    private volatile bool _stopped;

    public static bool Requested => Environment.GetEnvironmentVariable(Variable) == "1";

    /// <summary>The log, if KNOTE_TIMINGS=1; null if not. It has to be called on the UI thread, with its context installed.</summary>
    public static KntTimingsLog StartIfRequested(Store store)
    {
        if (!Requested || SynchronizationContext.Current == null)
            return null;
        AppUserDataPath.EnsureExists();
        return new KntTimingsLog(store, Path.Combine(AppUserDataPath.Directory, FileName));
    }

    private KntTimingsLog(Store store, string path)
    {
        _store = store;
        _uiContext = SynchronizationContext.Current;
        _uiThreadId = Environment.CurrentManagedThreadId;
        _writer = new StreamWriter(path, append: true) { AutoFlush = true };
        _writer.WriteLine();
        _writer.WriteLine($"=== KNote started {DateTime.Now:yyyy-MM-dd HH:mm:ss}, {Environment.MachineName}, {Environment.ProcessorCount} processors");

        KntTimings.Listener = Phase;
        _store.Events.Subscribe<ServiceCommandExecuted>(CommandExecuted);
        _watch = new Thread(WatchUiThread) { IsBackground = true, Name = "KNote timings" };
        _watch.Start();
    }

    /// <summary>A phase measured by hand (Program, the use cases): the same line as KntTimings.Measure.</summary>
    public static void Mark(string name, TimeSpan elapsed) => KntTimings.Listener?.Invoke(name, elapsed);

    private bool OnUiThread => Environment.CurrentManagedThreadId == _uiThreadId;

    private void Phase(string name, TimeSpan elapsed) => Write(OnUiThread ? "UI" : "bg", "phase", elapsed, name);

    private void CommandExecuted(ServiceCommandExecuted e)
    {
        if (e.Args.Duration < MinCommandDuration)
            return;
        var repository = _store.GetServiceRef(e.Args.Service.IdServiceRef)?.Name;
        Write(OnUiThread ? "UI" : "bg", "command", e.Args.Duration, $"{e.Args.CommandName} ({repository}, {e.Args.Outcome})");
    }

    // Asks the UI thread to run an empty piece of work and measures how long it takes to get to it.
    private void WatchUiThread()
    {
        while (!_stopped)
        {
            var posted = Stopwatch.GetTimestamp();
            using var done = new ManualResetEventSlim();
            try
            {
                _uiContext.Post(_ => done.Set(), null);
            }
            catch
            {
                return;  // The UI is gone.
            }
            while (!done.Wait(PollInterval))
                if (_stopped)
                    return;

            var elapsed = Stopwatch.GetElapsedTime(posted);
            if (elapsed > BlockedThreshold)
                Write("--", "blocked", elapsed, "the UI did not answer");
            Thread.Sleep(PollInterval);
        }
    }

    private void Write(string thread, string kind, TimeSpan elapsed, string text)
    {
        lock (_lock)
        {
            if (_stopped)
                return;
            _writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff}  {thread,-2}  {kind,-7}  {elapsed.TotalMilliseconds,8:N0} ms  {text}");
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_stopped)
                return;
            _stopped = true;
            KntTimings.Listener = null;
            _store.Events.Unsubscribe<ServiceCommandExecuted>(CommandExecuted);
            _writer.WriteLine($"=== KNote finalized {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _writer.Dispose();
        }
    }
}
