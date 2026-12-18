using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace KNote.Ai;

/// <summary>
/// The engine of the summaries of KNote Atlas (stage 2, D11): reads pieces (pages of a document, later notes) in batches that fit in
/// the model's context and writes notes of each one; joins the notes while they don't fit together («summaries of summaries»);
/// and writes the final text from them. It doesn't know where the pieces come from: what each call asks is given by the caller
/// (LongDocumentRules for a document). Tool-less calls (AiResourceTask), with the reasoning turned off; it stops between calls when
/// canceled, and nothing is kept: what it writes is only the result. A batch the provider refuses as longer than the context, or whose
/// answer the context cut, is read in two halves (AskFittingAsync).
/// </summary>
public static class AiSummaryEngine
{
    /// <summary>What a summary asks the model: the request of a batch of pieces, of a join of notes and of the final text.</summary>
    public sealed record Requests(
        Func<IReadOnlyList<SummaryPiece>, string> Batch,
        Func<IReadOnlyList<string>, string> Join,
        Func<IReadOnlyList<string>, string> Final,
        int FinalOutputTokens,
        int FinalExtraCharacters = 0);

    /// <summary>How it goes: the phase and the calls done of the ones planned (the joins are known as they come).</summary>
    public sealed record Step(EnumDocumentProcessPhase Phase, int CallsDone, int CallsTotal);

    /// <summary>The final text; the characters read and the calls; and the notes it was written from (a period summary writes more
    /// parts from them, 2.6).</summary>
    public sealed record Outcome(string Text, int CharactersRead, int Calls, IReadOnlyList<string> Notes);

    /// <summary>Notes joined until they fit together in a final call: the notes, the characters read and the calls of the joins.</summary>
    public sealed record Joined(List<string> Notes, int CharactersRead, int Calls);

    /// <summary>The characters of the pieces of a batch and of the final call, with this system prompt and context.</summary>
    public static (int Batch, int Final) Budgets(int contextTokens, int systemPromptCharacters, int finalOutputTokens) =>
        (SummaryBatches.InputCharacters(contextTokens, systemPromptCharacters, SummaryBatches.NotesOutputTokens),
         SummaryBatches.InputCharacters(contextTokens, systemPromptCharacters, finalOutputTokens));

    /// <summary>Why the context is too small for these budgets (a summary, a shorter one or a larger «Context size»), or null.</summary>
    public static string ContextTooSmall(int contextTokens, int batchCharacters, int finalCharacters) =>
        batchCharacters < SummaryBatches.MinInputCharacters || finalCharacters < SummaryBatches.MinInputCharacters
            ? $"The context of the model ({contextTokens} tokens) is too small for this summary: ask for a shorter one, or give its provider a larger «Context size»."
            : null;

    public static async Task<Outcome> RunAsync(IChatClient chatClient, AiProviderRef provider, string systemPrompt, int contextTokens,
        IReadOnlyList<SummaryPiece> pieces, Requests requests, Action<Step> progress, CancellationToken cancellationToken,
        ILogger logger = null)
    {
        var (batchCharacters, finalCharacters) = Budgets(contextTokens, systemPrompt.Length, requests.FinalOutputTokens);
        // The final call can carry more than the notes (a card brought up to date by parts, K17, carries the card as it is).
        finalCharacters = Budgets(contextTokens, systemPrompt.Length + requests.FinalExtraCharacters, requests.FinalOutputTokens).Final;
        var tooSmall = ContextTooSmall(contextTokens, batchCharacters, finalCharacters);
        if (tooSmall != null)
            throw new InvalidOperationException(tooSmall);

        var batches = SummaryBatches.Group(pieces, SummaryBatches.PieceLength, batchCharacters);
        var callsTotal = SummaryEstimate.For(pieces, batchCharacters, finalCharacters).Calls;
        var callsDone = 0;
        var read = 0;

        var notes = new List<string>();
        foreach (var batch in batches)
        {
            progress?.Invoke(new Step(EnumDocumentProcessPhase.Reading, callsDone, callsTotal));
            await AskFittingAsync(batch, requests.Batch,
                request => ReadAsync(chatClient, provider, systemPrompt, request, SummaryBatches.NotesOutputTokens, cancellationToken, logger),
                (_, answer, length) =>
                {
                    read += length;
                    callsDone++;
                    if (answer.Length > 0)
                        notes.Add(answer);
                },
                () =>
                {
                    callsTotal++;
                    progress?.Invoke(new Step(EnumDocumentProcessPhase.Reading, callsDone, callsTotal));
                });
        }
        if (notes.Count == 0)
            throw new InvalidOperationException($"The model {provider.Model} gave no notes of the document.");

        var before = callsDone;
        var joined = await JoinAsync(chatClient, provider, systemPrompt, notes, batchCharacters, finalCharacters, requests.Join,
            (done, planned) =>
            {
                callsTotal = Math.Max(callsTotal, before + planned + 1);
                progress?.Invoke(new Step(EnumDocumentProcessPhase.Joining, before + done, callsTotal));
            }, cancellationToken, logger);
        read += joined.CharactersRead;
        callsDone += joined.Calls;

        progress?.Invoke(new Step(EnumDocumentProcessPhase.Writing, callsDone, callsDone + 1));
        var finalRequest = requests.Final(joined.Notes);
        var text = await AskAsync(chatClient, provider, systemPrompt, finalRequest, requests.FinalOutputTokens, cancellationToken, logger);
        read += finalRequest.Length;
        callsDone++;
        if (text.Length == 0)
            throw new InvalidOperationException($"The model {provider.Model} gave no summary.");

        return new Outcome(text, read, callsDone, joined.Notes);
    }

