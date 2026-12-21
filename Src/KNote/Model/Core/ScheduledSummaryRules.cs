using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Mail;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>A scheduled summary to make now: its period (whole days, both included) and whether «Run now» asked for it.</summary>
public sealed record ScheduledSummaryDue(ScheduledSummaryDto Schedule, DateTime From, DateTime To, bool RunNow);

/// <summary>
/// The rules of the scheduled summaries (KNote Atlas, stage 3b, B16, B17), common to both apps: when a schedule is due, which period it
/// summarizes, how many times it is tried, its subject by default, its words, and what a valid list of schedules is. All in the local time
/// of the installation that makes them.
/// </summary>
public static class ScheduledSummaryRules
{
    public const int MaxSchedules = 20;
    public const int MaxAddresses = 20;
    public const int MaxNameLength = 100;
    // A period that fails is tried again in the next runs, MaxAttempts times in all; then it waits for the next period or «Run now».
    public const int MaxAttempts = 3;
    public const int MinDayOfMonth = 1;
    public const int MaxDayOfMonth = 28;

    #region When

    /// <summary>The last time of the schedule at or before now, without its start (Since).</summary>
    public static DateTime OccurrenceAtOrBefore(ScheduledSummaryDto schedule, DateTime now)
    {
        var time = TimeSpan.FromMinutes(ClampTime(schedule.TimeOfDayMinutes));
        if (schedule.Frequency == EnumScheduleFrequency.Monthly)
        {
            var day = ClampDay(schedule.DayOfMonth);
            var occurrence = new DateTime(now.Year, now.Month, day) + time;
            return occurrence <= now ? occurrence : occurrence.AddMonths(-1);
        }

        var back = ((int)now.DayOfWeek - (int)schedule.DayOfWeek + 7) % 7;
        var weekly = now.Date.AddDays(-back) + time;
        return weekly <= now ? weekly : weekly.AddDays(-7);
    }

    /// <summary>The last time of the schedule at or before now that counts (after its start), or null: it has not been due yet.</summary>
    public static DateTime? LastOccurrence(ScheduledSummaryDto schedule, DateTime now)
    {
        var occurrence = OccurrenceAtOrBefore(schedule, now);
        return schedule.Since == null || occurrence > schedule.Since ? occurrence : null;
    }

    /// <summary>The next time of the schedule after now (and after its start).</summary>
    public static DateTime NextOccurrence(ScheduledSummaryDto schedule, DateTime now)
    {
        var after = schedule.Since is DateTime since && since > now ? since : now;
        var occurrence = OccurrenceAtOrBefore(schedule, after);
        return schedule.Frequency == EnumScheduleFrequency.Monthly ? occurrence.AddMonths(1) : occurrence.AddDays(7);
    }

    /// <summary>The period a time of the schedule summarizes: weekly, the previous week (Monday to Sunday); monthly, the previous month.</summary>
    public static (DateTime From, DateTime To) Period(EnumScheduleFrequency frequency, DateTime occurrence)
    {
        if (frequency == EnumScheduleFrequency.Monthly)
        {
            var first = new DateTime(occurrence.Year, occurrence.Month, 1);
            return (first.AddMonths(-1), first.AddDays(-1));
        }

        var monday = occurrence.Date.AddDays(-(((int)occurrence.DayOfWeek + 6) % 7));
        return (monday.AddDays(-7), monday.AddDays(-1));
    }

    /// <summary>
    /// Whether the schedule is due now and its period. «Run now»: its last period at once (even turned off or already done). Otherwise, on and
    /// with a time that counts: the period of its last time if it was not done, and not tried MaxAttempts times yet. A missed time (the
    /// installation off) is made once when it comes back, only with its last period (no arrears).
    /// </summary>
    public static ScheduledSummaryDue Due(ScheduledSummaryDto schedule, ScheduledSummaryStateDto state, DateTime now)
    {
        if (schedule == null)
            return null;
        if (state?.RunNowRequested == true)
        {
            var (from, to) = Period(schedule.Frequency, now);
            return new ScheduledSummaryDue(schedule, from, to, true);
        }
        if (!schedule.Enabled || LastOccurrence(schedule, now) is not DateTime occurrence)
            return null;

        var period = Period(schedule.Frequency, occurrence);
        if (state?.PeriodFrom?.Date == period.From && state.Result != EnumScheduledSummaryResult.None
            && (state.Result == EnumScheduledSummaryResult.Done || state.Attempts >= MaxAttempts))
            return null;
        return new ScheduledSummaryDue(schedule, period.From, period.To, false);
    }

