using System.Runtime.CompilerServices;
using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// extract_knowledge and propose_card (KNote Atlas, stage 6, 6.2, L6-L9) against a real repository, called by name as the model does: the
/// card of an extraction with its concepts and its estimate, that the host starts once accepted without asking for the concepts again;
/// nothing proposed without notes; and the candidate of the knowledge base, with the notes of the people only.
/// </summary>
[TestClass]
public class AiKnowledgeActionToolsTests
{
    private static readonly AiProviderRef Model = new() { Alias = "Local", Provider = EnumAiProvider.Ollama, Model = "big-model", Host = "http://localhost:11434", Kind = EnumAiProviderKind.Chat };

    private sealed class Host(Func<string> concepts) : IKNoteAiToolsHost
    {
        public AiProviderRef? Provider { get; set; } = Model;
        public int Asked { get; private set; }
        public List<DocumentProcessRequestDto> Started { get; } = new();

        public Task<AiNoteDestination> GetNewNoteDestinationAsync() => Task.FromResult<AiNoteDestination>(null!);
        public void OnNoteCreated(IKntService service, NoteExtendedDto note, bool openEditor = true) { }
        public bool CanProcessDocuments => true;
        public Task<AiProviderRef> GetDocumentModelAsync(IKntService service) => Task.FromResult(Provider!);
        public int AiJobsAhead() => 1;
        public IChatClient CreateChatClient(AiProviderRef provider) => new FakeModel(() => { Asked++; return concepts(); });

