using System.Diagnostics;
using KNote.Model;
using Microsoft.Extensions.AI;
using KNote.Ai.Resources;

namespace KNote.Ai;

// "Test" of a configured AI provider, common to ClientWin (AiProviderEditorCtrl) and KNote Local (api/local/ai/test):
// a chat model answers a minimal question; an embedding model gives the vector of a short text, with its dimensions. An
// Ollama chat model with a web search key also searches once with it (ollama.com's web search).
// The result says what happened in words a user understands (a model not downloaded, a host that does not answer...).
public static class AiProviderTester
{
    public const string ChatTestPrompt = "Reply with the single word OK.";
    public const string EmbeddingsTestText = "KNote test";

    public static async Task<Result<string>> TestAsync(AiProviderRef providerRef, CancellationToken cancellationToken = default,
        HttpClient webSearchHttpClient = null)
    {
        var result = new Result<string>();
        if (providerRef is null)
        {
            result.AddErrorMessage(AiTexts.AiProviderTester_ThereIsNoAIProviderTo);
            return result;
        }
        if (!providerRef.IsValid())
        {
            result.AddErrorMessage(providerRef.GetErrorMessage());
            return result;
        }

        var watch = Stopwatch.StartNew();
        try
        {
            if (providerRef.IsEmbeddings)
            {
                var generator = AiEmbeddingGeneratorFactory.CreateKntGenerator(providerRef);
                var vectors = await generator.GenerateAsync(new[] { EmbeddingsTestText }, cancellationToken);
                result.Entity = string.Format(AiTexts.AiProviderTester_TheEmbeddingModelAnsweredInMs, watch.ElapsedMilliseconds, vectors[0].Length);
            }
            else
            {
                var client = AiChatClientFactory.Create(providerRef);
                var response = await client.GetResponseAsync(ChatTestPrompt, cancellationToken: cancellationToken);
                var text = (response.Text ?? "").Trim();
                if (text.Length > 80)
                    text = text[..80] + "…";
                result.Entity = string.Format(AiTexts.AiProviderTester_TheModelAnsweredInMs, watch.ElapsedMilliseconds, text);

                if (providerRef.Provider == EnumAiProvider.Ollama && !string.IsNullOrWhiteSpace(providerRef.WebSearchApiKey))
                {
                    var error = await new OllamaWebSearch(providerRef.WebSearchApiKey, webSearchHttpClient).TestAsync(cancellationToken);
                    if (error != null)
                        result.AddErrorMessage(string.Format(AiTexts.ProviderTest_WebSearchKeyFails, result.Entity, error.Replace("Error: ", "")));
                    else
                        result.Entity += AiTexts.AiProviderTester_TheWebSearchKeyWorks;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            result.AddErrorMessage(string.Format(AiTexts.AiProviderTester_TheProviderDidNotAnswerIn, watch.Elapsed.TotalSeconds));
        }
        catch (Exception ex)
        {
            result.AddErrorMessage(Explain(providerRef, ex));
        }
        return result;
    }

    // The provider's error, with what to do in the usual cases.
    internal static string Explain(AiProviderRef providerRef, Exception ex)
    {
        var message = ex.GetBaseException().Message;

        // No answer at all (connection refused, unknown host...): an HttpRequestException without a status code.
        if (Chain(ex).Any(e => e is HttpRequestException { StatusCode: null }))
            return providerRef.Provider == EnumAiProvider.Ollama
                ? string.Format(AiTexts.AiProviderTester_OllamaDoesNotAnswerAtCheck, providerRef.Host, message)
                : string.Format(AiTexts.AiProviderTester_TheProviderCouldNotBeReached, message);

        if (message.Contains("not found", StringComparison.OrdinalIgnoreCase) && providerRef.Provider == EnumAiProvider.Ollama)
            return string.Format(AiTexts.AiProviderTester_OllamaDoesNotHaveTheModel, providerRef.Model, providerRef.Model, message);

        if (message.Contains("401") || message.Contains("invalid x-api-key", StringComparison.OrdinalIgnoreCase)
            || message.Contains("Incorrect API key", StringComparison.OrdinalIgnoreCase))
            return string.Format(AiTexts.AiProviderTester_TheProviderRefusedTheAPIKey, message);

        if (message.Contains("does not support", StringComparison.OrdinalIgnoreCase))
            return string.Format(providerRef.IsEmbeddings ? AiTexts.ProviderTest_NotAnEmbeddingModel : AiTexts.ProviderTest_NotAChatModel, providerRef.Model, message);

        return message;
    }

    private static IEnumerable<Exception> Chain(Exception ex)
    {
        for (var e = ex; e != null; e = e.InnerException)
            yield return e;
    }
}
