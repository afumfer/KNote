using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The rows of the background jobs in the history (KLogs, EntityName Job; J9, T42-T45): which runs are noted, when a run goes into the
/// row of the day of its job, what that row keeps and its line in words. Pure: the Service applies them (KntHistory.NoteJobRunAsync).
/// </summary>
public static class JobLogRules
{
    /// <summary>A run of a job, as the engine noted it: its outcome, where it ran and who asked for it (null: KNote).</summary>
    public sealed record JobRun(string Kind, EnumJobRunResult Result, string Message, int Items, int Failures, string InstallationId,
        string Computer, EnumJobHosts Host, string UserName, IReadOnlyList<JobNoteDto> Notes = null);

    /// <summary>The EntityId of the rows of a job: always the same for the same kind (without case).</summary>
    public static Guid JobId(string kind) => HistoryRules.SettingId("JOB", kind ?? "");

    /// <summary>
    /// Whether a run is noted (T42): a failure, or a run that did something (done, more to do or canceled, with some item). A run with
    /// nothing to do, never.
    /// </summary>
    public static bool IsNoted(EnumJobRunResult result, int items) =>
        result == EnumJobRunResult.Failed
        || (items > 0 && result is EnumJobRunResult.Done or EnumJobRunResult.MoreWork or EnumJobRunResult.Canceled);

    /// <summary>
    /// Whether a run at now goes into last, the latest row of its job (T44): a row Ran of the same day, installation and user (the one
    /// who asked; none, KNote). A failure opens its own row, and the runs after it open a new one.
    /// </summary>
    /// <summary>
    /// The row of the day a run goes into, among the rows of its job of that day (any order), or null for a row of its own: the newest of
    /// its installation and its user, if it can be grouped with (not a failure, the same day). The newest row of the job is not enough: on a
    /// Server several users and installations interleave, and each change would open a new row.
    /// </summary>
    public static KLogDto RowToGroupWith(IEnumerable<KLogDto> rowsOfTheDay, JobRun run, DateTime now)
    {
        if (rowsOfTheDay == null || run == null)
            return null;
        var mine = rowsOfTheDay
            .Where(r => r != null && string.Equals(r.UserName ?? "", run.UserName ?? "", StringComparison.OrdinalIgnoreCase)
                && string.Equals(JobRunDetailsDto.FromJson(r.ChangeDetails)?.InstallationId ?? "", run.InstallationId ?? "", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.LastDateTime).ThenByDescending(r => r.RegistryDateTime)
            .FirstOrDefault();
        return CanGroup(mine, run, now) ? mine : null;
    }

    public static bool CanGroup(KLogDto last, JobRun run, DateTime now)
    {
        if (last == null || run == null || run.Result == EnumJobRunResult.Failed)
            return false;
        if (last.EntityName != HistoryEntities.Job || last.ActionType != nameof(EnumHistoryAction.Ran))
            return false;
        if (last.LastDateTime.Date != now.Date)
            return false;
        if (!string.Equals(last.UserName ?? "", run.UserName ?? "", StringComparison.OrdinalIgnoreCase))
            return false;
        var details = JobRunDetailsDto.FromJson(last.ChangeDetails);
        return details != null && string.Equals(details.InstallationId ?? "", run.InstallationId ?? "", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The details of a row with one run more (details null: a new row). The notes the run touched go first, without repeating any, and
    /// only the last errors are kept.
    /// </summary>
    public static JobRunDetailsDto Add(JobRunDetailsDto details, JobRun run)
    {
        var result = details == null ? new JobRunDetailsDto() : JobRunDetailsDto.FromJson(details.ToJson()) ?? new JobRunDetailsDto();
        result.Kind = run.Kind;
        result.InstallationId = run.InstallationId;
        result.Computer = run.Computer;
        result.Host = run.Host;
        result.Runs++;
        result.Items += Math.Max(0, run.Items);
        if (run.Result == EnumJobRunResult.Failed)
        {
            result.Failures += Math.Max(1, run.Failures);
            result.Errors = (result.Errors ?? new())
                .Append(HistoryRules.Truncate(string.IsNullOrWhiteSpace(run.Message) ? KntTexts.Job_Failed : run.Message.Trim(), JobRunDetailsDto.MaxErrorLength))
                .TakeLast(JobRunDetailsDto.MaxErrors).ToList();
        }
        else
        {
            result.Failures += Math.Max(0, run.Failures);
            if (!string.IsNullOrWhiteSpace(run.Message))
                result.LastMessage = run.Message.Trim();
            if (run.Result == EnumJobRunResult.Canceled)
                result.Canceled++;
        }

        var notes = (run.Notes ?? Array.Empty<JobNoteDto>()).Where(n => n != null && n.NoteId != Guid.Empty).ToList();
        result.Notes = notes.Concat(result.Notes ?? new())
            .GroupBy(n => n.NoteId).Select(g => g.First())
            .Take(JobRunDetailsDto.MaxNotes).ToList();
        return result;
    }

    /// <summary>
    /// The line of a row (its RegistryMessage, T45): «3 runs on SERVER01 · 120 items · last: Emptied 40 copies of 12 notes», with the
    /// canceled runs and the failures, and the last error.
    /// </summary>
    public static string Line(JobRunDetailsDto details)
    {
        if (details == null)
            return "";
        var runs = details.Runs == 1 ? KntTexts.JobLog_1Run : string.Format(KntTexts.JobLog_Runs, details.Runs);
        var parts = new List<string> { string.IsNullOrWhiteSpace(details.Computer) ? runs : string.Format(KntTexts.JobLog_On, runs, details.Computer) };
        if (details.Items > 0)
            parts.Add(details.Items == 1 ? KntTexts.JobLog_1Item : string.Format(KntTexts.JobLog_Items, details.Items));
        if (!string.IsNullOrWhiteSpace(details.LastMessage))
            parts.Add(details.Runs == 1 ? details.LastMessage : string.Format(KntTexts.JobLog_Last, details.LastMessage));
        if (details.Canceled > 0)
            parts.Add(string.Format(KntTexts.JobLog_Canceled, details.Canceled));
        if (details.Failures > 0)
        {
            var error = details.Errors?.LastOrDefault();
            parts.Add(string.IsNullOrWhiteSpace(error) ? string.Format(KntTexts.JobLog_Failed, details.Failures) : string.Format(KntTexts.JobLog_Failed2, details.Failures, error));
        }
        return string.Join(" · ", parts);
    }

    /// <summary>The notes of a row of a job that still exist, in its order (T48: «Open note ...»).</summary>
    public static List<JobNoteDto> NotesToOpen(KLogDto row, IReadOnlyCollection<Guid> existingNotes)
    {
        if (row?.EntityName != HistoryEntities.Job)
            return new List<JobNoteDto>();
        var notes = JobRunDetailsDto.FromJson(row.ChangeDetails)?.Notes ?? new List<JobNoteDto>();
        return notes.Where(n => existingNotes?.Contains(n.NoteId) == true).ToList();
    }

    /// <summary>The text of a note of a job in the list of «Open note ...»: «#123 Its topic».</summary>
    public static string NoteText(JobNoteDto note) => note == null ? "" : $"#{note.NoteNumber} {note.Topic}".Trim();
}
