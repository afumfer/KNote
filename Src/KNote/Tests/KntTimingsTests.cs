using KNote.Service.Core;

namespace KNote.Tests;

/// <summary>KntTimings (T.0 of the background jobs): a phase is reported only while a host listens, and once.</summary>
[TestClass]
public class KntTimingsTests
{
    [TestCleanup]
    public void Cleanup() => KntTimings.Listener = null;

    [TestMethod]
    public void Measure_WithoutListener_DoesNothing()
    {
        using (KntTimings.Measure("nobody listens"))
        {
        }

        Assert.IsNull(KntTimings.Listener);
    }

    [TestMethod]
    public void Measure_WithListener_ReportsThePhaseOnce()
    {
        var reported = new List<(string Name, TimeSpan Elapsed)>();
        KntTimings.Listener = (name, elapsed) => reported.Add((name, elapsed));

        using (KntTimings.Measure("a phase"))
            Thread.Sleep(20);

        Assert.AreEqual(1, reported.Count);
        Assert.AreEqual("a phase", reported[0].Name);
        Assert.IsTrue(reported[0].Elapsed >= TimeSpan.FromMilliseconds(15), $"Elapsed {reported[0].Elapsed}");
    }

    [TestMethod]
    public void Measure_ListenerThatThrows_DoesNotBreakTheWork()
    {
        KntTimings.Listener = (_, _) => throw new InvalidOperationException("broken listener");

        using (KntTimings.Measure("a phase"))
        {
        }
    }

    [TestMethod]
    public void Measure_StartedBeforeTheListener_IsNotReported()
    {
        var reported = 0;
        var phase = KntTimings.Measure("started unmeasured");
        KntTimings.Listener = (_, _) => reported++;

        phase.Dispose();

        Assert.AreEqual(0, reported);
    }
}
