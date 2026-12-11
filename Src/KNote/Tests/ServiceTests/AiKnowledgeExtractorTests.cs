using System.Runtime.CompilerServices;
using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The extraction of knowledge with a repository, the fake embedding model and a fake chat model (KNote Atlas, stage 5, 5.1b, K25-K32):
/// the concepts asked to the AI (and read with tolerance) or the ones of the estimate, the estimate with its concepts and notes, the
/// phases, the final answer split in its parts and kept in a new note, nothing kept when it is canceled, and a request no note talks about.
/// </summary>
[TestClass]
public class AiKnowledgeExtractorTests
{
    private const string Cpc = "amstrad cpc computer history colour monitor";
    private static readonly AiProviderRef Provider = new() { Alias = "Fake", Provider = EnumAiProvider.OpenAI, Model = "fake-llm", ApiKey = "k" };

    private static DocumentProcessRequestDto Request(List<ExtractionConceptDto>? concepts = null, string request = "The history of the Amstrad CPC") => new()
    {
        Kind = EnumDocumentProcessKind.Extraction,
        Language = "English",
        Extraction = new ExtractionRequestDto { Request = request, Words = 300, Concepts = concepts }
    };

    private static string Plan(string request) => request.Contains("Answer from 1 to") ? $"Concept: Amstrad CPC\nSearch: {Cpc}\nKeywords: Locomotive" : null!;

    private static async Task<(NoteDto Direct, NoteDto ByWords, NoteDto Garden)> AddNotesAsync(SemanticIndexFixture fixture)
    {
        var direct = await fixture.AddNoteAsync("CPC history", $"{Cpc}. It came with a green monitor.");
        var byWords = await fixture.AddNoteAsync("Roland", "A game written in Locomotive BASIC for the tape.");
        var garden = await fixture.AddNoteAsync("Garden", "Planted tomatoes and lettuce.");
        await fixture.RunAsync();
        return (direct, byWords, garden);
    }

    // The original of the AI is a resource: a folder of resources of the test's own.
    private static string UseResourcesFolder(SemanticIndexFixture fixture)
    {
        var root = Path.Combine(Path.GetTempPath(), $"knote-extractor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        fixture.Service.Repository.RepositoryRef.ResourcesContainer = "KntResources";
        fixture.Service.Repository.RepositoryRef.ResourcesContainerRootPath = root;
        fixture.Service.Repository.RepositoryRef.ResourcesContainerRootUrl = "http://intranet/KNote";
        return root;
    }

    private static void Delete(string root)
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    [TestMethod]
    public async Task TheConceptsAskedToTheAI_TheNotesRead_AndTheExtractionKeptByParts()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var root = UseResourcesFolder(fixture);
        try
        {
            var (direct, byWords, garden) = await AddNotesAsync(fixture);
            var requests = new List<string>();
            var model = new FakeModel(request =>
            {
                requests.Add(request);
                return Plan(request)
                    ?? (request.StartsWith("Read these notes", StringComparison.Ordinal) ? $"- A computer with a green monitor #{direct.NoteNumber}"
                    : $"The CPC had a green monitor (#{direct.NoteNumber}), as #99999 said.\n\n## Key points\n\n- Green monitor #{direct.NoteNumber}\n\n" +
                      $"**Not found:**\nWhat it cost.\n\n### Contradictions\n\nNone.");
            });
            var phases = new List<EnumDocumentProcessPhase>();

            var estimate = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Request(), createChatClient: _ => model);
            var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Request(),
                new SyncProgress<DocumentProcessProgressDto>(p => phases.Add(p.Phase)));

