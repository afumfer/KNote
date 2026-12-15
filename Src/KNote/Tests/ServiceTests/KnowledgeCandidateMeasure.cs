using System.Diagnostics;
using System.Text;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The measure of the detection of candidates of the knowledge base (KNote Atlas, stage 5, 5.5a, K10, K11) against a COPY of a real
/// repository: its time, with both ORMs, and what each detection finds, with the constants of KnowledgeCandidateRules. It only reads and
/// calls no model. The list, in candidates-*.md under results\ of KNOTE_RESOURCE_MEASURE_FOLDER (or the temporary folder), out of the
/// repository: it has the topics of the notes. Variable: KNOTE_KNOWLEDGE_MEASURE_DB (a SQLite file or a SQL Server connection string);
/// without it, Inconclusive.
/// </summary>
[TestClass]
public class KnowledgeCandidateMeasure
{
    private static string? Database => Environment.GetEnvironmentVariable("KNOTE_KNOWLEDGE_MEASURE_DB");

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task DetectCandidates(string orm)
    {
        if (string.IsNullOrWhiteSpace(Database))
        {
            Assert.Inconclusive("KNOTE_KNOWLEDGE_MEASURE_DB is not set - skipping the measure.");
            return;
        }
        var isFile = File.Exists(Database);
        using var service = new KntService(KntRepositoryFactory.Create(new RepositoryRef
        {
            Orm = orm,
            Provider = isFile ? "Microsoft.Data.Sqlite" : "Microsoft.Data.SqlClient",
            ConnectionString = isFile ? $"Data Source={Database}" : Database
        }), activateMessageBroker: false);

        var result = new Result();
        var watch = Stopwatch.StartNew();
        var detection = await KntKnowledgeCandidates.DetectAsync(service, result, CancellationToken.None);
        Assert.IsTrue(result.IsValid, result.ErrorMessage);
        var cards = (await service.Knowledge.GetCardsAsync()).Entity;
        var dismissed = await KntKnowledgeCandidates.ReadDismissedAsync(service);
        var candidates = KnowledgeCandidateRules.Candidates(detection.Found, detection.Notes, cards, dismissed.Items, null);

        var text = new StringBuilder($"# Candidates ({orm}): {detection.Notes.Count} notes, {watch.Elapsed.TotalSeconds:0.0} s\n\n");
        text.AppendLine($"Memory of the process: {Process.GetCurrentProcess().PeakWorkingSet64 / 1024 / 1024:N0} MB\n\n## The list ({candidates.Count})\n");
        foreach (var c in candidates)
            text.AppendLine($"- {c.Name} | {c.Source} | {c.Notes} notes, {c.Folders} folders | {string.Join("; ", c.Samples.Select(s => $"#{s.NoteNumber} {s.Topic}"))}");
        foreach (var source in detection.Found.GroupBy(f => f.Source))
        {
            text.AppendLine($"\n## {source.Key} ({source.Count()})\n");
            foreach (var f in source.OrderByDescending(f => f.Order).Take(200))
                text.AppendLine($"- {f.Name} | {f.Notes.Count} notes, {f.Folders} folders, {f.Notes.Count(n => GlossaryTable.KeysPerTerm([new GlossaryTermDto { Term = f.Name }], [(n, detection.Notes[n].Topic)]).Count > 0)} in the topic" +
                    (f.Source == EnumKnowledgeCandidateSource.Similar ? $" | {string.Join("; ", f.Notes.Take(12).Select(n => detection.Notes[n].Topic))}" : ""));
        }
        var folder = Path.Combine(Environment.GetEnvironmentVariable("KNOTE_RESOURCE_MEASURE_FOLDER") is { Length: > 0 } set ? set : Path.GetTempPath(), "results");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"candidates-{orm}-{DateTime.Now:yyyyMMdd-HHmmss}.md");
        await File.WriteAllTextAsync(file, text.ToString());
        Console.WriteLine(file);
    }
}
