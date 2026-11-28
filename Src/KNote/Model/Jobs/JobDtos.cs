using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KNote.Model.Jobs;

// The table of the background jobs of a repository (J2), in SystemValues, scope JOBS: the settings of its periodic jobs (SETTINGS,
// saved by an Admin) and the state of each one (STATE:<kind>, only written by the engine). Times in UTC, except the hours of a
// schedule, which are the local hours of each installation.

/// <summary>When a periodic job is due (JobScheduleRules): every N minutes, at a time of the day, inside a window, on some days.</summary>
public class JobScheduleDto
{
    // Every N minutes since its last run.
    public int? EveryMinutes { get; set; }

    // Once a day at this local time (then EveryMinutes is not used); a run missed (the app was closed) is made once, as soon as it can.
    public TimeSpan? At { get; set; }

    // Only inside this local window (it can cross midnight: 22:00–06:00); both or none.
    public TimeSpan? WindowFrom { get; set; }
    public TimeSpan? WindowTo { get; set; }

    // Only these days (of the start of the window, or of At); empty: every day.
    public List<DayOfWeek> Days { get; set; } = new();

    [JsonIgnore]
    public bool HasWindow => WindowFrom.HasValue && WindowTo.HasValue;

    public JobScheduleDto Copy() => new()
    {
        EveryMinutes = EveryMinutes, At = At, WindowFrom = WindowFrom, WindowTo = WindowTo, Days = (Days ?? new()).ToList()
    };

    /// <summary>Why the schedule is not valid, or null.</summary>
    public string GetErrorMessage()
    {
        if (At == null && EveryMinutes == null)
            return "A schedule needs a time of the day or a number of minutes.";
        if (EveryMinutes is < 1 or > 10080)
            return "The minutes of a schedule go from 1 to 10080 (a week).";
        if (At is { } at && (at < TimeSpan.Zero || at >= TimeSpan.FromDays(1)))
            return "The time of a schedule is a time of the day.";
        if (WindowFrom.HasValue != WindowTo.HasValue)
            return "A window needs its start and its end.";
        if (HasWindow && (WindowFrom < TimeSpan.Zero || WindowFrom >= TimeSpan.FromDays(1) || WindowTo < TimeSpan.Zero
            || WindowTo >= TimeSpan.FromDays(1) || WindowFrom == WindowTo))
            return "A window goes from one time of the day to another.";
        return null;
    }
}

/// <summary>The settings of a periodic job in a repository: on or off, its schedule, the most it does in a run and its own options.</summary>
public class JobSettingsDto
{
    public string Kind { get; set; }
    public bool Enabled { get; set; } = true;
    public JobScheduleDto Schedule { get; set; } = new();

    // The most items of a run (notes, resources...); null: the job's own limit. More left is MoreWork: back to the queue.
    public int? MaxItems { get; set; }

    public Dictionary<string, string> Options { get; set; } = new();

    public JobSettingsDto Copy() => new()
    {
        Kind = Kind, Enabled = Enabled, Schedule = (Schedule ?? new()).Copy(), MaxItems = MaxItems,
        Options = new Dictionary<string, string>(Options ?? new())
    };

    public string GetErrorMessage()
    {
        if (string.IsNullOrWhiteSpace(Kind))
            return "Each job needs its kind.";
        if (MaxItems is < 1)
            return $"The limit of {Kind} is 1 or more.";
        return Schedule?.GetErrorMessage() is string error ? $"{Kind}: {error}" : null;
    }
}

/// <summary>The settings of the periodic jobs of a repository (JOBS/SETTINGS). A kind that is not here has its default settings.</summary>
public class JobsSettingsDto
{
    public List<JobSettingsDto> Jobs { get; set; } = new();

    /// <summary>The settings of a kind: the saved ones or, if there are none, a copy of its defaults.</summary>
    public JobSettingsDto For(string kind, JobSettingsDto defaults)
    {
        var saved = Jobs?.FirstOrDefault(j => string.Equals(j.Kind, kind, StringComparison.OrdinalIgnoreCase));
        var settings = (saved ?? defaults ?? new JobSettingsDto()).Copy();
        settings.Kind = kind;
        return settings;
    }

