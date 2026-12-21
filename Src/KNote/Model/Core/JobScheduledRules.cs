using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Jobs;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The tab Scheduled of the panel «Background jobs» (KNote's background jobs, T.3b), common to both apps: the periodic jobs of a
/// repository that this installation runs (with their settings, saved or by default) and, only seen, the ones with a state in the
/// repository that another installation runs (T35); who takes care of each one (its lease, or the installation that runs it); and the
/// settings an Admin saves (T34: a job left as its defaults is not kept, so its defaults go on ruling).
/// </summary>
public static class JobScheduledRules
{
    /// <summary>A periodic job of a repository registered in this installation: its kind, whether it needs a lease, its default settings.</summary>
    public sealed record Periodic(string Kind, bool NeedsLease, JobSettingsDto Defaults);

    /// <summary>
    /// The rows of a repository: the periodic jobs of this installation (here), then the ones of another installation with a state in the
    /// repository; each one with how it is in this installation's engine (snapshot: its live jobs and its periodic slots).
    /// </summary>
    public static List<JobScheduledDto> Rows(Guid repositoryId, IEnumerable<Periodic> here, JobsSettingsDto settings, IEnumerable<JobStateDto> states,
        IEnumerable<JobSnapshotDto> snapshot, LeaseRules.Holder me, DateTime nowUtc)
    {
        settings ??= new JobsSettingsDto();
        var stateList = (states ?? Enumerable.Empty<JobStateDto>()).Where(s => !string.IsNullOrEmpty(s?.Kind)).ToList();
        var jobs = (snapshot ?? Enumerable.Empty<JobSnapshotDto>()).Where(j => j?.RepositoryId == repositoryId).ToList();
        var hereList = (here ?? Enumerable.Empty<Periodic>()).ToList();

        var rows = new List<JobScheduledDto>();
        foreach (var periodic in hereList)
        {
            var state = stateList.FirstOrDefault(s => SameKind(s.Kind, periodic.Kind));
            // A live job (queued or running) tells more than its slot.
            var job = jobs.Where(j => SameKind(j.Kind, periodic.Kind))
                .OrderBy(j => j.State is EnumJobState.Running ? 0 : j.State is EnumJobState.Ready ? 1 : 2)
                .FirstOrDefault();
            rows.Add(new JobScheduledDto
            {
                Kind = periodic.Kind,
                RepositoryId = repositoryId,
                RunsHere = true,
                Settings = settings.For(periodic.Kind, periodic.Defaults),
                // The slot of this installation also remembers its runs with nothing to do, only in memory (T12).
                LastRun = Newest(state?.LastRun, RunOf(job)),
                NextDue = job?.NextDue,
                State = job?.State,
                Reason = job?.Reason,
                HandledBy = HandledBy(true, periodic.NeedsLease, state, me, nowUtc),
                Progress = OtherProgress(state, me, nowUtc)
            });
        }

        foreach (var state in stateList.Where(s => !hereList.Any(p => SameKind(p.Kind, s.Kind))).OrderBy(s => JobTexts.KindName(s.Kind)))
        {
            var saved = settings.Jobs?.FirstOrDefault(j => SameKind(j.Kind, state.Kind));
            rows.Add(new JobScheduledDto
            {
                Kind = state.Kind,
                RepositoryId = repositoryId,
                RunsHere = false,
                Settings = saved?.Copy(),
                LastRun = state.LastRun,
                HandledBy = HandledBy(false, false, state, me, nowUtc),
                Progress = OtherProgress(state, me, nowUtc)
            });
        }
        return rows;
    }

    /// <summary>
    /// Who takes care of a periodic job, for this installation (me): the holder of its lease; without a lease, this installation (if it runs
    /// it) or the one of its last run.
    /// </summary>
    public static string HandledBy(bool runsHere, bool needsLease, JobStateDto state, LeaseRules.Holder me, DateTime nowUtc)
    {
        var lease = state?.Lease;
        if (needsLease || lease != null)
        {
            if (lease != null && LeaseRules.IsMine(lease, me))
                return This(me);
            if (lease != null && nowUtc < lease.Until + LeaseRules.ClockMargin)
                return Other(lease.Host, lease.Computer, lease.UserName);
            if (runsHere)
                return JobTexts.NobodyNow;
        }
        if (runsHere)
            return This(me);
        return state?.LastRun is { } run && !string.IsNullOrEmpty(run.Computer)
            ? $"{JobTexts.AnotherInstallation} ({run.Computer})"
            : JobTexts.AnotherInstallation;
    }

    /// <summary>How the job goes in another installation, from the progress of its last heartbeat (empty if it does not run there).</summary>
    public static string OtherProgress(JobStateDto state, LeaseRules.Holder me, DateTime nowUtc)
    {
        var progress = state?.Progress;
        if (progress == null || string.Equals(progress.InstallationId, me?.InstallationId, StringComparison.OrdinalIgnoreCase))
            return "";
        var amount = progress.Total > 0 ? $"{progress.Done:N0} of {progress.Total:N0}" : progress.Done > 0 ? $"{progress.Done:N0}" : "";
        var what = string.Join(" · ", new[] { progress.Text, amount }.Where(t => !string.IsNullOrWhiteSpace(t)));
        var ago = JobTexts.Ago(nowUtc - progress.At);
        return what.Length > 0 ? string.Format(KntTexts.JobScheduled_RunningIn, progress.Computer, what, ago) : string.Format(KntTexts.JobScheduled_RunningIn2, progress.Computer, ago);
    }

    /// <summary>
    /// The settings of the repository with the ones an Admin edited (T34): each edited job replaces its saved one, and a job left as its
    /// defaults is removed (its defaults, which can change with the installation, go on ruling). The jobs not edited stay as they were.
    /// </summary>
    public static JobsSettingsDto Merge(JobsSettingsDto saved, IEnumerable<JobSettingsDto> edited, IEnumerable<Periodic> defaults)
    {
        // The kept ones without the window of a time of the day (saved before it went only with «every N minutes»): it would refuse the save.
        var jobs = (saved?.Jobs ?? new List<JobSettingsDto>()).Where(j => j != null).Select(Effective).ToList();
        var defaultList = (defaults ?? Enumerable.Empty<Periodic>()).ToList();
        foreach (var job in (edited ?? Enumerable.Empty<JobSettingsDto>()).Where(j => j != null))
        {
            jobs.RemoveAll(j => SameKind(j.Kind, job.Kind));
            var defaultSettings = defaultList.FirstOrDefault(p => SameKind(p.Kind, job.Kind))?.Defaults;
            var copy = job.Copy();
            if (defaultSettings == null || !SameSettings(copy, defaultSettings))
                jobs.Add(copy);
        }
        return new JobsSettingsDto { Jobs = jobs };
    }

    private static JobSettingsDto Effective(JobSettingsDto job)
    {
        var copy = job.Copy();
        copy.Schedule = copy.Schedule.Effective();
        return copy;
    }

    /// <summary>Whether two settings of a job say the same (its kind apart).</summary>
    public static bool SameSettings(JobSettingsDto a, JobSettingsDto b)
    {
        if (a == null || b == null)
            return a == b;
        var x = a.Copy();
        var y = b.Copy();
        x.Kind = y.Kind = null;
        x.Schedule.Days = x.Schedule.Days.Distinct().OrderBy(d => d).ToList();
        y.Schedule.Days = y.Schedule.Days.Distinct().OrderBy(d => d).ToList();
        return new JobsSettingsDto { Jobs = { x } }.ToJson() == new JobsSettingsDto { Jobs = { y } }.ToJson();
    }

    private static string This(LeaseRules.Holder me) => me?.Host == EnumJobHosts.Server ? JobTexts.ThisServer : JobTexts.ThisComputer;

    private static string Other(EnumJobHosts host, string computer, string userName) =>
        host == EnumJobHosts.Server ? $"{JobTexts.TheServer} ({computer})"
        : $"{JobTexts.AnotherComputer} ({computer}{(string.IsNullOrEmpty(userName) ? "" : $", {userName}")})";

    private static JobRunDto RunOf(JobSnapshotDto job) =>
        job?.Result is EnumJobRunResult result && job.Started is DateTime started
            ? new JobRunDto { Started = started, Ended = job.Ended, Result = result, Message = job.Message }
            : null;

    private static JobRunDto Newest(JobRunDto a, JobRunDto b) => a == null ? b : b == null ? a : a.Started >= b.Started ? a : b;

    private static bool SameKind(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