    /// <summary>The due schedules, in the order of the list (one is made in each run).</summary>
    public static List<ScheduledSummaryDue> AllDue(ScheduledSummariesDto schedules, ScheduledSummariesStateDto states, DateTime now) =>
        (schedules?.Schedules ?? new()).Select(s => Due(s, StateOf(states, s.ScheduleId), now)).Where(d => d != null).ToList();

    public static ScheduledSummaryStateDto StateOf(ScheduledSummariesStateDto states, Guid scheduleId) =>
        states?.Schedules?.FirstOrDefault(s => s.ScheduleId == scheduleId);

    /// <summary>
    /// The state of a schedule when its summary starts: its period, one attempt more (the first one of a new period or of «Run now»), the
    /// request of «Run now» taken. What it had of the last result stays until this one ends.
    /// </summary>
    public static ScheduledSummaryStateDto Started(ScheduledSummaryStateDto state, ScheduledSummaryDue due, DateTime now)
    {
        var samePeriod = state?.PeriodFrom?.Date == due.From && !due.RunNow;
        var started = Copy(state) ?? new ScheduledSummaryStateDto { ScheduleId = due.Schedule.ScheduleId };
        started.PeriodFrom = due.From;
        started.PeriodTo = due.To;
        started.Attempts = samePeriod ? started.Attempts + 1 : 1;
        started.Result = EnumScheduledSummaryResult.Running;
        started.RunDateTime = now;
        started.RunNowRequested = false;
        return started;
    }

    /// <summary>A summary canceled (the app closed, a person stopped it): the attempt does not count and «Run now», if it was, is asked again.</summary>
    public static ScheduledSummaryStateDto Canceled(ScheduledSummaryStateDto started, bool runNow)
    {
        var canceled = Copy(started);
        canceled.Attempts = Math.Max(0, canceled.Attempts - 1);
        canceled.Result = canceled.Attempts == 0 ? EnumScheduledSummaryResult.None : EnumScheduledSummaryResult.Failed;
        canceled.RunNowRequested = runNow;
        return canceled;
    }

    #endregion

    #region The words

    /// <summary>«Weekly, Monday at 06:00» or «Monthly, day 1 at 06:00».</summary>
    public static string FrequencyText(ScheduledSummaryDto schedule) =>
        schedule.Frequency == EnumScheduleFrequency.Monthly
            ? string.Format(KntTexts.ScheduledSummary_MonthlyDayAt, ClampDay(schedule.DayOfMonth), TimeText(schedule.TimeOfDayMinutes))
            : string.Format(KntTexts.ScheduledSummary_WeeklyAt, DayName(schedule.DayOfWeek), TimeText(schedule.TimeOfDayMinutes));

    // The name of a day in the language of the interface.
    private static string DayName(DayOfWeek day) => CultureInfo.CurrentUICulture.DateTimeFormat.GetDayName(day);

    public static string TimeText(int minutes)
    {
        var time = TimeSpan.FromMinutes(ClampTime(minutes));
        return $"{time.Hours:00}:{time.Minutes:00}";
    }

    /// <summary>The subject by default: «name of the schedule: dd/mm/yyyy - dd/mm/yyyy».</summary>
    public static string DefaultSubject(ScheduledSummaryDto schedule, DateTime from, DateTime to) =>
        $"{schedule.Name?.Trim()}: {Short(from)} - {Short(to)}";

    public static string Subject(ScheduledSummaryDto schedule, DateTime from, DateTime to) =>
        string.IsNullOrWhiteSpace(schedule.Subject) ? DefaultSubject(schedule, from, to) : schedule.Subject.Trim();

