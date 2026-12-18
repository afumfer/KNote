using KNote.Ai;
using KNote.ClientWin.Tests.Fakes;
using KNote.Model;
using KNote.Model.Core;
using Microsoft.Extensions.AI;

namespace KNote.ClientWin.Tests;

/// <summary>
/// A batch that fits in the model's context but fills it leaves no room for its answer, which Ollama cuts without an error: it lost
/// facts of a knowledge card (32,411 tokens read of 32,768). The batch is read in two halves, as a refused one (AiSummaryEngine).
/// </summary>
[TestClass]
public class AiTruncatedAnswerTests
{
    private static readonly AiProviderRef Ollama = new() { Provider = EnumAiProvider.Ollama, Model = "qwen" };
    private static readonly AiProviderRef OpenAi = new() { Provider = EnumAiProvider.OpenAI, Model = "gpt" };

    [TestMethod]
    public async Task ABatchWhoseAnswerTheContextCut_IsReadInTwoHalves()
    {
        var (outcome, requests) = await RunAsync(Ollama, 2, request => request == "batch A+B" ? Cut(356) : Whole("notes of " + request));

        CollectionAssert.AreEqual(new[] { "batch A+B", "batch A", "batch B", "final notes of batch A|notes of batch B" }, requests);
        CollectionAssert.AreEqual(new[] { "notes of batch A", "notes of batch B" }, outcome.Notes.ToList());
    }

    [TestMethod]
    public async Task AnAnswerThatReachesItsCap_IsNotReadAgain()
    {
        var (outcome, requests) = await RunAsync(Ollama, 2, request => request == "batch A+B" ? Cut(SummaryBatches.NotesOutputTokens) : Whole("text"));

        Assert.AreEqual(2, requests.Count);
        CollectionAssert.AreEqual(new[] { "cut" }, outcome.Notes.ToList());
    }

    [TestMethod]
    public async Task ASinglePieceWhoseAnswerIsCut_KeepsWhatTheModelWrote()
    {
        var (outcome, requests) = await RunAsync(Ollama, 1, request => request == "batch A" ? Cut(356) : Whole("text"));

        Assert.AreEqual(2, requests.Count);
        CollectionAssert.AreEqual(new[] { "cut" }, outcome.Notes.ToList());
    }

    [TestMethod]
    public async Task AProviderWithoutACap_IsNotReadAgain()
    {
        var (_, requests) = await RunAsync(OpenAi, 2, request => request == "batch A+B" ? Cut(356) : Whole("text"));

        Assert.AreEqual(2, requests.Count);
    }

    private static async Task<(AiSummaryEngine.Outcome Outcome, List<string> Requests)> RunAsync(AiProviderRef provider, int pieces,
        Func<string, ChatResponseUpdate> answer)
    {
        var asked = new List<string>();
        var client = new FakeChatClient
        {
            GetStreamingResponseImpl = (messages, options, cancellationToken) =>
            {
                asked.Add(messages.Last().Text);
                return Stream(answer(asked[^1]));
            }
        };
        var requests = new AiSummaryEngine.Requests(
            batch => "batch " + string.Join("+", batch.Select(p => p.Text)),
            notes => "join " + string.Join("|", notes),
            notes => "final " + string.Join("|", notes),
            FinalOutputTokens: 1000);
        var read = new[] { "A", "B" }.Take(pieces).Select(text => new SummaryPiece(null, text)).ToList();

        return (await AiSummaryEngine.RunAsync(client, provider, "system", 16_384, read, requests, null, CancellationToken.None), asked);
    }

    private static ChatResponseUpdate Cut(int outputTokens) => Answer("cut", ChatFinishReason.Length, outputTokens);

    private static ChatResponseUpdate Whole(string text) => Answer(text, ChatFinishReason.Stop, 50);

    private static ChatResponseUpdate Answer(string text, ChatFinishReason finishReason, int outputTokens) =>
        new(ChatRole.Assistant, [new TextContent(text), new UsageContent(new UsageDetails { OutputTokenCount = outputTokens })]) { FinishReason = finishReason };

    private static async IAsyncEnumerable<ChatResponseUpdate> Stream(ChatResponseUpdate update)
    {
        await Task.Yield();
        yield return update;
    }
}
