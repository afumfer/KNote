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
        // The jobs with a lease since T.3b: the purge of the history and the Email alarms of the Server. The lease is renewed when half of its
        // time has gone (T33), not at each tick: one write of its state every 5 minutes per job, plus its runs.
        var renewalsADay = (int)(TimeSpan.FromDays(1) / (LeaseRules.Duration / 2));
        report.Append($"\nFirst call of each series (the connection is opened) not counted. " +
            $"Jobs with a lease: the purge of the history ({(new HistoryPurgeJob().Traits.NeedsLease ? "yes" : "no")}) and the Email alarms of the Server. " +
            $"Each one renews its lease when half of it has gone (T33): {renewalsADay:N0} writes a day per job and repository, about " +
            $"{renewalsADay * renewalAverages.Max() / 1000:N1} s of the database a day. A run with nothing to do writes nothing (T12).\n");

        // D and E (T.3c): what noting a run in the history costs, and the rows that a busy day leaves.
        report.Append("\n## D · Noting the runs in the history (T.3c)\n\n")
            .Append("A run of a job through the engine, from its enqueue to its end: noted (its row of the day, merged) and with nothing to do (not noted).\n\n")
            .Append("| ORM | Noted (avg / p95 / max ms) | Not noted (avg / p95 / max ms) | Runs of the day | Rows | Bytes of a row (avg / max) |\n|---|---|---|---|---|---|\n");
        foreach (var orm in new[] { "Dapper", "EntityFramework" })
        {
            using var service = Open(orm);
            try
            {
                var day = await DayAsync(service);
                report.Append($"| {orm} | {Stats(day.Noted)} | {Stats(day.NotNoted)} | {day.Runs:N0} | {day.Rows:N0} | {day.AverageBytes:N0} / {day.MaxBytes:N0} |\n");
            }
            finally
            {
                await DeleteDayRowsAsync();
            }
        }
        report.Append($"\n## E · A busy day\n\n{DayDescription}\n");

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

    // D and E: a busy day of a repository with a Server and two desktop apps, through real engines on the copy, with jobs of the measure (their
    // own kinds: their rows are deleted at the end, those of the copy are not touched).
    private const string IndexKind = "__Measure.Index__";
    private const string EmailKind = "__Measure.Email__";
    private const string NoticesKind = "__Measure.Notices__";
    private const string PurgeKind = "__Measure.Purge__";
    private static readonly string[] DayKinds = { IndexKind, EmailKind, NoticesKind, PurgeKind };
    private static readonly string[] Users = { "ana", "luis", "marta", "pablo", "sara" };
    private const int NotNotedRuns = 100;

    private const string DayDescription =
        "The runs of a busy day of a repository, in random order: on the Server, 300 quick updates of the index asked for by 5 users (2 failed), " +
        "20 runs of the Email alarms and 30 checks of the alarm notices of those users, and the purge; on each of two desktop apps, 50 quick " +
        "updates of its user (1 failed on the first) and, on the first, 10 checks of its notices. Each run with 1-3 items and 1-3 notes of the " +
        "copy (none in the purge). The rows are those of one job, installation and user a day, plus one for each failure and one after it (T44).";

    private sealed record DayResult(List<double> Noted, List<double> NotNoted, int Runs, int Rows, int AverageBytes, int MaxBytes);

    private sealed record DayRun(string Installation, string Kind, string? UserName, KntJobOutcome Outcome);

    private static async Task<DayResult> DayAsync(KntService service)
    {
        var random = new Random(1);
        var noteIds = (await service.Repository.Notes.GetClassificationsAsync()).Entity?.Take(50).Select(n => n.NoteId).ToList() ?? new();
        IReadOnlyList<Guid> Notes() => noteIds.Count == 0 ? Array.Empty<Guid>() : Enumerable.Range(0, random.Next(1, 4)).Select(_ => noteIds[random.Next(noteIds.Count)]).ToList();
        KntJobOutcome Done(string message) => KntJobOutcome.Done(random.Next(1, 4), message) with { Notes = Notes() };

        var runs = new List<DayRun>();
        for (var i = 0; i < 300; i++)
            runs.Add(new("server-1", IndexKind, Users[i % Users.Length], i is 100 or 200 ? KntJobOutcome.Failed("The model did not answer") : Done("2 notes indexed")));
        for (var i = 0; i < 20; i++)
            runs.Add(new("server-1", EmailKind, null, KntJobOutcome.Done(1, "1 email sent") with { Notes = Notes() }));
        for (var i = 0; i < 30; i++)
            runs.Add(new("server-1", NoticesKind, Users[i % Users.Length], Done("1 notice delivered")));
        runs.Add(new("server-1", PurgeKind, null, KntJobOutcome.Done(12, "12 copies emptied")));
        for (var i = 0; i < 50; i++)
        {
            runs.Add(new("desktop-1", IndexKind, "ana", i == 30 ? KntJobOutcome.Failed("The model did not answer") : Done("1 note indexed")));
            runs.Add(new("desktop-2", IndexKind, "luis", Done("1 note indexed")));
        }
        for (var i = 0; i < 10; i++)
            runs.Add(new("desktop-1", NoticesKind, "ana", Done("1 notice delivered")));
        runs = runs.OrderBy(_ => random.Next()).ToList();

        var repository = Guid.NewGuid();
        KntJobOutcome next = KntJobOutcome.NothingToDo();
        var engines = new Dictionary<string, KntJobEngine>();
        foreach (var installation in new[] { "server-1", "desktop-1", "desktop-2" })
        {
            var host = new TestJobHost(installation, installation.StartsWith("server") ? EnumJobHosts.Server : EnumJobHosts.Desktop);
            host.Add(repository, service);
            var engine = new KntJobEngine(host);
            foreach (var kind in DayKinds)
                engine.Register(new TestJob(kind, EnumJobLane.Light) { RunImpl = _ => Task.FromResult(next) });
            engines[installation] = engine;
        }
        try
        {
            async Task<double> RunAsync(string installation, string kind, string? userName, KntJobOutcome outcome)
            {
                next = outcome;
                var watch = Stopwatch.StartNew();
                await engines[installation].CompletionAsync(engines[installation].Enqueue(repository, kind, userName: userName));
                return watch.Elapsed.TotalMilliseconds;
            }

            // The first run of each installation opens what it needs: not counted.
            foreach (var installation in engines.Keys)
                await RunAsync(installation, IndexKind, "warm-up", KntJobOutcome.NothingToDo());
            var noted = new List<double>();
            foreach (var run in runs)
                noted.Add(await RunAsync(run.Installation, run.Kind, run.UserName, run.Outcome));
            var notNoted = new List<double>();
            for (var i = 0; i < NotNotedRuns; i++)
                notNoted.Add(await RunAsync("server-1", IndexKind, "ana", KntJobOutcome.NothingToDo()));

            var rows = new List<KLogDto>();
            foreach (var kind in DayKinds)
                rows.AddRange((await service.Repository.History.GetEntityHistoryAsync(HistoryEntities.Job, JobLogRules.JobId(kind))).Entity ?? new());
            var bytes = rows.Select(r => Encoding.UTF8.GetByteCount(r.ChangeDetails ?? "") + Encoding.UTF8.GetByteCount(r.RegistryMessage ?? "")).ToList();
            return new DayResult(noted, notNoted, runs.Count, rows.Count, bytes.Count == 0 ? 0 : (int)bytes.Average(), bytes.Count == 0 ? 0 : bytes.Max());
        }
        finally
        {
            foreach (var engine in engines.Values)
                await engine.StopAsync();
        }
    }

    // The rows of the jobs of the measure, deleted with their own connection (the history keeps no way to delete the rows of one job).
    private static async Task DeleteDayRowsAsync()
    {
        await using System.Data.Common.DbConnection connection = IsFile
            ? new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Database}")
            : new SqlConnection(Database);
        await connection.OpenAsync();
        foreach (var kind in DayKinds)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM KLogs WHERE EntityName = @entityName AND EntityTitle = @title";
            AddParameter(command, "@entityName", HistoryEntities.Job);
            AddParameter(command, "@title", HistoryRules.Title(JobTexts.KindName(kind)));
            await command.ExecuteNonQueryAsync();
        }
    }

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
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
