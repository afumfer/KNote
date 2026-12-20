using System;
using System.Collections.Generic;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The rules of the tasks panel (which tasks a window shows, the column of each one, its indicators and why its data
/// is inconsistent), on whole days. A task is resolved if and only if it has an EndDate; one without StartDate starts
/// on its creation date. The repositories' query of the panel (IKntNoteRepository.GetTasksPanel*) is the SQL version
/// of Overlaps and Classify: keep them in step.
/// </summary>
public static class TaskPanelRules
{
    public static DateTime EffectiveStart(NoteTaskDto task) => (task.StartDate ?? task.CreationDateTime).Date;

    public static bool IsResolved(NoteTaskDto task) => task.EndDate != null;

    /// <summary>
    /// The last day of the task: its EndDate if it is resolved and, if not, today (it goes on), but never before its
    /// start.
    /// </summary>
    public static DateTime EffectiveEnd(NoteTaskDto task, DateTime today)
    {
        var start = EffectiveStart(task);
        var end = IsResolved(task) ? task.EndDate.Value.Date : today.Date;
        return end > start ? end : start;
    }

    /// <summary>Whether the task is in the window: its days [start, effective end] overlap the window's.</summary>
    public static bool Overlaps(NoteTaskDto task, DateTime windowStart, DateTime windowEnd, DateTime today)
        => EffectiveStart(task) <= windowEnd.Date && EffectiveEnd(task, today) >= windowStart.Date;

    /// <summary>The column of the task on the cut-off date D (TasksWindow.CutOff).</summary>
    public static EnumTaskPanelColumn Classify(NoteTaskDto task, DateTime cutOff)
    {
        if (EffectiveStart(task) > cutOff.Date)
            return EnumTaskPanelColumn.Pending;
        if (IsResolved(task) && task.EndDate.Value.Date <= cutOff.Date)
            return EnumTaskPanelColumn.Resolved;
        return EnumTaskPanelColumn.InProgress;
    }

    /// <summary>Why the task's data breaks the rules of the panel (empty if it doesn't); it is still shown.</summary>
    public static List<string> InconsistencyReasons(NoteTaskDto task)
    {
        var reasons = new List<string>();
        if (task.StartDate == null)
            reasons.Add(KntTexts.TaskPanel_ItHasNoStartDateIts);
        if (task.Resolved && task.EndDate == null)
            reasons.Add(KntTexts.TaskPanel_ItIsMarkedAsResolvedBut);
        if (!task.Resolved && task.EndDate != null)
            reasons.Add(KntTexts.TaskPanel_ItHasAnEndDateBut);
        if (task.EndDate != null && task.EndDate.Value.Date < EffectiveStart(task))
            reasons.Add(KntTexts.TaskPanel_ItsEndDateIsEarlierThan);
        return reasons;
    }

    /// <summary>
    /// The indicators of the task in its column on the cut-off date: how long it has been open, how long it took, when
    /// it starts, and, only if it has expected dates, its delay or deviation (a task without them is never late).
    /// </summary>
    public static List<TaskPanelIndicator> Indicators(NoteTaskDto task, EnumTaskPanelColumn column, DateTime cutOff)
    {
        var d = cutOff.Date;
        var start = EffectiveStart(task);
        var expectedEnd = task.ExpectedEndDate?.Date;
        var list = new List<TaskPanelIndicator>();

        switch (column)
        {
            case EnumTaskPanelColumn.Pending:
                list.Add(new(string.Format(KntTexts.TaskPanel_StartsIn, Days(start - d))));
                break;
            case EnumTaskPanelColumn.InProgress:
                var open = (d - start).Days;
                list.Add(new(open == 0 ? KntTexts.TaskPanel_OpenedToday : string.Format(KntTexts.TaskPanel_Open, Days(d - start))));
                if (expectedEnd != null && expectedEnd < d)
                    list.Add(new(string.Format(KntTexts.TaskPanel_Late, Days(d - expectedEnd.Value)), EnumTaskPanelIndicatorKind.Late));
                if (IsResolved(task))
                    list.Add(new(KntTexts.TaskPanel_ResolvedLater, EnumTaskPanelIndicatorKind.Good));
                break;
            case EnumTaskPanelColumn.Resolved:
                var end = task.EndDate.Value.Date;
                if (end < start)
                    list.Add(new(KntTexts.TaskPanel_InvalidDuration, EnumTaskPanelIndicatorKind.Inconsistent));
                else
                    list.Add(new(end == start ? KntTexts.TaskPanel_SameDay : string.Format(KntTexts.TaskPanel_Took, Days(end - start))));
                if (expectedEnd != null)
                {
                    var deviation = (end - expectedEnd.Value).Days;
                    if (deviation > 0)
                        list.Add(new(string.Format(KntTexts.TaskPanel_DOverPlan, deviation), EnumTaskPanelIndicatorKind.Late));
                    else if (deviation < 0)
                        list.Add(new(string.Format(KntTexts.TaskPanel_DAheadOfPlan, -deviation), EnumTaskPanelIndicatorKind.Good));
                    else
                        list.Add(new(KntTexts.TaskPanel_OnTime, EnumTaskPanelIndicatorKind.Good));
                }
                break;
        }

        if (InconsistencyReasons(task).Count > 0)
            list.Add(new(KntTexts.TaskPanel_InconsistentData, EnumTaskPanelIndicatorKind.Inconsistent));
        return list;
    }

    private static string Days(TimeSpan span) => $"{span.Days} d";
}

public enum EnumTaskPanelIndicatorKind
{
    Neutral,
    Late,
    Good,
    Inconsistent
}

public record TaskPanelIndicator(string Text, EnumTaskPanelIndicatorKind Kind = EnumTaskPanelIndicatorKind.Neutral);