            // The estimate: the concepts of the AI (and its notes, without what is read of them, for «Review sources…»).
            Assert.IsTrue(estimate.IsValid, estimate.ErrorMessage);
            var concepts = estimate.Entity.Extraction.Concepts;
            Assert.AreEqual("Amstrad CPC", concepts.Single().Name);
            CollectionAssert.AreEqual(new[] { "Locomotive" }, concepts.Single().Keywords);
            Assert.AreEqual(2, estimate.Entity.Notes);
            Assert.AreEqual(2, estimate.Entity.Calls, "a batch and the final text");
            Assert.IsEmpty(estimate.Entity.Extraction.Notes);
            CollectionAssert.DoesNotContain(estimate.Entity.Extraction.Sources.Select(s => s.NoteId).ToList(), garden.NoteId);
            Assert.AreEqual(ExtractionDocument.Topic("The history of the Amstrad CPC"), estimate.Entity.FileName);

            Assert.IsTrue(result.IsValid, result.ErrorMessage);
            Assert.AreEqual(EnumDocumentProcessPhase.Completed, result.Entity.Phase);
            CollectionAssert.IsSubsetOf(new[] { EnumDocumentProcessPhase.FindingSources, EnumDocumentProcessPhase.Reading, EnumDocumentProcessPhase.Writing,
                EnumDocumentProcessPhase.Saving }, phases);
            Assert.AreEqual(2, requests.Count(r => r.Contains("Answer from 1 to")), "the estimate and the run without concepts ask for them");
            var batch = requests.Last(r => r.StartsWith("Read these notes", StringComparison.Ordinal));
            StringAssert.Contains(batch, "Locomotive BASIC");
            StringAssert.Contains(batch, $"[#{direct.NoteNumber}]");
            var final = requests.Last();
            StringAssert.Contains(final, ExtractionDocument.FormatInstructions(EnumExtractionFormat.Synthesis));
            StringAssert.EndsWith(final, "Write it in English.");

