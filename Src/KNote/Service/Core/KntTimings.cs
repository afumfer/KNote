using System;
using System.Diagnostics;

namespace KNote.Service.Core;

/// <summary>
/// How long the long phases of some commands take, to measure what blocks the apps (KNote's background jobs, T.0). It does
/// nothing unless a host listens: ClientWin with KNOTE_TIMINGS=1 (Core/KntTimingsLog), which writes them to its own file.
/// </summary>
public static class KntTimings
{
    // The phase and how long it took, called on the thread that ends it. Null: nobody measures.
    public static Action<string, TimeSpan> Listener { get; set; }

    /// <summary>using (KntTimings.Measure("…")) { … }: the time until the end of the block, only if someone listens.</summary>
    public static Phase Measure(string name) => Listener == null ? default : new Phase(name, Stopwatch.GetTimestamp());

    public readonly struct Phase : IDisposable
    {
        private readonly string _name;
        private readonly long _start;

        internal Phase(string name, long start)
        {
            _name = name;
            _start = start;
        }

        public void Dispose()
        {
            if (_name == null)
                return;
            try
            {
                Listener?.Invoke(_name, Stopwatch.GetElapsedTime(_start));
            }
            catch
            {
                // Measuring never makes the measured work fail.
            }
        }
    }
}
