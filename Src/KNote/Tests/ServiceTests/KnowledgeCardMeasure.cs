using System.Diagnostics;
using System.Text;
using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The measure of the cards of the knowledge base (KNote Atlas, stage 5, 5.3a): against a COPY of a real repository (it writes in it: the
/// cards, their catalog and the classes of the attribute), each card created (or the one of that name, written again with «Rewrite») and
/// written with a real model, as the apps do it (AiDocumentProcessor, kind KnowledgeCard): its estimate, time, calls, sources, facts
/// kept and left out, citations not recognized, and its text, in knowledge-*.md under results\ of KNOTE_RESOURCE_MEASURE_FOLDER (or the
/// temporary folder), out of the repository: they have what the notes say.
/// Variables: KNOTE_KNOWLEDGE_MEASURE_DB (a SQLite file or a SQL Server connection string); KNOTE_KNOWLEDGE_MEASURE_CARDS («Name» or
/// «Name: Class, Class», separated by |); optional _LANGUAGE (Spanish); KNOTE_RESOURCE_SMOKE_MODEL (a Claude model by Anthropic,
/// with ANTHROPIC_API_KEY, or an Ollama model, host OLLAMA_HOST or localhost). The search by meaning uses the repository's embedding model in the same Ollama. Without them, Inconclusive. Filter by name.
/// </summary>
[TestClass]
[TestCategory("RequiresRealAiProvider")]
public class KnowledgeCardMeasure
{
    private static string Env(string name, string fallback = "") => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;

    private static string Database => Env("KNOTE_KNOWLEDGE_MEASURE_DB");
    private static bool IsFile => File.Exists(Database);

    /// <summary>
    /// What writing each card would take, without the chat model and without writing anything (the cards must exist): its notes with
    /// what is read of each one, the budgets of a batch and of the final call, the batches and the calls.
    /// </summary>
    [TestMethod]
    public async Task EstimateCards()
    {
        var model = Env("KNOTE_RESOURCE_SMOKE_MODEL");
        var cards = Env("KNOTE_KNOWLEDGE_MEASURE_CARDS").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (string.IsNullOrWhiteSpace(Database) || string.IsNullOrWhiteSpace(model) || cards.Length == 0)
        {
            Assert.Inconclusive("KNOTE_KNOWLEDGE_MEASURE_DB, KNOTE_KNOWLEDGE_MEASURE_CARDS and KNOTE_RESOURCE_SMOKE_MODEL are not set - skipping the measure.");
            return;
        }
        var host = Env("OLLAMA_HOST", "http://localhost:11434");
        var provider = Provider(model, host);
        using var service = await OpenAsync(host);
        var all = (await service.Knowledge.GetCardsAsync()).Entity;
        foreach (var asked in cards)
        {
            var name = asked.Split(':')[0].Trim();
            var card = all.FirstOrDefault(c => KnowledgeRules.SameName(c.Name, name));
            if (card == null)
            {
                Console.WriteLine($"{name}: no card");
                continue;
            }
            var prepared = (await service.Knowledge.PrepareCardAsync(new KnowledgeCardRequestDto { NoteId = card.NoteId, Rewrite = true })).Entity;
            var notes = prepared.Sources.Notes;
            var pieces = ExtractionWritingRules.Pieces(notes, prepared.Sources.CitationMark);
            var context = await AiSummaryContext.TokensAsync(provider, CancellationToken.None);
            var estimate = (await AiKnowledgeWriter.EstimateAsync(service, provider, new DocumentProcessRequestDto
            {
                Kind = EnumDocumentProcessKind.KnowledgeCard, Language = "Spanish", KnowledgeCard = new KnowledgeCardRequestDto { NoteId = card.NoteId, Rewrite = true }
            })).Entity;
            var (batch, final) = AiSummaryEngine.Budgets(context, 0, SummaryBatches.OutputTokens(KnowledgeWritingRules.FinalWords(prepared.Settings.Words)));
            var plan = SummaryEstimate.For(pieces, batch, final);
            Console.WriteLine($"# {name}: {notes.Count} notes, {pieces.Count} pieces, {pieces.Sum(p => p.Text.Length):N0} characters; context {context} tokens, " +
                $"batch {batch:N0}, final {final:N0} characters without the system prompt ({plan.Batches} batches, {plan.Calls} calls); with it, the estimate: {estimate?.Batches} batches, {estimate?.Calls} calls");
            foreach (var note in notes.OrderByDescending(n => (n.Text?.Length ?? 0) + n.Resources.Sum(r => r.Length)))
                Console.WriteLine($"  #{note.NoteNumber} {note.Topic}: text {note.Text?.Length ?? 0:N0}, tasks {note.Tasks.Count}, resources {note.Resources.Count} " +
                    $"({note.Resources.Sum(r => r.Length):N0}), score {note.Score:0.00}");
        }
    }

    // The chat model: a Claude model (claude-…) by Anthropic, with ANTHROPIC_API_KEY; any other, by Ollama.
    private static AiProviderRef Provider(string model, string host) => model.StartsWith("claude", StringComparison.OrdinalIgnoreCase)
        ? new AiProviderRef { Alias = "Measure", Provider = EnumAiProvider.Anthropic, Model = model }
        : new AiProviderRef { Alias = "Measure", Provider = EnumAiProvider.Ollama, Model = model, Host = host };

    private static async Task<KntService> OpenAsync(string host)
    {
        var service = new KntService(KntRepositoryFactory.Create(new RepositoryRef
        {
            Orm = "EntityFramework",
            Provider = IsFile ? "Microsoft.Data.Sqlite" : "Microsoft.Data.SqlClient",
            ConnectionString = IsFile ? $"Data Source={Database}" : Database
        }), activateMessageBroker: false);
        var users = (await service.Users.GetAllAsync()).Entity;
        service.UserIdentityName = users.FirstOrDefault(u => KntRoles.Parse(u.RoleDefinition).Contains(EnumRoles.Admin))?.UserName ?? users.First().UserName;
        var embedModel = (await service.SystemValues.GetRepositoryAiModelsAsync()).Entity?.EmbeddingModel;
        if (!string.IsNullOrWhiteSpace(embedModel))
            service.EmbeddingGenerators = new AiEmbeddingGenerators(() => new[]
            {
                new AiProviderRef { Alias = "Embeddings", Provider = EnumAiProvider.Ollama, Model = embedModel, Host = host, Kind = EnumAiProviderKind.Embeddings }
            });
        return service;
    }

    [TestMethod]
    public async Task WriteCards()
    {
        var model = Env("KNOTE_RESOURCE_SMOKE_MODEL");
        var cards = Env("KNOTE_KNOWLEDGE_MEASURE_CARDS").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (string.IsNullOrWhiteSpace(Database) || string.IsNullOrWhiteSpace(model) || cards.Length == 0)
        {
            Assert.Inconclusive("KNOTE_KNOWLEDGE_MEASURE_DB, KNOTE_KNOWLEDGE_MEASURE_CARDS and KNOTE_RESOURCE_SMOKE_MODEL are not set - skipping the measure.");
            return;
        }
        var host = Env("OLLAMA_HOST", "http://localhost:11434");
        var provider = Provider(model, host);
        var results = Path.Combine(Env("KNOTE_RESOURCE_MEASURE_FOLDER", IsFile ? Path.GetDirectoryName(Database)! : Path.GetTempPath()), "results");
        Directory.CreateDirectory(results);
        var language = Env("KNOTE_KNOWLEDGE_MEASURE_LANGUAGE", "Spanish");

        using var service = new KntService(KntRepositoryFactory.Create(new RepositoryRef
        {
            Orm = "EntityFramework",
            Provider = IsFile ? "Microsoft.Data.Sqlite" : "Microsoft.Data.SqlClient",
            ConnectionString = IsFile ? $"Data Source={Database}" : Database
        }), activateMessageBroker: false);
        var users = (await service.Users.GetAllAsync()).Entity;
        service.UserIdentityName = users.FirstOrDefault(u => KntRoles.Parse(u.RoleDefinition).Contains(EnumRoles.Admin))?.UserName ?? users.First().UserName;
        var embedModel = (await service.SystemValues.GetRepositoryAiModelsAsync()).Entity?.EmbeddingModel;
        if (!string.IsNullOrWhiteSpace(embedModel))
            service.EmbeddingGenerators = new AiEmbeddingGenerators(() => new[]
            {
                new AiProviderRef { Alias = "Embeddings", Provider = EnumAiProvider.Ollama, Model = embedModel, Host = host, Kind = EnumAiProviderKind.Embeddings }
            });

        var report = new StringBuilder($"# Knowledge cards (5.3a) · {(IsFile ? Path.GetFileName(Database) : "SQL Server")} · {model} · {DateTime.Now:yyyy-MM-dd HH:mm}\n\n");
        report.Append("| Card | Notes read | Calls (estimated) | Time (estimated) | Facts kept / left out | Not recognized | Note |\n|---|---|---|---|---|---|---|\n");
        var texts = new StringBuilder();
        var failed = new List<string>();
        foreach (var asked in cards)
        {
            var colon = asked.IndexOf(':');
            var name = colon < 0 ? asked : asked[..colon].Trim();
            var classes = colon < 0 ? new List<string>() : TagsValueRules.Split(asked[(colon + 1)..]);
            var existing = (await service.Knowledge.GetCardsAsync()).Entity.FirstOrDefault(c => KnowledgeRules.SameName(c.Name, name));
            Guid noteId;
            if (existing != null)
                noteId = existing.NoteId;
            else
            {
                var created = await service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = name, Classes = classes });
                Assert.IsTrue(created.IsValid, created.ErrorMessage);
                noteId = created.Entity.NoteId;
            }
            var request = new DocumentProcessRequestDto
            {
                Kind = EnumDocumentProcessKind.KnowledgeCard, Language = language, ProviderAlias = provider.Alias,
                KnowledgeCard = new KnowledgeCardRequestDto { NoteId = noteId, Rewrite = true }
            };

            var estimate = await AiDocumentProcessor.EstimateAsync(service, provider, request, createChatClient: p => AiChatClientFactory.Create(p));
            var clock = Stopwatch.StartNew();
            var result = await AiDocumentProcessor.ProcessAsync(service, p => AiChatClientFactory.Create(p), provider, request);
            clock.Stop();
            if (result.Entity?.Phase != EnumDocumentProcessPhase.Completed)
            {
                failed.Add($"{name}: {result.Entity?.Message ?? result.ErrorMessage}");
                report.Append($"| {name} | — | — | — | — | — | {result.Entity?.Message ?? result.ErrorMessage} |\n");
                continue;
            }
            var note = (await service.Notes.GetAsync(noteId)).Entity;
            var header = KnowledgeCard.ReadHeader(note.Description);
            var facts = KnowledgeCard.FactNotes(note.Description).Count;
            var data = note.Description.Split('\n').FirstOrDefault(l => l.Contains(" read of ", StringComparison.Ordinal)) ?? "";
            var leftOut = data.Contains("left out", StringComparison.Ordinal) ? data[(data.LastIndexOf('·') + 1)..].Trim() : "0";
            var notRecognized = note.Description.Count(c => c == SummaryCitationRules.Unlinked);
            report.Append($"| #{note.NoteNumber} {name} | {header?.Sources?.Count} | {result.Entity.CallsTotal} ({estimate.Entity?.Calls}) | " +
                $"{clock.Elapsed.TotalSeconds:0} s ({estimate.Entity?.Seconds:0} s) | {facts} marks · {leftOut} | {notRecognized} | |\n");
            texts.Append($"\n\n---\n\n# #{note.NoteNumber} {note.Topic}\n\n{KnowledgeCard.WithoutHeader(note.Description)}");
        }

        var file = Path.Combine(results, $"knowledge-{model.Replace(':', '_')}-{DateTime.Now:yyyyMMdd-HHmm}.md");
        await File.WriteAllTextAsync(file, report.ToString() + texts);
        Console.WriteLine(file);
        Console.WriteLine(report);
        Assert.AreEqual(0, failed.Count, string.Join(" | ", failed));
    }
}