            var note = (await fixture.Service.Notes.GetExtendedAsync(result.Entity.NoteId!.Value)).Entity;
            Assert.AreEqual(KntConst.ExtractionTag, note.NoteTypeDto.Name);
            Assert.AreEqual("The history of the Amstrad CPC", note.Topic);
            StringAssert.Contains(note.Description, $"The CPC had a green monitor (#{direct.NoteNumber}), as #⁠99999 said.");
            StringAssert.Contains(note.Description, $"{ExtractionDocument.KeyPointsHeading}\r\n\r\n- Green monitor #{direct.NoteNumber}");
            StringAssert.Contains(note.Description, $"{ExtractionDocument.NotFoundHeading}\r\n\r\nWhat it cost.");
            StringAssert.Contains(note.Description, $"{ExtractionDocument.ContradictionsHeading}\r\n\r\n{ExtractionDocument.NoContradictions}");
            StringAssert.Contains(note.Description, "> 3 calls to the model, ");
            StringAssert.Contains(note.Description, "1 citation not recognized: #⁠99999");
            StringAssert.Contains(note.Description, "concepts: «Amstrad CPC»");
            Assert.IsTrue(ExtractionDocument.IsAsWritten(note.Description));
            CollectionAssert.AreEquivalent(new[] { direct.NoteId, byWords.NoteId }, ExtractionDocument.ReadHeader(note.Description).Sources.Select(s => s.NoteId).ToList());
            Assert.IsTrue((await fixture.Service.Summaries.GetStateAsync()).Entity.PeriodSecondsPer1000Characters.ContainsKey("fake-llm"), "the pace of the model");
        }
        finally
        {
            Delete(root);
        }
    }

    [TestMethod]
    public async Task WithTheConceptsOfTheEstimate_TheAIIsNotAskedForThemAgain()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var root = UseResourcesFolder(fixture);
        try
        {
            await AddNotesAsync(fixture);
            var planned = 0;
            var model = new FakeModel(request =>
            {
                if (request.Contains("Answer from 1 to"))
                    planned++;
                return request.StartsWith("Read these notes", StringComparison.Ordinal) ? "- notes" : "The text.";
            });
            var concepts = new List<ExtractionConceptDto> { new() { Name = "CPC", Phrases = { Cpc } } };

            var estimate = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Request(concepts));
            var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Request(concepts));

            Assert.IsTrue(estimate.IsValid, estimate.ErrorMessage);
            Assert.AreEqual("CPC", estimate.Entity.Extraction.Concepts.Single().Name);
            Assert.AreEqual(EnumDocumentProcessPhase.Completed, result.Entity.Phase, result.ErrorMessage);
            Assert.AreEqual(0, planned);
            var note = (await fixture.Service.Notes.GetAsync(result.Entity.NoteId!.Value)).Entity;
            StringAssert.Contains(note.Description, $"{ExtractionDocument.KeyPointsHeading}\r\n\r\n{ExtractionDocument.NothingWritten}", "without headings, all of it is the body");
            StringAssert.Contains(note.Description, "> 2 calls to the model, ");
        }
        finally
        {
            Delete(root);
        }
    }

    [TestMethod]
    public async Task WithoutAModel_TheEstimateCantAskForTheConcepts_AndAnUnreadablePlanIsTheWholeRequest()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await AddNotesAsync(fixture);

        var withoutModel = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Request());
        var unreadable = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Request(request: Cpc), createChatClient: _ => new FakeModel(_ => "I can't help with that."));
        var noRequest = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Request(request: " "), createChatClient: _ => new FakeModel(_ => "x"));

        Assert.IsFalse(withoutModel.IsValid);
        StringAssert.Contains(withoutModel.ErrorMessage, "a model is required");
        Assert.IsTrue(unreadable.IsValid, unreadable.ErrorMessage);
        var concept = unreadable.Entity.Extraction.Concepts.Single();
        Assert.AreEqual((Cpc, Cpc), (concept.Name, concept.Phrases.Single()));
        Assert.IsGreaterThan(0, unreadable.Entity.Notes, "the request searched by its meaning");
        Assert.AreEqual(ExtractionPlanRules.RequestError(" "), noRequest.ErrorMessage);
    }

    [TestMethod]
    public async Task Canceled_NothingIsKept()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await AddNotesAsync(fixture);
        using var cancellation = new CancellationTokenSource();
        var model = new FakeModel(request =>
        {
            if (request.StartsWith("Read these notes", StringComparison.Ordinal))
                cancellation.Cancel();
            return Plan(request) ?? "- notes";
        });

        var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Request(), cancellationToken: cancellation.Token);

        Assert.AreEqual(EnumDocumentProcessPhase.Canceled, result.Entity.Phase);
        Assert.IsFalse((await fixture.Service.NoteTypes.GetAllAsync()).Entity.Any(t => t.Name == KntConst.ExtractionTag), "no extraction saved");
    }

    [TestMethod]
    public async Task ARequestNoNoteTalksAbout_ItSaysSo()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await AddNotesAsync(fixture);
        var concepts = new List<ExtractionConceptDto> { new() { Name = "Volcanoes", Phrases = { "volcano lava eruption magma" }, Keywords = { "Etna" } } };

        var estimate = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Request(concepts));
        var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => new FakeModel(_ => "x"), Provider, Request(concepts));

        Assert.IsTrue(estimate.IsValid, estimate.ErrorMessage);
        Assert.AreEqual((0, 0), (estimate.Entity.Notes, estimate.Entity.Calls));
        CollectionAssert.Contains(SummaryTexts.EstimateLines(estimate.Entity, "Fake"), ExtractionSourceRules.NoSources);
        Assert.AreEqual(EnumDocumentProcessPhase.Failed, result.Entity.Phase);
        Assert.AreEqual(ExtractionSourceRules.NoSources, result.Entity.Message);
    }

    private sealed class SyncProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    // Answers by what it is asked (the last user message).
    private sealed class FakeModel(Func<string, string> answer) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The extractions stream.");

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var request = messages.Last(m => m.Role == ChatRole.User).Text;
            await Task.Yield();
            var text = answer(request);
            cancellationToken.ThrowIfCancellationRequested();
            yield return new ChatResponseUpdate(ChatRole.Assistant, text);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
