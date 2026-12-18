using System.Text;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace KNote.Ai;

/// <summary>
/// What the tasks of the resources share (KNote Atlas, stage 4, D13): describing a photo (AiPhotoDescriber), summarizing a
/// document (AiDocumentSummarizer) and transcribing a scanned page (AiPageTranscriber). What the AI receives for the task
/// (rules, instructions, profile and the glossary terms of the texts), the options measured in 4.0 and the answer read through
/// a stream. No tools: the model can only answer with text.
/// </summary>
internal static class AiResourceTask
{
    // Measured in 4.0 with qwen3.5:9b: about 70 tokens per description (and some 130 per summary, 4.4c). The cap stops a model
    // that repeats itself; it is only given to Ollama, whose reasoning is turned off: a reasoning model of another provider
    // would spend it thinking.
    private const int OllamaMaxOutputTokens = 500;

    /// <summary>
    /// The temperature, the cap and the reasoning turned off were measured with Ollama (4.0), and only go to it: OpenAI's
    /// reasoning models answer 400 to a temperature, as the assistant, which never sends one.
    /// </summary>
    public static ChatOptions Options(AiProviderRef provider, int maxOutputTokens = OllamaMaxOutputTokens)
    {
        var options = new ChatOptions();
        if (provider.Provider == EnumAiProvider.Ollama)
        {
            options.Temperature = 0.2f;
            options.MaxOutputTokens = maxOutputTokens;
            options.Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None };
        }
        return options;
    }

    /// <summary>
    /// Through a stream, as the assistant: a whole answer in one request would have to come before HttpClient's timeout. A call
    /// that fails by the server (an error of Ollama, a 5xx, the connection cut) is asked once more after RetryDelay: an Ollama that
    /// crashed loading the model answered 500 once and a run of 26 minutes was lost. The SDKs of OpenAI and Anthropic already retry.
    /// </summary>
    public static async Task<string> AnswerAsync(IChatClient chatClient, AiProviderRef provider, List<ChatMessage> messages,
        CancellationToken cancellationToken, int maxOutputTokens = OllamaMaxOutputTokens, ILogger logger = null) =>
        (await ReadAsync(chatClient, provider, messages, cancellationToken, maxOutputTokens, logger)).Text;

    /// <summary>The answer of a call, and whether the end of the model's context cut it before its own cap (CutByContext).</summary>
    internal readonly record struct Answer(string Text, bool CutByContext);

    /// <summary>As AnswerAsync, for who can ask for less when the context cut the answer (AiSummaryEngine.AskFittingAsync).</summary>
    public static async Task<Answer> ReadAsync(IChatClient chatClient, AiProviderRef provider, List<ChatMessage> messages,
        CancellationToken cancellationToken, int maxOutputTokens = OllamaMaxOutputTokens, ILogger logger = null)
    {
        var answer = await ReadRetryingAsync(chatClient, provider, messages, cancellationToken, maxOutputTokens, logger);
        if (answer.CutByContext)
            logger?.LogWarning("The context of the model «{model}» ended before its answer, which was cut.", provider.Model);
        return answer;
    }

    private static async Task<Answer> ReadRetryingAsync(IChatClient chatClient, AiProviderRef provider, List<ChatMessage> messages,
        CancellationToken cancellationToken, int maxOutputTokens, ILogger logger)
    {
        try
        {
            return await AnswerOnceAsync(chatClient, provider, messages, cancellationToken, maxOutputTokens);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && IsTransient(ex))
        {
            logger?.LogWarning(ex, "The model «{model}» failed ({error}); asked again in {seconds} s.", provider.Model, ex.Message,
                RetryDelay.TotalSeconds);
            await Task.Delay(RetryDelay, cancellationToken);
            return await AnswerOnceAsync(chatClient, provider, messages, cancellationToken, maxOutputTokens);
        }
    }

    // The tests make it zero.
    internal static TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Whether a failed call can work if asked again: the server failed or the connection was cut, not the request
    /// (longer than the context, a model that doesn't exist or doesn't support it, a cancellation).</summary>
    internal static bool IsTransient(Exception exception)
    {
        if (exception is OperationCanceledException || AiSummaryEngine.IsContextExceeded(exception))
            return false;
        for (var ex = exception; ex != null; ex = ex.InnerException)
            switch (ex)
            {
                case OllamaSharp.Models.Exceptions.ModelDoesNotSupportToolsException:
                    return false;
                case OllamaSharp.Models.Exceptions.OllamaException or OllamaSharp.Models.Exceptions.ResponseError:
                    return !ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase);
                case HttpRequestException http:
                    return http.StatusCode == null || (int)http.StatusCode >= 500;
                case IOException:
                    return true;
            }
        return false;
    }

    private static async Task<Answer> AnswerOnceAsync(IChatClient chatClient, AiProviderRef provider, List<ChatMessage> messages,
        CancellationToken cancellationToken, int maxOutputTokens)
    {
        var answer = new StringBuilder();
        var options = Options(provider, maxOutputTokens);
        ChatFinishReason? finishReason = null;
        long? outputTokens = null;
        await foreach (var update in chatClient.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            finishReason = update.FinishReason ?? finishReason;
            foreach (var content in update.Contents)
                if (content is TextContent text)
                    answer.Append(text.Text);
                else if (content is UsageContent usage)
                    outputTokens = usage.Details.OutputTokenCount ?? outputTokens;
        }
        // Ollama ends with «length» both at the cap (num_predict) and at the end of the context: only the second one writes fewer
        // tokens than the cap. The other providers get no cap, so their «length» says nothing of the context.
        var cutByContext = finishReason == ChatFinishReason.Length && outputTokens < options.MaxOutputTokens;
        return new Answer(answer.ToString(), cutByContext);
    }

    /// <summary>What the AI receives for the task, with the glossary terms of the texts. Without it (an error), KNote's rules and instructions.</summary>
    public static async Task<string> SystemPromptAsync(IKntService service, AiTask task, IEnumerable<string> texts, ILogger logger)
    {
        try
        {
            var composed = await service.AtlasContext.ComposeAsync(new AiComposeRequestDto
            {
                TaskKey = task.Key,
                Texts = texts.Where(t => !string.IsNullOrWhiteSpace(t)).ToList()
            });
            if (composed.IsValid && composed.Entity != null)
                return composed.Entity.Text;
            logger?.LogWarning("The context of «{task}» could not be put together: {error}", task.Name, composed.ErrorMessage);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "The context of «{task}» could not be put together.", task.Name);
        }

        return AiPromptComposer.Compose(new AiPromptComposer.Parts
        {
            Task = task,
            RepositoryName = service.RepositoryRef?.Name,
            UserName = service.UserIdentityName,
            CitationMark = service.RepositoryRef?.CitationMark ?? NoteCitationLinker.DefaultMark
        }).Text;
    }
}