    /// <summary>The last result of a schedule in a line: «Done 12/01/2027 06:02, note KN#123, emailed to 2», «Failed (2 of 3): …»,
    /// «Running since …», or empty: never made.</summary>
    public static string ResultText(ScheduledSummaryStateDto state, string mark = NoteCitationLinker.DefaultMark)
    {
        if (state == null || state.Result == EnumScheduledSummaryResult.None)
            return state?.RunNowRequested == true ? KntTexts.ScheduledSummary_AskedToRunNow : "";
        var when = state.RunDateTime is DateTime run ? run.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : "";
        var period = state.PeriodFrom is DateTime from && state.PeriodTo is DateTime to ? $" ({Short(from)} - {Short(to)})" : "";
        var text = state.Result switch
        {
            EnumScheduledSummaryResult.Running => string.Format(KntTexts.ScheduledSummary_RunningSince, when, period),
            EnumScheduledSummaryResult.Done => string.Format(KntTexts.ScheduledSummary_Done, when, period)
                + (state.NoteNumber is int number ? string.Format(KntTexts.ScheduledSummary_Note, NoteCitationLinker.NormalizeMark(mark) + number) : "")
                + (state.EmailedTo > 0 ? string.Format(KntTexts.ScheduledSummary_EmailedTo, state.EmailedTo) : ""),
            _ => string.Format(KntTexts.ScheduledSummary_Failed, when, period)
                + (state.Attempts >= MaxAttempts ? "" : string.Format(KntTexts.ScheduledSummary_AttemptOf, state.Attempts, MaxAttempts))
                + (string.IsNullOrWhiteSpace(state.Error) ? "" : $": {state.Error}")
        };
        return state.RunNowRequested ? string.Format(KntTexts.ScheduledSummary_AskedToRunNow2, text) : text;
    }

    /// <summary>
    /// The body of the email of a scheduled summary (B19): a line with the schedule, the repository, the period and the number of its note
    /// (no link: the installation that makes it does not know the address of the notes), and the summary as HTML.
    /// </summary>
    public static string EmailHtml(string scheduleName, string repositoryName, DateTime from, DateTime to, int? noteNumber, string mark,
        string summaryHtml)
    {
        static string Encode(string text) => System.Net.WebUtility.HtmlEncode(text ?? "");
        var note = noteNumber is int number ? string.Format(KntTexts.ScheduledSummary_NoteBB, Encode(NoteCitationLinker.NormalizeMark(mark) + number)) : "";
        return string.Format(KntTexts.ScheduledSummary_DOCTYPEHtmlHtmlHeadMetaCharset, Encode(scheduleName), Encode(repositoryName), Short(from), Short(to), note)
            + summaryHtml + "</body></html>";
    }

    // The texts of the section «Scheduled summaries» of KNote Atlas, the same in both apps (B20).
    public static string Title => KntTexts.Job_ScheduledSummaries;

    public static string Help => KntTexts.ScheduledSummary_PeriodSummariesThatKNoteMakesBy;

    public static string WhoCanUse => KntTexts.ScheduledSummary_OnlyAProjectManagerOrAnAdmin;

    public static string RunNowAsked => KntTexts.ScheduledSummary_AskedItIsMadeInA;

    public static string AllFolders => KntTexts.ScheduledSummary_AllFolders;

    public static string LoadFailed => KntTexts.ScheduledSummary_TheScheduledSummariesCouldNotBe;

    /// <summary>The model the summaries are made with: the repository's recommended LLM (B18), or why none is made.</summary>
    public static string ModelText(string llmModel) => string.IsNullOrWhiteSpace(llmModel)
        ? string.Format(KntTexts.ScheduledSummary_NoScheduledSummaryIsMadeUntil, JobTexts.NoRecommendedLlm)
        : string.Format(KntTexts.ScheduledSummary_MadeWithTheRepositorySRecommended, llmModel);

    /// <summary>The column «Next time»: when it is made next, or Off.</summary>
    public static string NextText(ScheduledSummaryDto schedule, DateTime now) =>
        schedule.Enabled ? NextOccurrence(schedule, now).ToString("g") : KntTexts.Job_Off;

    /// <summary>The column «Email»: why the last one was not sent, or to whom they are sent.</summary>
    public static string EmailText(ScheduledSummaryDto schedule, ScheduledSummaryStateDto state) =>
        !string.IsNullOrEmpty(state?.EmailError) ? string.Format(KntTexts.ScheduledSummary_NotSent, state.EmailError)
        : schedule.EmailAddresses.Count == 0 ? KntTexts.ScheduledSummary_NotEmailed : AddressesText(schedule.EmailAddresses);

    public static string DeleteQuestion(ScheduledSummaryDto schedule) =>
        string.Format(KntTexts.ScheduledSummary_DeleteTheScheduledSummaryTheSummaries, schedule.Name);

