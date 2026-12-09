using System.Data.Common;
using System.Diagnostics;
using System.Text;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The measure of the suggested relations (KNote Atlas, stage 3b, B8, B22 A), against a COPY of a real repository with its semantic index,
/// with Dapper and EF, without AI: the @Similar of a note (its fragments against the whole index, as the job, from the vectors kept) in a
/// sample of 200 notes and a whole pass extrapolated; the @Mentions of every note (its text and tasks read); what would be written (rows of
/// each type); writing them (ReplaceSuggestedAsync); opening the note most cited (GetExtendedAsync) and reading all its relations, before
/// and after; and whether TraceNotes has an index by ToId. It writes @Mentions and @Similar (refused if the copy has them already) and
/// deletes them at the end, with the types it created. The report goes to results\relations-measure-*.md under
/// KNOTE_RELATIONS_MEASURE_FOLDER (by default C:\Dev\KNote-Atlas\Medidas-Etapa-3b). Variable: KNOTE_RELATIONS_MEASURE_DB (a SQLite file
/// or a SQL Server connection string). Without it, Inconclusive. Filter by name.
/// </summary>
[TestClass]
public class RelationsMeasure
{
    private const int Sample = 200;

    private static string Env(string name, string fallback = "") => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;
    private static string Database => Env("KNOTE_RELATIONS_MEASURE_DB");
    private static bool IsFile => File.Exists(Database);

