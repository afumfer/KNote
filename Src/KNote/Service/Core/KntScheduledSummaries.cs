using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Service.Core;

/// <summary>
/// The scheduled summaries of a repository (KNote Atlas, stage 3b, B16) in SystemValues, scope AI (protected from the generic commands):
/// AI_SCHEDULED_SUMMARIES, the schedules (JSON, written by its ProjectManager command and noted), and AI_SCHEDULED_SUMMARIES_STATE, where
/// each one is (JSON, written with a conditional update: the job of several installations and «Run now» at once; never noted). A value
/// that cannot be read is no value.
/// </summary>
internal static class KntScheduledSummaries
{
    public const int MaxAttempts = 5;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<ScheduledSummariesDto> ReadAsync(IKntService service)
    {
        var res = await service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiScheduledSummariesKey).ConfigureAwait(false);
        var schedules = Deserialize<ScheduledSummariesDto>(res.IsValid ? res.Entity?.Value : null) ?? new ScheduledSummariesDto();
        schedules.Schedules = (schedules.Schedules ?? new()).Where(s => s != null).ToList();
        foreach (var schedule in schedules.Schedules)
        {
            schedule.ConceptAttributeIds ??= new();
            schedule.EmailAddresses ??= new();
        }
        return schedules;
    }

    public static async Task<Result> WriteAsync(IKntService service, ScheduledSummariesDto schedules)
    {
        var value = JsonSerializer.Serialize(schedules, JsonOptions);
        var resStored = await service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiScheduledSummariesKey).ConfigureAwait(false);
        var stored = resStored.IsValid ? resStored.Entity : null;

        return stored != null
            ? await service.Repository.SystemValues.UpdateAsync(new SystemValueDto
            {
                SystemValueId = stored.SystemValueId, Scope = KntConst.AiScope, Key = KntConst.AiScheduledSummariesKey, Value = value
            }).ConfigureAwait(false)
            : await service.Repository.SystemValues.AddAsync(new SystemValueDto
            {
                SystemValueId = Guid.NewGuid(), Scope = KntConst.AiScope, Key = KntConst.AiScheduledSummariesKey, Value = value
            }).ConfigureAwait(false);
    }

    /// <summary>The state and the value as it is stored (null: there is none), the one a conditional update compares.</summary>
    public static async Task<(ScheduledSummariesStateDto State, string Stored)> ReadStateAsync(IKntService service)
    {
        var res = await service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiScheduledSummariesStateKey).ConfigureAwait(false);
        var stored = res.IsValid ? res.Entity?.Value : null;
        var state = Deserialize<ScheduledSummariesStateDto>(stored) ?? new ScheduledSummariesStateDto();
        state.Schedules = (state.Schedules ?? new()).Where(s => s != null).ToList();
        return (state, stored);
    }

    /// <summary>
    /// Applies a change to the state with a conditional update: read, change, write if nobody wrote meanwhile; if somebody did, again
    /// (MaxAttempts times). change returns false to write nothing. Whether it was written.
    /// </summary>
    public static async Task<bool> UpdateStateAsync(IKntService service, Func<ScheduledSummariesStateDto, bool> change)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var (state, stored) = await ReadStateAsync(service).ConfigureAwait(false);
            if (!change(state))
                return false;
            var res = await service.Repository.SystemValues.TryReplaceAsync(KntConst.AiScope, KntConst.AiScheduledSummariesStateKey, stored,
                JsonSerializer.Serialize(state, JsonOptions)).ConfigureAwait(false);
            if (res.IsValid && res.Entity)
                return true;
        }
        return false;
    }

    /// <summary>The state of a schedule put in the list (in place of the one it had).</summary>
    public static void Put(ScheduledSummariesStateDto state, ScheduledSummaryStateDto schedule)
    {
        state.Schedules.RemoveAll(s => s.ScheduleId == schedule.ScheduleId);
        state.Schedules.Add(schedule);
    }

    private static T Deserialize<T>(string json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