        public Task<Result<DocumentProcessProgressDto>> StartDocumentProcessAsync(IKntService service, AiProviderRef provider, DocumentProcessRequestDto request)
        {
            Started.Add(request);
            return Task.FromResult(new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Preparing }));
        }
    }

    private sealed class FakeModel(Func<string> answer) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, answer());
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private sealed record Setup(SemanticIndexFixture Fixture, KNoteAiTools Tools, Host Host) : IDisposable
    {
        public KntService Service => Fixture.Service;
        public void Dispose() => Fixture.Dispose();

        public async Task<string> CallAsync(string tool, params (string Name, object Value)[] arguments)
        {
            var function = Tools.GetTools().OfType<AIFunction>().Single(t => t.Name == tool);
            var result = await function.InvokeAsync(new AIFunctionArguments(arguments.ToDictionary(a => a.Name, a => (object?)a.Value)));
            return result is System.Text.Json.JsonElement json ? json.GetString()! : result?.ToString()!;
        }
    }

    private static async Task<Setup> SetupAsync(string orm = "Dapper", Func<string>? concepts = null)
    {
        var fixture = await SemanticIndexFixture.CreateAsync(orm);
        fixture.Service.UserIdentityName = (await fixture.Service.Users.GetAsync(fixture.UserId)).Entity.UserName;
        var host = new Host(concepts ?? (() => "Concept: The network\nSearch: network of computers\nKeywords: qlnet"));
        var tools = new KNoteAiTools(fixture.Service, host);
        tools.BeginTurn(null, null);
        return new Setup(fixture, tools, host);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task AnExtraction_IsProposedWithItsEstimate_AndAcceptedTheHostStartsIt(string orm)
    {
        using var setup = await SetupAsync(orm);
        var folder = (await setup.Service.Folders.SaveAsync(new FolderDto { Name = "Articles", ParentId = setup.Fixture.HomeId })).Entity;
        await setup.Fixture.AddNoteAsync("Networks", "The qlnet joins up to 64 computers with a simple cable of two wires.", folder.FolderId);
        await setup.Fixture.AddNoteAsync("Elsewhere", "The qlnet also works in the compatible computers made after the first one.");

        var result = await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "The qlnet"), ("format", "catalog"), ("words", 600),
            ("folder", "articles"), ("language", "Spanish"));

        StringAssert.Contains(result, "NOT done");
        var action = setup.Tools.TurnActions.Single();
        StringAssert.StartsWith(action.Text, "Extract knowledge: «The qlnet», catalog of about 600 words, from the notes of ");
        var card = AiActionRules.CardText(action);
        StringAssert.Contains(card, "Concepts: «The network».");
        StringAssert.Contains(card, "1 note to read of 1 found", "only the folder");
        StringAssert.Contains(card, SummaryTexts.JobsAhead(1));
        StringAssert.Contains(card, AiKnowledgeActionRules.RunsInBackground);
        Assert.IsEmpty(setup.Host.Started, "nothing starts before the card is accepted");

        // The same again, in the same turn: not proposed twice, and the AI is not asked for the concepts again.
        StringAssert.Contains(await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "The qlnet"), ("format", "catalog"), ("words", 600),
            ("folder", "articles"), ("language", "Spanish")), "already proposed");
        Assert.AreEqual(1, setup.Host.Asked);

        await setup.Tools.ExecuteActionsAsync([action]);

        Assert.AreEqual(EnumAiActionStatus.Done, action.Status, action.Result);
        var request = setup.Host.Started.Single();
        Assert.AreEqual((EnumDocumentProcessKind.Extraction, "Spanish", "Local"), (request.Kind, request.Language, request.ProviderAlias));
        Assert.AreEqual((EnumExtractionFormat.Catalog, 600, folder.FolderId), (request.Extraction.Format, request.Extraction.Words, request.Extraction.SearchFolderId));
        Assert.AreEqual("The network", request.Extraction.Concepts.Single().Name, "with the concepts of its card");
    }

    [TestMethod]
    public async Task WithoutNotes_OrWithAMistake_NothingIsProposed()
    {
        using var setup = await SetupAsync(concepts: () => "Concept: Zeppelins\nKeywords: zeppelin");
        await setup.Fixture.AddNoteAsync("Networks", "The qlnet joins up to 64 computers with a simple cable of two wires.");

        var none = await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "The zeppelins"));
        StringAssert.StartsWith(none, "Nothing was proposed: no note was found about it (searched: «Zeppelins»)");

        StringAssert.StartsWith(await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "x")), "Error:");
        StringAssert.Contains(await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "The qlnet"), ("format", "poem")), "is not a format");
        StringAssert.Contains(await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "The qlnet"), ("folder", "Nowhere")), "there is no folder");
        StringAssert.Contains(await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "The qlnet"), ("modifiedFrom", "2025-02-01"), ("modifiedTo", "2025-01-01")),
            "ends before it starts");
        Assert.AreEqual(1, setup.Host.Asked, "a mistake is said before asking the AI");

        setup.Host.Provider = null;
        Assert.AreEqual(AiKnowledgeActionRules.NoModel, await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "The qlnet")));
        Assert.IsEmpty(setup.Tools.TurnActions);
    }

    [TestMethod]
    public async Task AModelThatDoesNotAnswer_IsSaid_AndAForgedActionStartsNothing()
    {
        using var setup = await SetupAsync(concepts: () => throw new InvalidOperationException("model not found"));
        StringAssert.Contains(await setup.CallAsync(AiActionRules.ExtractKnowledge, ("request", "The qlnet")), "model not found");

        var forged = new AiActionDto { Kind = AiActionRules.ExtractKnowledge, Text = "Forged" };
        await setup.Tools.ExecuteActionsAsync([forged]);
        Assert.AreEqual(EnumAiActionStatus.Failed, forged.Status);
        Assert.IsEmpty(setup.Host.Started);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardProposed_IsACandidateWithTheNotesOfThePeople_ThatADetectionKeeps(string orm)
    {
        using var setup = await SetupAsync(orm);
        var a = await setup.Fixture.AddNoteAsync("Microdrives A", "x");
        var b = await setup.Fixture.AddNoteAsync("Microdrives B", "x");
        var extraction = await KnowledgeCandidatesServiceTests.AddExtractionAsync(setup.Fixture, [(a.NoteId, a.NoteNumber)]);

        StringAssert.Contains(await setup.CallAsync(AiActionRules.ProposeCard, ("name", "Microdrives"),
            ("noteNumbers", new[] { b.NoteNumber, extraction.NoteNumber, 9999, a.NoteNumber, b.NoteNumber })), "NOT done");
        var action = setup.Tools.TurnActions.Single();
        Assert.AreEqual($"Propose the knowledge card «Microdrives», from 2 notes: #{b.NoteNumber}, #{a.NoteNumber}", action.Text);
        Assert.IsEmpty((await setup.Service.Knowledge.GetCandidatesAsync()).Entity.Candidates);

        await setup.Tools.ExecuteActionsAsync([action]);
        Assert.AreEqual(EnumAiActionStatus.Done, action.Status, action.Result);

        var result = new Result();
        var detection = await KntKnowledgeCandidates.DetectAsync(setup.Service, result, CancellationToken.None);
        await KntKnowledgeCandidates.KeepAsync(setup.Service, detection, DateTime.Now, result);
        Assert.IsTrue(result.IsValid, result.ErrorMessage);
        var candidate = (await setup.Service.Knowledge.GetCandidatesAsync()).Entity.Candidates.Single(c => c.Name == "Microdrives");
        Assert.AreEqual((EnumKnowledgeCandidateSource.Assistant, 2, setup.Service.UserIdentityName), (candidate.Source, candidate.Notes, candidate.ProposedBy));
        Assert.IsNull(candidate.ExtractionNoteId);
        CollectionAssert.AreEqual(new[] { (b.NoteNumber, "Microdrives B"), (a.NoteNumber, "Microdrives A") }, candidate.Samples.Select(s => (s.NoteNumber, s.Topic)).ToArray());

        // Proposed already, and then with a card.
        setup.Tools.BeginTurn(null, null);
        StringAssert.Contains(await setup.CallAsync(AiActionRules.ProposeCard, ("name", "microdrives"), ("noteNumbers", new[] { a.NoteNumber })), "is proposed already");
        var accepted = await setup.Service.Knowledge.AcceptCandidateAsync(new KnowledgeCandidateAcceptDto { Key = candidate.Key, Name = "Microdrives" });
        Assert.IsTrue(accepted.IsValid, accepted.ErrorMessage);
        CollectionAssert.AreEqual(new[] { b.NoteId, a.NoteId }, (await setup.Service.Knowledge.GetCardsAsync()).Entity.Single().Header.StartNoteIds);
        StringAssert.Contains(await setup.CallAsync(AiActionRules.ProposeCard, ("name", "microdrives"), ("noteNumbers", new[] { a.NoteNumber })), "There is a card");
        Assert.IsEmpty(setup.Tools.TurnActions);
    }

    [TestMethod]
    public async Task ACard_IsNotProposedWithoutNotesOfThePeople_AndTheCommandLooksAgain()
    {
        using var setup = await SetupAsync();
        var note = await setup.Fixture.AddNoteAsync("A", "x");
        var extraction = await KnowledgeCandidatesServiceTests.AddExtractionAsync(setup.Fixture, [(note.NoteId, note.NoteNumber)]);

        Assert.AreEqual(AiKnowledgeActionRules.CardNeedsNotes, await setup.CallAsync(AiActionRules.ProposeCard, ("name", "X"), ("noteNumbers", new[] { extraction.NoteNumber })));

        async Task<string> ErrorAsync(KnowledgeCardProposalDto proposal) => (await setup.Service.Knowledge.ProposeCardAsync(proposal)).ErrorMessage;
        Assert.AreEqual(KntKnowledgeCandidateTexts.NoUsableNotes, await ErrorAsync(new() { Name = "X", NoteIds = [extraction.NoteId, Guid.NewGuid()] }));
        StringAssert.Contains(await ErrorAsync(new() { Name = "X" }), KntKnowledgeCandidateTexts.NotAnExtraction);
        StringAssert.Contains(await ErrorAsync(new() { Name = "X", NoteIds = [note.NoteId], ExtractionNoteId = extraction.NoteId }), KntKnowledgeCandidateTexts.NotAnExtraction);

        var notes = new List<Guid>();
        for (var i = 0; i < 22; i++)
            notes.Add((await setup.Fixture.AddNoteAsync($"N{i}", "x")).NoteId);
        var many = await setup.Service.Knowledge.ProposeCardAsync(new() { Name = "Many", NoteIds = notes });
        Assert.AreEqual((20, 20), (many.Entity.Notes, many.Entity.NoteIds.Count));
    }
}