    /// <summary>The help of the box of the addresses.</summary>
    public static string AddressesHelp => string.Format(KntTexts.ScheduledSummary_SeparatedByCommasSemicolonsOrLines, MaxAddresses);

    /// <summary>The subject shown in an empty box: the one of the period that would be made now.</summary>
    public static string SubjectPlaceholder(ScheduledSummaryDto schedule, DateTime now)
    {
        var (from, to) = Period(schedule.Frequency, now);
        return DefaultSubject(new ScheduledSummaryDto { Name = string.IsNullOrWhiteSpace(schedule.Name) ? KntTexts.ScheduledSummary_Name : schedule.Name }, from, to);
    }

    #endregion

    #region What is valid

    /// <summary>The addresses written in a box, separated by commas, semicolons, spaces or lines.</summary>
    public static List<string> ParseAddresses(string text) =>
        (text ?? "").Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(a => a.Trim()).Where(a => a.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string AddressesText(IEnumerable<string> addresses) => string.Join("; ", addresses ?? Enumerable.Empty<string>());

    public static bool IsValidAddress(string address) =>
        !string.IsNullOrWhiteSpace(address) && MailAddress.TryCreate(address.Trim(), out var mail)
        && string.Equals(mail.Address, address.Trim(), StringComparison.OrdinalIgnoreCase) && mail.Host.Contains('.');

    /// <summary>A schedule as it is kept: its texts trimmed, its days, time and words within their limits, its addresses without
    /// repetitions. Since and FolderPath are not touched here.</summary>
    public static ScheduledSummaryDto Normalized(ScheduledSummaryDto schedule)
    {
        var normalized = Copy(schedule);
        normalized.Name = schedule.Name?.Trim();
        normalized.DayOfMonth = ClampDay(schedule.DayOfMonth);
        normalized.TimeOfDayMinutes = ClampTime(schedule.TimeOfDayMinutes);
        normalized.Keywords = Empty(schedule.Keywords);
        normalized.MeaningText = Empty(schedule.MeaningText);
        normalized.Subject = Empty(schedule.Subject);
        normalized.Language = Empty(schedule.Language);
        normalized.Words = PeriodSummaryRules.ClampWords(schedule.Words);
        normalized.ConceptAttributeIds = (schedule.ConceptAttributeIds ?? new()).Distinct().ToList();
        normalized.EmailAddresses = (schedule.EmailAddresses ?? new()).Select(a => a?.Trim()).Where(a => !string.IsNullOrEmpty(a))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return normalized;
    }

    /// <summary>What is wrong with one schedule among the others (the rest of the list: the names are unique, without case), or an empty list.</summary>
    public static List<string> Errors(ScheduledSummaryDto schedule, IEnumerable<ScheduledSummaryDto> others = null)
    {
        var errors = new List<string>();
        if (schedule == null)
            return errors;
        var name = schedule.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            errors.Add(KntTexts.ScheduledSummary_AScheduleNeedsAName);
        else if (name.Length > MaxNameLength)
            errors.Add(string.Format(KntTexts.ScheduledSummary_TheNameIsLongerThanCharacters, name[..20], MaxNameLength));
        else if ((others ?? Enumerable.Empty<ScheduledSummaryDto>()).Any(o => !ReferenceEquals(o, schedule)
            && (o.ScheduleId != schedule.ScheduleId || o.ScheduleId == Guid.Empty)
            && string.Equals(o.Name?.Trim(), name, StringComparison.CurrentCultureIgnoreCase)))
            errors.Add(string.Format(KntTexts.ScheduledSummary_ThereIsAlreadyAScheduleNamed, name));
        var label = string.IsNullOrEmpty(name) ? KntTexts.ScheduledSummary_TheSchedule : $"«{name}»";
        if (!Enum.IsDefined(schedule.Frequency))
            errors.Add(string.Format(KntTexts.ScheduledSummary_TheFrequencyIsNotValid, label));
        if (schedule.Frequency == EnumScheduleFrequency.Weekly && !Enum.IsDefined(schedule.DayOfWeek))
            errors.Add(string.Format(KntTexts.ScheduledSummary_TheDayOfTheWeekIs, label));
        if (schedule.Frequency == EnumScheduleFrequency.Monthly && (schedule.DayOfMonth < MinDayOfMonth || schedule.DayOfMonth > MaxDayOfMonth))
            errors.Add(string.Format(KntTexts.ScheduledSummary_TheDayOfTheMonthGoes, label, MinDayOfMonth, MaxDayOfMonth));
        if (schedule.TimeOfDayMinutes < 0 || schedule.TimeOfDayMinutes >= 24 * 60)
            errors.Add(string.Format(KntTexts.ScheduledSummary_TheTimeIsNotValid, label));
        var addresses = (schedule.EmailAddresses ?? new()).Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
        if (addresses.Count > MaxAddresses)
            errors.Add(string.Format(KntTexts.ScheduledSummary_EmailAddressesAtMost, label, MaxAddresses));
        var wrong = addresses.Where(a => !IsValidAddress(a)).ToList();
        if (wrong.Count > 0)
        {
            var list = string.Join(", ", wrong);
            errors.Add(wrong.Count == 1 ? string.Format(KntTexts.ScheduledSummary_NotValidEmailAddress, label, list) : string.Format(KntTexts.ScheduledSummary_NotValidEmailAddresses, label, list));
        }
        return errors;
    }

    /// <summary>What is wrong with a list of schedules, or an empty list.</summary>
    public static List<string> Errors(ScheduledSummariesDto schedules)
    {
        var list = schedules?.Schedules ?? new();
        var errors = new List<string>();
        if (list.Count > MaxSchedules)
            errors.Add(string.Format(KntTexts.ScheduledSummary_SchedulesAtMost, MaxSchedules));
        if (list.Any(s => s == null))
            errors.Add(KntTexts.ScheduledSummary_AScheduleIsEmpty);
        if (list.Where(s => s != null && s.ScheduleId != Guid.Empty).GroupBy(s => s.ScheduleId).Any(g => g.Count() > 1))
            errors.Add(KntTexts.ScheduledSummary_TwoSchedulesHaveTheSameId);
        foreach (var schedule in list.Where(s => s != null))
            errors.AddRange(Errors(schedule, list.Where(s => s != null && !ReferenceEquals(s, schedule))));
        return errors.Distinct().ToList();
    }

    /// <summary>Whether the change of a schedule moves its start (Since): new, or its frequency, day or time changed.</summary>
    public static bool TimingChanged(ScheduledSummaryDto before, ScheduledSummaryDto after) =>
        before == null || before.Frequency != after.Frequency || before.TimeOfDayMinutes != after.TimeOfDayMinutes
        || (after.Frequency == EnumScheduleFrequency.Weekly ? before.DayOfWeek != after.DayOfWeek : before.DayOfMonth != after.DayOfMonth);

    #endregion

    public static ScheduledSummaryDto Copy(ScheduledSummaryDto schedule) => schedule == null ? null : new ScheduledSummaryDto
    {
        ScheduleId = schedule.ScheduleId, Name = schedule.Name, Enabled = schedule.Enabled, Frequency = schedule.Frequency,
        DayOfWeek = schedule.DayOfWeek, DayOfMonth = schedule.DayOfMonth, TimeOfDayMinutes = schedule.TimeOfDayMinutes,
        FolderId = schedule.FolderId, Keywords = schedule.Keywords, MeaningText = schedule.MeaningText,
        ConceptAttributeIds = (schedule.ConceptAttributeIds ?? new()).ToList(), Subject = schedule.Subject, Words = schedule.Words,
        Language = schedule.Language, EmailAddresses = (schedule.EmailAddresses ?? new()).ToList(), Since = schedule.Since,
        FolderPath = schedule.FolderPath
    };

    public static ScheduledSummaryStateDto Copy(ScheduledSummaryStateDto state) => state == null ? null : new ScheduledSummaryStateDto
    {
        ScheduleId = state.ScheduleId, PeriodFrom = state.PeriodFrom, PeriodTo = state.PeriodTo, Attempts = state.Attempts,
        Result = state.Result, RunDateTime = state.RunDateTime, NoteId = state.NoteId, NoteNumber = state.NoteNumber, Error = state.Error,
        EmailedTo = state.EmailedTo, EmailError = state.EmailError, RunNowRequested = state.RunNowRequested
    };

    private static int ClampDay(int day) => Math.Clamp(day, MinDayOfMonth, MaxDayOfMonth);

    private static int ClampTime(int minutes) => Math.Clamp(minutes, 0, 24 * 60 - 1);

    private static string Empty(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string Short(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
