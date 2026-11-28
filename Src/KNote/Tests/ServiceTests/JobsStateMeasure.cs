using System.Diagnostics;
using System.Text;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Repository;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;
using Microsoft.Data.SqlClient;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The measure of what the job engine writes in a repository (03-Trabajos.md § 10, T.2a), against a COPY of a real one, with Dapper and EF:
/// A · a renewal of a lease (read the state and write it back with the conditional update, as the engine does at each tick for each job
/// with a lease), 100 times; B · a tick of a real engine with a periodic job with a lease (every 30 s of a clock moved by hand); C · what
/// the daily purge of the history would do there (the notes with old copies and how many copies the retention would empty), without
/// emptying anything. It only writes its own key (JOBS/STATE:__Measure__) and deletes it at the end. The report goes to
/// results\jobs-measure-*.md under KNOTE_RESOURCE_MEASURE_FOLDER (or next to the copy). Variable: KNOTE_JOBS_MEASURE_DB (a SQLite file or a
/// SQL Server connection string). Without it, Inconclusive. Filter by name.
/// </summary>
[TestClass]
public class JobsStateMeasure
{
    private const string Kind = "__Measure__";
    private const int Renewals = 100;
    private const int Ticks = 20;

    private static string Env(string name, string fallback = "") => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;
    private static string Database => Env("KNOTE_JOBS_MEASURE_DB");
    private static bool IsFile => File.Exists(Database);

    [TestMethod]
    public async Task Measure()
    {
        if (string.IsNullOrWhiteSpace(Database))
        {
            Assert.Inconclusive("KNOTE_JOBS_MEASURE_DB is not set - skipping the measure of the job engine.");
            return;
        }
        var folder = Env("KNOTE_RESOURCE_MEASURE_FOLDER", IsFile ? Path.GetDirectoryName(Database)! : Path.GetTempPath());
        var results = Path.Combine(folder, "results");
        Directory.CreateDirectory(results);

        var name = IsFile ? Path.GetFileName(Database) : new SqlConnectionStringBuilder(Database).InitialCatalog;
        var report = new StringBuilder($"# Job engine measure · {name} · {DateTime.Now:yyyy-MM-dd HH:mm}\n\n");
        report.Append("| ORM | A · lease renewal (avg / p95 / max ms) | B · engine tick (avg / p95 / max ms) |\n|---|---|---|\n");
        var renewalAverages = new List<double>();
        foreach (var orm in new[] { "Dapper", "EntityFramework" })
        {
            using var service = Open(orm);
            try
            {
                var renewals = await RenewalsAsync(service);
                var ticks = await TicksAsync(service);
                renewalAverages.Add(renewals.Average());
                report.Append($"| {orm} | {Stats(renewals)} | {Stats(ticks)} |\n");
            }
            finally
            {
                await DeleteKeyAsync(service);
            }
        }

        using (var service = Open("EntityFramework"))
            report.Append("\n## C · The daily purge of the history, without emptying anything\n\n").Append(await PurgeDryRunAsync(service)).Append('\n');
        // The jobs of T.2a: the purge of the history, the Email alarms of the Server and the runs of KNote Atlas; none has a lease.
        var writesADay = 2 * 60 * 24;
        report.Append($"\nFirst call of each series (the connection is opened) not counted. " +
            $"Jobs with a lease today: none (the purge of the history: {(new HistoryPurgeJob().Traits.NeedsLease ? "yes" : "no")}; the Email alarms " +
            "and the runs of KNote Atlas: no), so no write at each tick. A job with a lease would write its state at each tick (every 30 s) " +
            $"in each repository: {writesADay:N0} writes a day, about {writesADay * renewalAverages.Max() / 1000:N1} s of the database a day. " +
            "The purge writes its state once a day and when the repository is opened; the Email alarms, only when they send or fail: " +
            "a run with nothing to do writes nothing (T12).\n");

        var file = Path.Combine(results, $"jobs-measure-{DateTime.Now:yyyyMMdd-HHmm}.md");
        await File.WriteAllTextAsync(file, report.ToString());
        Console.WriteLine(report);
        Console.WriteLine($"Report: {file}");
    }

    private static KntService Open(string orm) => new(KntRepositoryFactory.Create(new RepositoryRef
    {
        Orm = orm,
        Provider = IsFile ? "Microsoft.Data.Sqlite" : "Microsoft.Data.SqlClient",
        ConnectionString = IsFile ? $"Data Source={Database}" : Database
    }), activateMessageBroker: false) { HistoryOrigin = EnumHistoryOrigin.KNote };