    [TestMethod]
    public async Task Measure()
    {
        if (string.IsNullOrWhiteSpace(Database))
        {
            Assert.Inconclusive("KNOTE_RELATIONS_MEASURE_DB is not set - skipping the measure of the suggested relations.");
            return;
        }
        var results = Path.Combine(Env("KNOTE_RELATIONS_MEASURE_FOLDER", @"C:\Dev\KNote-Atlas\Medidas-Etapa-3b"), "results");
        Directory.CreateDirectory(results);

        var name = IsFile ? Path.GetFileName(Database) : new SqlConnectionStringBuilder(Database).InitialCatalog;
        var report = new StringBuilder($"# Suggested relations measure · {name} · {DateTime.Now:yyyy-MM-dd HH:mm}\n\n");
        report.Append($"Index of TraceNotes by ToId: {await ToIdIndexAsync()}\n\n");

        foreach (var orm in new[] { "Dapper", "EntityFramework" })
        {
            using var service = Open(orm);
            var created = new List<Guid>();
            try
            {
                report.Append(await MeasureAsync(service, orm, created));
            }
            finally
            {
                await CleanAsync(service, created);
            }
        }

        var file = Path.Combine(results, $"relations-measure-{DateTime.Now:yyyyMMdd-HHmm}.md");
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

    private static async Task<string> MeasureAsync(KntService service, string orm, List<Guid> created)
    {
        var report = new StringBuilder($"## {orm}\n\n");
        var types = (await service.Repository.TraceNoteTypes.GetAllAsync()).Entity;
        var mentionsId = await TypeAsync(service, types, KntConst.MentionsTraceNoteType, created);
        var similarId = await TypeAsync(service, types, KntConst.SimilarTraceNoteType, created);

        // The people's notes (as KntRelationsMaintainer).
        var noteTypes = (await service.Repository.NoteTypes.GetAllAsync()).Entity;
        var folders = (await service.Repository.Folders.GetAllAsync()).Entity;
        var knoteTypes = noteTypes.Where(t => NoiseRules.KNoteNoteTypeNames.Contains(t.Name)).Select(t => t.NoteTypeId).ToHashSet();
        var knoteFolders = folders.Where(f => KntConst.SystemFolderNames.Contains(f.Name)).Select(f => f.FolderId).ToHashSet();
        var eligible = (await service.Repository.Notes.GetClassificationsAsync()).Entity
            .Where(n => !(n.NoteTypeId is Guid t && knoteTypes.Contains(t)) && !knoteFolders.Contains(n.FolderId)).ToList();
        var eligibleIds = eligible.Select(n => n.NoteId).ToHashSet();
        var byNumber = eligible.GroupBy(n => n.NoteNumber).ToDictionary(g => g.Key, g => g.First().NoteId);

        // The vectors kept (the cache of the job reads them once).
        var indexKey = (await service.SystemValues.GetRepositoryAiModelsAsync()).Entity?.GetIndexKey();
        var watch = Stopwatch.StartNew();
        var vectors = indexKey == null ? new List<NoteChunkVectorDto>() : (await service.Repository.SemanticIndex.GetVectorsAsync(indexKey)).Entity;
        var readVectors = watch.Elapsed.TotalSeconds;
        var chunks = vectors.ToArray();
        var byNote = chunks.GroupBy(c => c.NoteId).ToDictionary(g => g.Key, g => g.ToArray());
        var indexed = eligible.Where(n => byNote.ContainsKey(n.NoteId)).ToList();
        report.Append($"People's notes: {eligible.Count:N0} · indexed with {indexKey ?? "(no index)"}: {indexed.Count:N0} · fragments: {chunks.Length:N0} " +
            $"(read in {readVectors:N1} s)\n\n");

        // @Similar: a sample of 200 notes spread by their number.
        var step = Math.Max(1, indexed.Count / Sample);
        var sample = indexed.OrderBy(n => n.NoteNumber).Where((_, i) => i % step == 0).Take(Sample).ToList();
        var similarTimes = new List<double>();
        var similar = new Dictionary<Guid, List<RelationSuggestionRules.Suggestion>>();
        foreach (var note in sample)
        {
            watch.Restart();
            var matches = SemanticSearchRules.RankSimilar(byNote[note.NoteId], chunks, SemanticSearchRules.MinSimilarNotes, eligibleIds.Contains);
            similar[note.NoteId] = RelationSuggestionRules.Similar(matches);
            similarTimes.Add(watch.Elapsed.TotalMilliseconds);
        }
        var duplicates = similar.Values.SelectMany(s => s).Count(s => SemanticSearchRules.IsPossibleDuplicate((float)s.Weight));
        if (similarTimes.Count > 0)
            report.Append($"@Similar of a note ({similarTimes.Count} notes, ms avg / p95 / max): {Stats(similarTimes)} · " +
                $"a whole pass, extrapolated: {similarTimes.Average() * indexed.Count / 60000:N1} min of CPU · " +
                $"rows a note: {similar.Values.Average(s => s.Count):N2} · possible duplicates in the sample: {duplicates}\n\n");

        // @Mentions: every note (its text and its tasks read).
        var mentionTimes = new List<double>();
        var mentions = new Dictionary<Guid, List<RelationSuggestionRules.Suggestion>>();
        foreach (var note in eligible)
        {
            watch.Restart();
            var dto = (await service.Repository.Notes.GetAsync(note.NoteId)).Entity;
            var tasks = (await service.Repository.Notes.GetNoteTasksAsync(note.NoteId)).Entity ?? new();
            var isHtml = string.Equals(dto.GetContentTypeExt().ForDescription, "html", StringComparison.OrdinalIgnoreCase);
            var found = RelationSuggestionRules.Mentions(note.NoteId,
                RelationSuggestionRules.CitedNumbers(dto.Topic, dto.Description, isHtml, tasks.Select(t => t.Description)), byNumber);
            if (found.Count > 0)
                mentions[note.NoteId] = found;
            mentionTimes.Add(watch.Elapsed.TotalMilliseconds);
        }
        var cited = mentions.Values.SelectMany(m => m).GroupBy(m => m.ToId).OrderByDescending(g => g.Count()).FirstOrDefault();
        report.Append($"@Mentions of a note, read and calculated ({mentionTimes.Count:N0} notes, ms avg / p95 / max): {Stats(mentionTimes)} · " +
            $"notes that cite: {mentions.Count:N0} · rows: {mentions.Values.Sum(m => m.Count):N0} · at the limit of {RelationSuggestionRules.MaxMentions}: " +
            $"{mentions.Values.Count(m => m.Count >= RelationSuggestionRules.MaxMentions)}\n\n");
        report.Append($"Rows that a whole pass would write: @Mentions {mentions.Values.Sum(m => m.Count):N0} · @Similar about " +
            $"{(similar.Count > 0 ? similar.Values.Average(s => s.Count) * indexed.Count : 0):N0}\n\n");

        // The note most cited, before the rows are written.
        var mostCited = cited?.Key;
        var before = mostCited is Guid id1 ? await OpenAsync(service, id1) : (0, 0, 0);

        // Writing them: every mention and the similar of the sample.
        var writeTimes = new List<double>();
        var writes = mentions.Select(m => (NoteId: m.Key, TypeId: mentionsId, List: m.Value))
            .Concat(similar.Select(s => (NoteId: s.Key, TypeId: similarId, List: s.Value)));
        foreach (var (noteId, typeId, list) in writes)
        {
            watch.Restart();
            var res = await service.Repository.TraceNotes.ReplaceSuggestedAsync(noteId, typeId,
                list.Select(s => new TraceNoteDto { FromId = noteId, ToId = s.ToId, Order = s.Order, Weight = s.Weight, TraceNoteTypeId = typeId }).ToList());
            Assert.IsTrue(res.IsValid, res.ErrorMessage);
            writeTimes.Add(watch.Elapsed.TotalMilliseconds);
        }
        if (writeTimes.Count > 0)
            report.Append($"Writing the suggestions of a note and type ({writeTimes.Count:N0} writes, ms avg / p95 / max): {Stats(writeTimes)}\n\n");

        if (mostCited is Guid id2)
        {
            var after = await OpenAsync(service, id2);
            var number = eligible.First(n => n.NoteId == id2).NoteNumber;
            report.Append($"The note most cited, #{number} ({cited!.Count()} notes cite it):\n\n" +
                "| | Open it (GetExtendedAsync, ms) | All its relations, raw (ms) | Rows |\n|---|---|---|---|\n" +
                $"| Before | {before.Open:N1} | {before.Read:N1} | {before.Rows} |\n" +
                $"| After | {after.Open:N1} | {after.Read:N1} | {after.Rows} |\n\n");
        }
        return report.ToString();
    }

    // Opening a note in the editor (its relations without the suggested ones) and reading all its relations, each the second time (warm).
    private static async Task<(double Open, double Read, int Rows)> OpenAsync(KntService service, Guid noteId)
    {
        await service.Notes.GetExtendedAsync(noteId);
        var watch = Stopwatch.StartNew();
        await service.Notes.GetExtendedAsync(noteId);
        var open = watch.Elapsed.TotalMilliseconds;
        await service.Repository.TraceNotes.GetAllByToIdAsync(noteId);
        watch.Restart();
        var rows = (await service.Repository.TraceNotes.GetAllByToIdAsync(noteId)).Entity.Count
            + (await service.Repository.TraceNotes.GetAllByFromIdAsync(noteId)).Entity.Count;
        return (open, watch.Elapsed.TotalMilliseconds, rows);
    }

    // A type of KNote: the copy must not have rows of it (they would be deleted at the end).
    private static async Task<Guid> TypeAsync(KntService service, List<TraceNoteTypeDto> types, string name, List<Guid> created)
    {
        var type = types.FirstOrDefault(t => t.Name == name);
        if (type == null)
        {
            type = (await service.Repository.TraceNoteTypes.AddAsync(new TraceNoteTypeDto { TraceNoteTypeId = Guid.NewGuid(), Name = name })).Entity;
            created.Add(type.TraceNoteTypeId);
            return type.TraceNoteTypeId;
        }
        if (await CountAsync(type.TraceNoteTypeId) > 0)
            Assert.Inconclusive($"The copy already has relations {name}: the measure would delete them. Use a copy without them.");
        return type.TraceNoteTypeId;
    }

    private static async Task CleanAsync(KntService service, List<Guid> created)
    {
        var types = (await service.Repository.TraceNoteTypes.GetAllAsync()).Entity;
        foreach (var type in types.Where(t => t.Name == KntConst.MentionsTraceNoteType || t.Name == KntConst.SimilarTraceNoteType))
            await service.Repository.TraceNotes.DeleteAllOfTypeAsync(type.TraceNoteTypeId);
        foreach (var typeId in created)
            await service.Repository.TraceNoteTypes.DeleteAsync(typeId);
    }

    private static DbConnection Connection() => IsFile ? new SqliteConnection($"Data Source={Database}") : new SqlConnection(Database);

    private static async Task<int> CountAsync(Guid typeId)
    {
        await using var connection = Connection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM TraceNotes WHERE TraceNoteTypeId = @TypeId";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@TypeId";
        parameter.Value = typeId;
        command.Parameters.Add(parameter);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    // B8: the indexes of TraceNotes whose first column is ToId.
    private static async Task<string> ToIdIndexAsync()
    {
        await using var connection = Connection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = IsFile
            ? "SELECT il.name FROM pragma_index_list('TraceNotes') il WHERE (SELECT name FROM pragma_index_info(il.name) WHERE seqno = 0) = 'ToId'"
            : @"SELECT i.name FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                WHERE i.object_id = OBJECT_ID('TraceNotes') AND ic.key_ordinal = 1 AND c.name = 'ToId'";
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            names.Add(reader.GetString(0));
        return names.Count > 0 ? $"yes ({string.Join(", ", names)})" : "NO (B8: a revision of the schema)";
    }

    private static string Stats(List<double> times)
    {
        var sorted = times.OrderBy(t => t).ToList();
        return $"{times.Average():N1} / {sorted[(int)Math.Ceiling(sorted.Count * 0.95) - 1]:N1} / {sorted[^1]:N1}";
    }
}
