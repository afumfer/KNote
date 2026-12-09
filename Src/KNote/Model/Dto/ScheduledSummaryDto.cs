using System;
using System.Collections.Generic;

namespace KNote.Model.Dto;

// KNote Atlas, stage 3b (3b.4, B16-B20, CU-21): the scheduled summaries. A ProjectManager programs a period summary (weekly or monthly,
// at a time) that KNote makes by itself and emails to some addresses. The schedules are AI/AI_SCHEDULED_SUMMARIES (noted with their
// values); what changes by itself, AI/AI_SCHEDULED_SUMMARIES_STATE (only the job and «Run now» write it; never noted).

public enum EnumScheduleFrequency
{
    Weekly,
    Monthly
}

/// <summary>The schedules of the repository (AI_SCHEDULED_SUMMARIES).</summary>
public class ScheduledSummariesDto
{
    public List<ScheduledSummaryDto> Schedules { get; set; } = new();
}

/// <summary>
/// A scheduled summary: when (weekly, a day of the week; monthly, a day of the month from 1 to 28; at a time of the installation that
/// makes it), what (the selection of «Period summary» without its dates: the previous week, Monday to Sunday, or the previous month),
/// how (subject, words, language) and to whom (the email addresses). The model is the repository's recommended LLM (B18).
/// </summary>
public class ScheduledSummaryDto
{
    public Guid ScheduleId { get; set; }
    public string Name { get; set; }
    public bool Enabled { get; set; } = true;

    public EnumScheduleFrequency Frequency { get; set; } = EnumScheduleFrequency.Weekly;
    public DayOfWeek DayOfWeek { get; set; } = DayOfWeek.Monday;
    public int DayOfMonth { get; set; } = 1;
    // Minutes from midnight, in the local time of the installation that makes it.
    public int TimeOfDayMinutes { get; set; } = 6 * 60;

    public Guid? FolderId { get; set; }
    public string Keywords { get; set; }
    public string MeaningText { get; set; }
    public List<Guid> ConceptAttributeIds { get; set; } = new();

    public string Subject { get; set; }
    public int Words { get; set; } = 2000;
    public string Language { get; set; }
    public List<string> EmailAddresses { get; set; } = new();

    // When it was created or its day or time last changed (local time): the occurrences before it don't count (a new schedule starts at
    // its next time; «Run now» makes its last period at once). Put by the command that saves; what arrives from outside is not used.
    public DateTime? Since { get; set; }

    // Only to show it: the path of the folder, filled when read.
    public string FolderPath { get; set; }

    public override string ToString() => $"{Name} ({Frequency})";
}

public enum EnumScheduledSummaryResult
{
    None,
    Running,
    Done,
    Failed
}

/// <summary>
/// Where a schedule is (AI_SCHEDULED_SUMMARIES_STATE): the last period it made or tried, how many attempts (MaxAttempts at most for a
/// period, one in each run), its result with its note or its error, and the error of the email (the note is kept anyway, B19). RunNow:
/// «Run now» asked for its last period, whatever was done.
/// </summary>
public class ScheduledSummaryStateDto
{
    public Guid ScheduleId { get; set; }
    public DateTime? PeriodFrom { get; set; }
    public DateTime? PeriodTo { get; set; }
    public int Attempts { get; set; }
    public EnumScheduledSummaryResult Result { get; set; }
    public DateTime? RunDateTime { get; set; }
    public Guid? NoteId { get; set; }
    public int? NoteNumber { get; set; }
    public string Error { get; set; }
    public int EmailedTo { get; set; }
    public string EmailError { get; set; }
    public bool RunNowRequested { get; set; }
}

public class ScheduledSummariesStateDto
{
    public List<ScheduledSummaryStateDto> Schedules { get; set; } = new();
}

/// <summary>What the screen of the scheduled summaries shows: the schedules, where each one is and the model that will make them (the
/// repository's recommended LLM; empty: there is none and nothing is made).</summary>
public class ScheduledSummariesInfoDto
{
    public List<ScheduledSummaryDto> Schedules { get; set; } = new();
    public List<ScheduledSummaryStateDto> States { get; set; } = new();
    public string LlmModel { get; set; }
}

/// <summary>A scheduled summary the job makes now (taken with IKntSummaryService.TakeScheduledSummaryAsync): the schedule, its period
/// and whether «Run now» asked for it; its state with this attempt counted; and how many others are due after it.</summary>
public class ScheduledSummaryRunDto
{
    public ScheduledSummaryDto Schedule { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public bool RunNow { get; set; }
    public ScheduledSummaryStateDto State { get; set; }
    public int MoreDue { get; set; }
}