    /// <summary>
    /// Summaries of summaries: the notes joined in batches while they don't fit together in a final call of finalCharacters.
    /// progress: before each join, the joins done and the ones planned so far (done included).
    /// </summary>
    public static async Task<Joined> JoinAsync(IChatClient chatClient, AiProviderRef provider, string systemPrompt, IReadOnlyList<string> notes,
        int batchCharacters, int finalCharacters, Func<IReadOnlyList<string>, string> join, Action<int, int> progress, CancellationToken cancellationToken,
        ILogger logger = null)
    {
        var current = notes.ToList();
        var read = 0;
        var calls = 0;
        while (current.Count > 1 && !SummaryBatches.Fit(current, finalCharacters))
        {
            var groups = SummaryBatches.Group(current, n => n.Length + LongDocumentRules.NotesSeparator.Length, batchCharacters);
            if (groups.Count >= current.Count)
                break;

            var planned = calls + groups.Count(g => g.Count > 1);
            var joined = new List<string>();
            foreach (var group in groups)
            {
                if (group.Count == 1)
                {
                    joined.Add(group[0]);
                    continue;
                }
                progress?.Invoke(calls, planned);
                await AskFittingAsync(group, join,
                    request => ReadAsync(chatClient, provider, systemPrompt, request, SummaryBatches.NotesOutputTokens, cancellationToken, logger),
                    (part, answer, length) =>
                    {
                        read += length;
                        calls++;
                        joined.Add(answer.Length > 0 ? answer : string.Join(LongDocumentRules.NotesSeparator, part));
                    },
                    () =>
                    {
                        planned++;
                        progress?.Invoke(calls, planned);
                    });
            }
            // Split groups (AskFittingAsync) give more notes: a round that doesn't leave fewer would be repeated for ever.
            var fewer = joined.Count < current.Count;
            current = joined;
            if (!fewer)
                break;
        }
        return new Joined(current, read, calls);
    }

    /// <summary>
    /// The call of a batch (of pieces or of notes) and, if the provider refuses it as longer than the context (the characters per
    /// token are an estimate: SummaryBatches.CharactersPerToken) or it fits but leaves no room for the whole answer, which comes cut,
    /// the batch in two halves, each one read the same way. answered: each call whose answer is used, in order, with its items, its
    /// answer and the characters of its request; split: each batch split, before its halves. A single item that doesn't fit is the
    /// provider's error; one whose answer is cut keeps what the model wrote.
    /// </summary>
    private static async Task AskFittingAsync<T>(IReadOnlyList<T> items, Func<IReadOnlyList<T>, string> request,
        Func<string, Task<AiResourceTask.Answer>> ask, Action<IReadOnlyList<T>, string, int> answered, Action split)
    {
        var text = request(items);
        AiResourceTask.Answer? answer = null;
        try
        {
            answer = await ask(text);
        }
        catch (Exception ex) when (items.Count > 1 && IsContextExceeded(ex))
        {
        }
        if (answer == null || (answer.Value.CutByContext && items.Count > 1))
        {
            split?.Invoke();
            var half = items.Count / 2;
            await AskFittingAsync(items.Take(half).ToList(), request, ask, answered, split);
            await AskFittingAsync(items.Skip(half).ToList(), request, ask, answered, split);
            return;
        }
        answered(items, answer.Value.Text, text.Length);
    }

    /// <summary>Whether the provider refused the call as longer than the context (the message of the exception or of an inner one).</summary>
    public static bool IsContextExceeded(Exception exception)
    {
        for (var ex = exception; ex != null; ex = ex.InnerException)
            if (ex is not OperationCanceledException && SummaryBatches.IsContextExceeded(ex.Message))
                return true;
        return false;
    }

    /// <summary>One call of the summary: a request with the system prompt, without tools; its answer, trimmed.</summary>
    public static async Task<string> AskAsync(IChatClient chatClient, AiProviderRef provider, string systemPrompt, string request,
        int maxOutputTokens, CancellationToken cancellationToken, ILogger logger = null) =>
        (await ReadAsync(chatClient, provider, systemPrompt, request, maxOutputTokens, cancellationToken, logger)).Text;

    private static async Task<AiResourceTask.Answer> ReadAsync(IChatClient chatClient, AiProviderRef provider, string systemPrompt, string request,
        int maxOutputTokens, CancellationToken cancellationToken, ILogger logger)
    {
        cancellationToken.ThrowIfCancellationRequested();
        List<ChatMessage> messages = [new(ChatRole.System, systemPrompt), new(ChatRole.User, request)];
        var answer = await AiResourceTask.ReadAsync(chatClient, provider, messages, cancellationToken, maxOutputTokens, logger);
        return answer with { Text = answer.Text.Trim() };
    }
}
