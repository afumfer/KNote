using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Jobs;

namespace KNote.Model;

/// <summary>
/// What starts now in each lane of an installation and who is asked to yield (KNote's job engine, J4, J5). Three rules, in this order:
/// 1. Each lane runs at most its capacity of jobs at a time (1 and 1 by default); both lanes run at once.
/// 2. The most urgent first (Interactive, Maintenance, Idle) and, inside each one, in order of arrival: a job that yields goes back to
///    the end of the queue, so the repositories take turns by themselves.
/// 3. Yield: a running Maintenance or Idle job yields (after its unit of work) to a more urgent one waiting in its lane, and in the Ai
///    lane to a person using the model (a turn of the assistant). An Interactive job never yields; while a person uses the model, the
///    Ai lane starts only Interactive jobs.
/// The engine only applies it: what cannot run now (a lease held by another, outside its window) is not in the queue it receives.
/// </summary>
public static class JobScheduler
{
    public sealed record Queued(Guid JobId, EnumJobLane Lane, EnumJobPriority Priority, long Arrival);

    public sealed record Running(Guid JobId, EnumJobLane Lane, EnumJobPriority Priority, long Started, bool Yielding);

    public sealed record Decision(IReadOnlyList<Guid> Start, IReadOnlyList<Guid> Yield);

    public const int DefaultCapacity = 1;

    /// <summary>The queue in the order it is served: by urgency and, inside each one, by arrival.</summary>
    public static IEnumerable<Queued> InOrder(IEnumerable<Queued> queue) =>
        (queue ?? Enumerable.Empty<Queued>()).OrderBy(q => q.Priority).ThenBy(q => q.Arrival);

    public static Decision Next(IReadOnlyCollection<Queued> queue, IReadOnlyCollection<Running> running,
        IReadOnlyDictionary<EnumJobLane, int> capacity, bool personUsingModel)
    {
        queue ??= Array.Empty<Queued>();
        running ??= Array.Empty<Running>();
        var start = new List<Guid>();
        var yield = new List<Guid>();

        foreach (var lane in Enum.GetValues<EnumJobLane>())
        {
            var personWaits = personUsingModel && lane == EnumJobLane.Ai;
            var inLane = running.Where(r => r.Lane == lane).ToList();
            var free = Math.Max(0, CapacityOf(capacity, lane) - inLane.Count);

            // 1 and 2: the most urgent first; with a person using the model, only what a person asked for.
            var waiting = InOrder(queue.Where(q => q.Lane == lane && (!personWaits || q.Priority == EnumJobPriority.Interactive))).ToList();
            var starting = waiting.Take(free).ToList();
            start.AddRange(starting.Select(q => q.JobId));

            // 3: the ones that can yield, the least urgent and the last started first.
            var canYield = inLane.Where(r => r.Priority != EnumJobPriority.Interactive && !r.Yielding)
                .OrderByDescending(r => r.Priority).ThenByDescending(r => r.Started).ToList();
            if (personWaits)
            {
                yield.AddRange(canYield.Select(r => r.JobId));
                continue;
            }
            foreach (var better in waiting.Skip(starting.Count))
            {
                var worse = canYield.FirstOrDefault(r => r.Priority > better.Priority);
                if (worse == null)
                    break;
                yield.Add(worse.JobId);
                canYield.Remove(worse);
            }
        }

        return new Decision(start, yield);
    }

    public static int CapacityOf(IReadOnlyDictionary<EnumJobLane, int> capacity, EnumJobLane lane) =>
        capacity != null && capacity.TryGetValue(lane, out var value) && value > 0 ? value : DefaultCapacity;
}
