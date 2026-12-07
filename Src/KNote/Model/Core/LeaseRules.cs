using System;
using KNote.Model.Jobs;

namespace KNote.Model;

/// <summary>
/// The lease of a job in a repository (KNote's job engine, J3): only the installation that holds it does the job, so two that open the
/// same database (the Server and a desktop app, two desktop apps) do not do it twice. In UTC.
/// - Sticky: its holder renews it while it lives (also without work), for Duration, when half of it is gone (NeedsRenewal, T33).
/// - Nobody takes a lease still valid. When it expires (its holder stopped or hung), a Server takes it at once and a desktop app waits
///   DesktopExtraWait more: with both alive, the Server always does it.
/// - The clocks of two computers are not the same: a lease of another one is still valid ClockMargin after its end.
/// - Released when its holder stops cleanly.
/// </summary>
public static class LeaseRules
{
    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ClockMargin = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan DesktopExtraWait = TimeSpan.FromMinutes(2);

    /// <summary>Who asks for a lease: its installation, computer, kind of host and user.</summary>
    public sealed record Holder(string InstallationId, string Computer, EnumJobHosts Host, string UserName);

    public static bool IsMine(JobLeaseDto lease, Holder me) =>
        lease != null && me != null && string.Equals(lease.InstallationId, me.InstallationId, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether another installation still holds it, for me: with the margin of the clocks and, for a desktop app, the extra wait.</summary>
    public static bool IsHeldByAnother(JobLeaseDto lease, Holder me, DateTime nowUtc)
    {
        if (lease == null || IsMine(lease, me))
            return false;
        return nowUtc < FreeFor(lease, me);
    }

    /// <summary>
    /// When I can take a lease of another installation if it is not renewed (UTC): its end, the margin of the clocks and, for a desktop app,
    /// the extra wait. A holder that is alive renews it before, so it moves.
    /// </summary>
    public static DateTime FreeFor(JobLeaseDto lease, Holder me) =>
        lease.Until + ClockMargin + (me?.Host == EnumJobHosts.Server ? TimeSpan.Zero : DesktopExtraWait);

    /// <summary>Whether I can take it (or renew it): it is free, mine or expired for me.</summary>
    public static bool CanTake(JobLeaseDto lease, Holder me, DateTime nowUtc) => me != null && !IsHeldByAnother(lease, me, nowUtc);

    /// <summary>The lease taken or renewed now, until now + Duration.</summary>
    public static JobLeaseDto Take(Holder me, DateTime nowUtc) => new()
    {
        InstallationId = me.InstallationId, Computer = me.Computer, Host = me.Host, UserName = me.UserName, Until = nowUtc + Duration
    };

    /// <summary>
    /// Whether my lease has to be written again now (T33): it is not mine, or half of its time is gone. A lease renewed at each tick
    /// wrote the state of its job every 30 s in each repository; this way, once every 5 minutes.
    /// </summary>
    public static bool NeedsRenewal(JobLeaseDto lease, Holder me, DateTime nowUtc) =>
        !IsMine(lease, me) || lease.Until - nowUtc < TimeSpan.FromTicks(Duration.Ticks / 2);

    /// <summary>What is left after I release it: nothing if it was mine, the other's if not.</summary>
    public static JobLeaseDto Release(JobLeaseDto lease, Holder me) => IsMine(lease, me) ? null : lease;
}
