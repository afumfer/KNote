using System.Runtime.CompilerServices;
using KNote.Model;
using Microsoft.Extensions.AI;

namespace KNote.Ai;

// A turn that ends without an answer (KNote Atlas, stage 6, 6.2): small models sometimes think what they will do next («I should read the
// note #12») and end there, with no text and no call (qwen3.5:9b, up to half of the turns of some subjects). Then the model is asked to go
// on, once, with what its tools gave it, so that nothing is read twice; if it is empty again, the turn says so. A turn with an action (a
// card, a note created) is never asked again: it would propose it or do it twice.
public static class AiEmptyAnswer
{
    public const string NoAnswer = "*The AI model ended without writing an answer. Ask again, or choose another model.*";

    public const string GoOnPrompt = "[Your last answer came out empty: the user has seen nothing. Go on from here: call the tool you still need " +
        "or answer the user now, in their language. Do not mention this message.]";

    public static async IAsyncEnumerable<ChatResponseUpdate> StreamAsync(IChatClient chatClient, IList<ChatMessage> messages, ChatOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var calls = new List<FunctionCallContent>();
            var results = new Dictionary<string, FunctionResultContent>();
            var ended = false;
            await foreach (var update in chatClient.GetStreamingResponseAsync(messages, options, cancellationToken))
            {
                // Cut by its limit or by a filter of the provider: asking again ends the same.
                ended |= !string.IsNullOrWhiteSpace(update.Text) || update.FinishReason == ChatFinishReason.Length || update.FinishReason == ChatFinishReason.ContentFilter;
                foreach (var call in update.Contents.OfType<FunctionCallContent>())
                {
                    ended |= IsAction(call.Name);
                    calls.Add(call);
                }
                foreach (var result in update.Contents.OfType<FunctionResultContent>())
                    results[result.CallId] = result;
                yield return update;
            }
            if (ended)
                yield break;

            messages = [.. messages, .. Read(calls, results), new ChatMessage(ChatRole.User, GoOnPrompt)];
        }
        yield return new ChatResponseUpdate(ChatRole.Assistant, NoAnswer);
    }

    private static bool IsAction(string tool) =>
        AiActionRules.Kinds.Contains(tool) || tool is AiActionRules.CreateTask or AiActionRules.OpenNoteEditor;

    // What was called and what it gave, without what the model thought.
    private static IEnumerable<ChatMessage> Read(List<FunctionCallContent> calls, Dictionary<string, FunctionResultContent> results)
    {
        foreach (var call in calls.Where(c => results.ContainsKey(c.CallId)).DistinctBy(c => c.CallId))
        {
            yield return new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(call.CallId, call.Name, call.Arguments)]);
            yield return new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, results[call.CallId].Result)]);
        }
    }
}