    // A: read the state and write it back, as a renewal of a lease.
    private static async Task<List<double>> RenewalsAsync(KntService service)
    {
        var key = KntConst.JobsStateKeyPrefix + Kind;
        var times = new List<double>();
        for (var i = 0; i <= Renewals; i++)
        {
            var watch = Stopwatch.StartNew();
            var stored = (await service.Repository.SystemValues.GetAsync(KntConst.JobsScope, key)).Entity?.Value;
            var state = JobStateDto.FromJson(stored) ?? new JobStateDto { Kind = Kind };
            state.Lease = new JobLeaseDto { InstallationId = "measure", Computer = Environment.MachineName, Host = EnumJobHosts.Server, Until = DateTime.UtcNow.AddMinutes(10) };
            var written = await service.Repository.SystemValues.TryReplaceAsync(KntConst.JobsScope, key, stored, state.ToJson());
            Assert.IsTrue(written.Entity, "nobody else writes this key");
            if (i > 0)  // the first one opens the connection
                times.Add(watch.Elapsed.TotalMilliseconds);
        }
        return times;
    }

    // B: a real engine over the copy, with a periodic job with a lease that has nothing to do.
    private static async Task<List<double>> TicksAsync(KntService service)
    {
        var clock = new ManualClock(DateTime.UtcNow);
        var host = new TestJobHost("measure");
        host.Add(Guid.NewGuid(), service);
        var job = new TestJob(Kind, EnumJobLane.Light, periodic: true, needsLease: true,
            defaultSettings: new JobSettingsDto { Schedule = new JobScheduleDto { EveryMinutes = 1 } });
        job.RunImpl = _ => Task.FromResult(KntJobOutcome.NothingToDo());
        await using var engine = new KntJobEngine(host, new KntJobEngineOptions { Clock = clock });
        engine.Register(job);

        var times = new List<double>();
        for (var i = 0; i <= Ticks; i++)
        {
            var watch = Stopwatch.StartNew();
            await engine.TickAsync();
            if (i > 0)  // the first one reads the settings and the states for the first time
                times.Add(watch.Elapsed.TotalMilliseconds);
            clock.Advance(TimeSpan.FromSeconds(30));
        }
        await engine.StopAsync();
        return times;
    }

    // C: the notes with copies older than the months that keep them all, and what the retention would empty, timed.
    private static async Task<string> PurgeDryRunAsync(KntService service)
    {
        var retention = HistoryRetentionDto.FromJson((await service.Repository.SystemValues.GetAsync(KntConst.SystemScope, KntConst.HistoryRetentionKey)).Entity?.Value).Normalized();
        var now = DateTime.Now;
        var watch = Stopwatch.StartNew();
        var noteIds = (await service.Repository.History.GetEntitiesWithContentBeforeAsync(HistoryEntities.Note, now.AddMonths(-retention.KeepAllMonths))).Entity ?? new();
        var query = watch.Elapsed.TotalMilliseconds;
        var (notes, copies) = (0, 0);
        foreach (var noteId in noteIds)
        {
            var rows = (await service.Repository.History.GetEntityHistoryAsync(HistoryEntities.Note, noteId)).Entity;
            var empty = HistoryRules.CopiesToEmpty(rows, retention, now);
            if (empty.Count > 0)
            {
                notes++;
                copies += empty.Count;
            }
        }
        return $"Notes with copies older than {retention.KeepAllMonths} months: {noteIds.Count:N0} (query {query:N0} ms). " +
            $"The retention would empty {copies:N0} copies of {notes:N0} notes. Reading them all: {watch.Elapsed.TotalMilliseconds:N0} ms.";
    }

    private static async Task DeleteKeyAsync(KntService service)
    {
        var stored = (await service.Repository.SystemValues.GetAsync(KntConst.JobsScope, KntConst.JobsStateKeyPrefix + Kind)).Entity;
        if (stored != null)
            await service.Repository.SystemValues.DeleteAsync(stored.SystemValueId);
    }

    private static string Stats(List<double> times)
    {
        var sorted = times.OrderBy(t => t).ToList();
        return $"{times.Average():N1} / {sorted[(int)Math.Ceiling(sorted.Count * 0.95) - 1]:N1} / {sorted[^1]:N1}";
    }
}
