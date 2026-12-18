using KNote.Ai;
using KNote.ClientWin.Tests.Fakes;
using KNote.Model;
using KNote.Model.Dto;
using Microsoft.Extensions.AI;

namespace KNote.ClientWin.Tests;

/// <summary>
/// A turn that ends without an answer (KNote Atlas, 6.2): the model is asked to go on, once, with what its tools gave it; empty again, the
/// turn says so. Never after an action, nor when it was cut.
/// </summary>
[TestClass]
public class AiEmptyAnswerTests
{
    private static ChatResponseUpdate Update(params AIContent[] contents) => new(ChatRole.Assistant, contents);

    // Each call to the model streams the next list, and what it received is kept.
    private static async Task<(AiChatTurnDto Turn, List<List<ChatMessage>> Received)> TurnAsync(params ChatResponseUpdate[][] calls)
    {
        var received = new List<List<ChatMessage>>();
        async IAsyncEnumerable<ChatResponseUpdate> Stream(IEnumerable<ChatMessage> messages)
        {
            received.Add(messages.ToList());
            foreach (var update in calls[received.Count - 1])
            {
                await Task.Yield();
                yield return update;
            }
        }

        var chatClient = new FakeChatClient { GetStreamingResponseImpl = (messages, _, _) => Stream(messages) };
        AiChatTurnDto? turn = null;
        await foreach (var e in AiChatTurnStreamer.StreamAsync(chatClient, "system", null, "What is QLNET?"))
            turn = e.Turn ?? turn;
        return (turn!, received);
    }

    [TestMethod]
    public async Task AnEmptyAnswer_IsAskedToGoOnOnce_WithWhatItRead()
    {
        var (turn, received) = await TurnAsync(
            [
                Update(new FunctionCallContent("1", "search_notes", new Dictionary<string, object?> { ["textSearch"] = "QLNET" })),
                new ChatResponseUpdate(ChatRole.Tool, [new FunctionResultContent("1", "note #71")]),
                Update(new TextReasoningContent("I should read #71")), Update(new UsageContent(new() { InputTokenCount = 10, OutputTokenCount = 1 }))
            ],
            [Update(new TextContent("A network (#71).")), Update(new UsageContent(new() { InputTokenCount = 20, OutputTokenCount = 2 }))]);

        Assert.AreEqual("A network (#71).", turn.Answer);
        Assert.AreEqual(30, turn.InputTokens, "both calls count");
        Assert.HasCount(2, received);
        var again = received[1];
        Assert.AreEqual("QLNET", again.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Single().Arguments!["textSearch"]);
        Assert.AreEqual("note #71", again.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single().Result);
        Assert.AreEqual(AiEmptyAnswer.GoOnPrompt, again[^1].Text);
        Assert.AreEqual("What is QLNET?", turn.Prompt, "what was added is not of the conversation");
    }

    [TestMethod]
    public async Task EmptyTwice_TheTurnSaysSo()
    {
        var (turn, received) = await TurnAsync([Update(new TextReasoningContent("Hmm"))], [Update(new TextContent("  "))]);

        StringAssert.Contains(turn.Answer, AiEmptyAnswer.NoAnswer);
        Assert.HasCount(2, received);
    }

    [TestMethod]
    public async Task AnAnswer_AnAction_OrATextCut_IsNotAskedAgain()
    {
        Assert.HasCount(1, (await TurnAsync([Update(new TextContent("Yes"))])).Received);

        var (proposed, calls) = await TurnAsync([Update(new FunctionCallContent("1", AiActionRules.SetTags)), new ChatResponseUpdate(ChatRole.Tool, [new FunctionResultContent("1", "Proposed")])]);
        Assert.HasCount(1, calls, "the card is the answer");
        Assert.AreEqual("", proposed.Answer);

        var (cut, cutCalls) = await TurnAsync([new ChatResponseUpdate { Role = ChatRole.Assistant, FinishReason = ChatFinishReason.Length }]);
        Assert.HasCount(1, cutCalls);
        Assert.IsTrue(cut.Truncated);
    }
}