    public string GetErrorMessage()
    {
        var jobs = Jobs ?? new();
        if (jobs.Any(j => j == null))
            return "The settings of a job are empty.";
        if (jobs.GroupBy(j => j.Kind?.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } repeated)
            return $"The job {repeated.Key} is twice in the settings.";
        return jobs.Select(j => j.GetErrorMessage()).FirstOrDefault(e => e != null);
    }

    public string ToJson() => JsonSerializer.Serialize(this, JobsJson.Options);

    public static JobsSettingsDto FromJson(string json) => JobsJson.Read<JobsSettingsDto>(json) ?? new JobsSettingsDto();
}

/// <summary>
/// The lease of a job in a repository (J3): who does it (an installation: its id, its computer, Server or desktop, its user) and until
/// when. Its holder renews it while it lives; nobody takes a lease still valid (LeaseRules).
/// </summary>
public class JobLeaseDto
{
    public string InstallationId { get; set; }
    public string Computer { get; set; }
    public EnumJobHosts Host { get; set; }
    public string UserName { get; set; }
    public DateTime Until { get; set; }
}

/// <summary>The last run of a periodic job: when, how it ended, how many items and failures, and where it ran.</summary>
public class JobRunDto
{
    public DateTime Started { get; set; }
    public DateTime? Ended { get; set; }
    public EnumJobRunResult Result { get; set; }
    public string Message { get; set; }
    public int Items { get; set; }
    public int Failures { get; set; }
    public string InstallationId { get; set; }
    public string Computer { get; set; }
}

/// <summary>How a job goes, as its last heartbeat said it (for another installation: «Indexing 120/400 on the Server, 1 min ago»).</summary>
public class JobProgressDto
{
    public int Done { get; set; }
    public int Total { get; set; }
    public string Text { get; set; }
    public DateTime At { get; set; }
    public string InstallationId { get; set; }
    public string Computer { get; set; }
}

/// <summary>The state of a periodic job in a repository (JOBS/STATE:&lt;kind&gt;): written only by the engine, never noted in the history.</summary>
public class JobStateDto
{
    public string Kind { get; set; }
    public JobRunDto LastRun { get; set; }
    public DateTime? NextDue { get; set; }
    public JobLeaseDto Lease { get; set; }
    // While it runs: its last heartbeat (null when it is not running).
    public JobProgressDto Progress { get; set; }

    public string ToJson() => JsonSerializer.Serialize(this, JobsJson.Options);

    public static JobStateDto FromJson(string json) => JobsJson.Read<JobStateDto>(json);
}

/// <summary>
/// A job as the engine sees it now (the live table of the installation), for the screens: what it is, where it is and why, its
/// place in the queue and its progress. The engine sends one with each change (KntJobEngine.Changed).
/// </summary>
public class JobSnapshotDto
{
    public Guid JobId { get; set; }
    public string Kind { get; set; }
    public Guid? RepositoryId { get; set; }
    // Whose it is: null, the repository's; a user, his (one summary for each user).
    public string Owner { get; set; }
    // Who asked for it (null: the schedule): the panel lets them cancel it.
    public string RequestedBy { get; set; }
    public EnumJobPriority Priority { get; set; }
    public EnumJobLane Lane { get; set; }
    public EnumJobState State { get; set; }
    // Why it waits (Waiting) or when it is due (Scheduled), in words (JobTexts).
    public string Reason { get; set; }
    // 1 = the next one of its lane; null if it is not queued.
    public int? QueuePosition { get; set; }
    // Started by its schedule (true) or asked for by a person.
    public bool Automatic { get; set; }
    public int Done { get; set; }
    public int Total { get; set; }
    public string Text { get; set; }
    public DateTime Enqueued { get; set; }
    public DateTime? Started { get; set; }
    public DateTime? Ended { get; set; }
    public DateTime? NextDue { get; set; }
    public EnumJobRunResult? Result { get; set; }
    public string Message { get; set; }
}

/// <summary>The JSON of the table of the jobs: the names of the enums, not their numbers.</summary>
public static class JobsJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    // A value that cannot be read is no value.
    public static T Read<T>(string json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
