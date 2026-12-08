using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Jobs;

namespace KNote.Model;

/// <summary>
/// The rules of the panel «Background jobs» and of its indicator (KNote's background jobs, T.2b), common to both apps: what the tab Now
/// shows, what the indicator counts (T15: a job running for IndicatorDelay, so that the check of the alarms, a few milliseconds every few
/// seconds, does not make it blink) and who can cancel a job (whoever asked for it; an Admin, any).
/// </summary>
public static class JobPanelRules
{
    public static readonly TimeSpan IndicatorDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The tab Scheduled is read again this often while it is shown (3a.2): who keeps each job changes without a change of a job (a lease
    /// that expires, another installation that takes it), and so do the times of «Last run».
    /// </summary>
    public static readonly TimeSpan ScheduledRefresh = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The tab Now: what runs and what is queued (not the periodic jobs that are only scheduled or waiting for their time: Scheduled, T.3).
    /// What runs first, then the queue of each lane in its order.
    /// </summary>
    public static List<JobSnapshotDto> Now(IEnumerable<JobSnapshotDto> jobs) =>
        (jobs ?? Enumerable.Empty<JobSnapshotDto>())
            .Where(IsNow)
            .OrderBy(j => j.State == EnumJobState.Running ? 0 : 1)
            .ThenBy(j => j.Lane)
            .ThenBy(j => j.QueuePosition ?? int.MaxValue)
            .ThenBy(j => j.Started ?? j.Enqueued)
            .ToList();

    public static bool IsNow(JobSnapshotDto job) => job != null && job.State is EnumJobState.Running or EnumJobState.Ready;

    /// <summary>The jobs the indicator counts at utcNow: the ones running for IndicatorDelay at least.</summary>
    public static int Running(IEnumerable<JobSnapshotDto> jobs, DateTime utcNow) =>
        (jobs ?? Enumerable.Empty<JobSnapshotDto>()).Count(j => j?.State == EnumJobState.Running && j.Started is DateTime started &&
            utcNow - started >= IndicatorDelay);

    /// <summary>When the indicator has to look again (the first running job not counted yet reaches IndicatorDelay); null, never.</summary>
    public static DateTime? NextCheck(IEnumerable<JobSnapshotDto> jobs, DateTime utcNow)
    {
        var next = (jobs ?? Enumerable.Empty<JobSnapshotDto>())
            .Where(j => j?.State == EnumJobState.Running && j.Started is DateTime started && utcNow - started < IndicatorDelay)
            .Select(j => j.Started!.Value + IndicatorDelay)
            .DefaultIfEmpty()
            .Min();
        return next == default ? null : next;
    }

    /// <summary>Whether a user can cancel a job of the panel: one that runs or is queued, asked for by him; an Admin, any.</summary>
    public static bool CanCancel(JobSnapshotDto job, string userName, bool isAdmin) =>
        IsNow(job) && (isAdmin || (!job.Automatic && !string.IsNullOrEmpty(job.RequestedBy) && !string.IsNullOrEmpty(userName) &&
            string.Equals(job.RequestedBy, userName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>A job changed: the list of the panel with it in its place (removed when it is no longer of Now).</summary>
    public static List<JobSnapshotDto> Apply(IEnumerable<JobSnapshotDto> jobs, JobSnapshotDto changed)
    {
        var list = (jobs ?? Enumerable.Empty<JobSnapshotDto>()).Where(j => j.JobId != changed?.JobId).ToList();
        if (IsNow(changed))
            list.Add(changed);
        return Now(list);
    }
}
