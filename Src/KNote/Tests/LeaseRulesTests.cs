using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Tests;

/// <summary>LeaseRules (KNote's job engine, J3): only one installation does a job; nobody takes a valid lease; the Server goes first.</summary>
[TestClass]
public class LeaseRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);
    private static readonly LeaseRules.Holder Server = new("server-1", "SRV", EnumJobHosts.Server, null);
    private static readonly LeaseRules.Holder Desktop = new("desktop-1", "LAPTOP", EnumJobHosts.Desktop, "armando");
    private static readonly LeaseRules.Holder OtherDesktop = new("desktop-2", "PC", EnumJobHosts.Desktop, "ana");

    [TestMethod]
    public void AFreeLease_IsTaken_ForItsDuration()
    {
        Assert.IsTrue(LeaseRules.CanTake(null, Desktop, Now));

        var lease = LeaseRules.Take(Desktop, Now);

        Assert.AreEqual(("desktop-1", "LAPTOP", EnumJobHosts.Desktop, "armando"), (lease.InstallationId, lease.Computer, lease.Host, lease.UserName));
        Assert.AreEqual(Now + LeaseRules.Duration, lease.Until);
        Assert.IsTrue(LeaseRules.IsMine(lease, Desktop));
    }

    [TestMethod]
    public void Mine_IsRenewed_AndNobodyTakesItWhileItIsValid()
    {
        var lease = LeaseRules.Take(Desktop, Now);

        Assert.IsTrue(LeaseRules.CanTake(lease, Desktop, Now.AddMinutes(9)), "renewed by its holder");
        Assert.IsFalse(LeaseRules.CanTake(lease, OtherDesktop, Now.AddMinutes(9)));
        Assert.IsFalse(LeaseRules.CanTake(lease, Server, Now.AddMinutes(9)), "not even the Server takes a valid lease");
        Assert.IsTrue(LeaseRules.IsHeldByAnother(lease, Server, Now.AddMinutes(9)));
    }

    [TestMethod]
    public void Expired_TheServerTakesItAtOnce_AndADesktopAppWaitsMore()
    {
        var lease = LeaseRules.Take(OtherDesktop, Now);
        var expired = lease.Until + LeaseRules.ClockMargin;

        Assert.IsFalse(LeaseRules.CanTake(lease, Server, expired.AddSeconds(-1)), "the margin of the clocks");
        Assert.IsTrue(LeaseRules.CanTake(lease, Server, expired));
        Assert.IsFalse(LeaseRules.CanTake(lease, Desktop, expired), "a desktop app waits more");
        Assert.IsTrue(LeaseRules.CanTake(lease, Desktop, expired + LeaseRules.DesktopExtraWait));
    }

    [TestMethod]
    public void ALeaseOfAnother_SaysUntilWhenItKeepsTheJob_ForEachKindOfHost()
    {
        // 3a.2: a Server stopped without releasing its lease (Stop in Visual Studio) keeps it some minutes; the panel says until when.
        var lease = LeaseRules.Take(Server, Now);

        Assert.AreEqual(lease.Until + LeaseRules.ClockMargin + LeaseRules.DesktopExtraWait, LeaseRules.FreeFor(lease, Desktop));
        Assert.AreEqual(lease.Until + LeaseRules.ClockMargin, LeaseRules.FreeFor(LeaseRules.Take(Desktop, Now), Server));
        Assert.IsTrue(LeaseRules.IsHeldByAnother(lease, Desktop, LeaseRules.FreeFor(lease, Desktop).AddSeconds(-1)));
        Assert.IsFalse(LeaseRules.IsHeldByAnother(lease, Desktop, LeaseRules.FreeFor(lease, Desktop)));

        var until = LeaseRules.FreeFor(lease, Desktop).ToLocalTime().ToString("t");
        Assert.AreEqual($"The Server keeps this job until {until}", JobTexts.HeldBy(lease, Desktop));
        Assert.AreEqual("The Server keeps this job", JobTexts.HeldBy(lease), "without who asks, no time");
        StringAssert.StartsWith(JobTexts.HeldBy(LeaseRules.Take(OtherDesktop, Now), Desktop), "Another computer keeps this job (PC, ana) until ");
    }

    [TestMethod]
    public void Mine_IsRenewedWhenHalfOfItIsGone_NotAtEachTick()
    {
        var lease = LeaseRules.Take(Desktop, Now);
        var half = TimeSpan.FromTicks(LeaseRules.Duration.Ticks / 2);

        Assert.IsFalse(LeaseRules.NeedsRenewal(lease, Desktop, Now.AddSeconds(30)), "T33: not at each tick");
        Assert.IsFalse(LeaseRules.NeedsRenewal(lease, Desktop, Now + half - TimeSpan.FromSeconds(1)));
        Assert.IsTrue(LeaseRules.NeedsRenewal(lease, Desktop, Now + half + TimeSpan.FromSeconds(1)));
        Assert.IsTrue(LeaseRules.NeedsRenewal(lease, OtherDesktop, Now), "not mine: it has to be taken");
        Assert.IsTrue(LeaseRules.NeedsRenewal(null, Desktop, Now));
    }

    [TestMethod]
    public void Released_OnlyIfItIsMine()
    {
        var lease = LeaseRules.Take(Server, Now);

        Assert.IsNull(LeaseRules.Release(lease, Server));
        Assert.AreSame(lease, LeaseRules.Release(lease, Desktop));
        Assert.IsFalse(LeaseRules.IsMine(null, Desktop));
    }
}
