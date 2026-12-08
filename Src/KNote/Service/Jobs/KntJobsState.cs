using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;

namespace KNote.Service.Jobs;

/// <summary>
/// The table of the background jobs of a repository (SystemValues, scope JOBS, protected): its settings (SETTINGS) and the state of
/// each periodic job (STATE:&lt;kind&gt;). The state is only written here, by the engine, with a conditional update (compare and swap:
/// if another installation wrote first, it is read again and the change is applied again), and it is never noted in the history.
/// A value that cannot be read is no value.
/// </summary>
internal static class KntJobsState
{
    public const int MaxAttempts = 5;

    public static string StateKey(string kind) => KntConst.JobsStateKeyPrefix + kind;

    public static bool IsStateKey(string key) =>
        key != null && key.StartsWith(KntConst.JobsStateKeyPrefix, StringComparison.OrdinalIgnoreCase);

    public static async Task<JobsSettingsDto> ReadSettingsAsync(IKntService service)
    {
        var res = await service.Repository.SystemValues.GetAsync(KntConst.JobsScope, KntConst.JobsSettingsKey).ConfigureAwait(false);
        return JobsSettingsDto.FromJson(res.IsValid ? res.Entity?.Value : null);
    }

    /// <summary>The state of a job and the value as it is stored (null: there is none), the one a conditional update compares.</summary>
    public static async Task<(JobStateDto State, string Stored)> ReadStateAsync(IKntService service, string kind)
    {
        var res = await service.Repository.SystemValues.GetAsync(KntConst.JobsScope, StateKey(kind)).ConfigureAwait(false);
        var stored = res.IsValid ? res.Entity?.Value : null;
        return (JobStateDto.FromJson(stored) ?? new JobStateDto { Kind = kind }, stored);
    }

    public static async Task<List<JobStateDto>> ReadStatesAsync(IKntService service)
    {
        var res = await service.Repository.SystemValues.GetAllAsync().ConfigureAwait(false);
        return ((res.IsValid ? res.Entity : null) ?? new List<SystemValueDto>())
            .Where(v => string.Equals(v.Scope, KntConst.JobsScope, StringComparison.OrdinalIgnoreCase) && IsStateKey(v.Key))
            .Select(v => JobStateDto.FromJson(v.Value))
            .Where(s => s != null)
            .OrderBy(s => s.Kind, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Who keeps a periodic job of the repository now (stage 3a, A8: «the maintenance is active»): its lease, if the job is on in the
    /// repository (its settings, or defaults when nothing was saved) and the lease is still valid (with the margin of the clocks), of any
    /// installation; null otherwise. A failure to read is null: without maintenance, everything goes on as always.
    /// </summary>
    public static async Task<JobLeaseDto> KeeperAsync(IKntService service, string kind, JobSettingsDto defaults, DateTime? nowUtc = null)
    {
        try
        {
            var settings = (await ReadSettingsAsync(service).ConfigureAwait(false)).For(kind, defaults);
            if (!settings.Enabled)
                return null;
            var lease = (await ReadStateAsync(service, kind).ConfigureAwait(false)).State.Lease;
            return lease != null && (nowUtc ?? DateTime.UtcNow) < lease.Until + LeaseRules.ClockMargin ? lease : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Why this installation cannot do now the work of a maintenance job of the repository (stage 3a, A4: its Staff commands check it
    /// again, so they do nothing outside the engine): it is off, or its lease is not this installation's. Null: it can.
    /// </summary>
    public static async Task<string> CannotMaintainAsync(IKntService service, string kind, JobSettingsDto defaults)
    {
        var settings = (await ReadSettingsAsync(service).ConfigureAwait(false)).For(kind, defaults);
        if (!settings.Enabled)
            return JobTexts.TurnedOff;
        var host = service.JobHost;
        var lease = (await ReadStateAsync(service, kind).ConfigureAwait(false)).State.Lease;
        var me = host == null ? null : new LeaseRules.Holder(host.InstallationId, host.Computer, host.Kind, host.UserName);
        if (me == null || !LeaseRules.IsMine(lease, me))
            return lease != null ? JobTexts.HeldBy(lease, me) : JobTexts.NotHeldHere;
        return null;
    }

    /// <summary>
    /// Applies a change to the state of a job with a conditional update: read, change, write if nobody wrote meanwhile; if somebody
    /// did, again (MaxAttempts times). change returns null to write nothing (the state read says it cannot be done, a lease of another
    /// one). The state written, or null if nothing was written.
    /// </summary>
    public static async Task<JobStateDto> UpdateStateAsync(IKntService service, string kind, Func<JobStateDto, JobStateDto> change)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var (state, stored) = await ReadStateAsync(service, kind).ConfigureAwait(false);
            var changed = change(state);
            if (changed == null)
                return null;
            changed.Kind = kind;
            var res = await service.Repository.SystemValues
                .TryReplaceAsync(KntConst.JobsScope, StateKey(kind), stored, changed.ToJson()).ConfigureAwait(false);
            if (res.IsValid && res.Entity)
                return changed;
        }
        return null;
    }
}
