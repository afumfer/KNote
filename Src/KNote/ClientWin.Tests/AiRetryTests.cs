using System.Net;
using KNote.Ai;
using KNote.ClientWin.Tests.Fakes;
using KNote.Model;
using Microsoft.Extensions.AI;
using OllamaSharp.Models.Exceptions;

namespace KNote.ClientWin.Tests;

/// <summary>
/// A call to the model that fails by the server is asked once more (AiResourceTask.AnswerAsync): an Ollama that crashed loading the
/// model answered 500 once and lost an extraction of 26 minutes. A call that fails by the request is not asked again.
/// </summary>
[TestClass]
public class AiRetryTests
{
    private static readonly AiProviderRef Ollama = new() { Provider = EnumAiProvider.Ollama, Model = "qwen" };

    [TestInitialize]
    public void NoWait() => AiResourceTask.RetryDelay = TimeSpan.Zero;

    [TestCleanup]
    public void Wait() => AiResourceTask.RetryDelay = TimeSpan.FromSeconds(10);

    [TestMethod]
    public async Task AFailureOfTheServer_IsAskedOnceMore()
    {
        var calls = 0;
        var client = Client(() => ++calls == 1 ? throw new OllamaException("llama-server process has terminated: exit status 0xc0000409") : "the answer");

        Assert.AreEqual("the answer", await AiSummaryEngine.AskAsync(client, Ollama, "system", "request", 100, CancellationToken.None));
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public async Task TwoFailures_AreTheError()
    {
        var calls = 0;
        var client = Client(() => { calls++; throw new HttpRequestException("Internal Server Error", null, HttpStatusCode.InternalServerError); });

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => AiSummaryEngine.AskAsync(client, Ollama, "system", "request", 100, CancellationToken.None));
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public async Task AFailureOfTheRequest_IsNotAskedAgain()
    {
        var calls = 0;
        var client = Client(() => { calls++; throw new HttpRequestException("Bad Request", null, HttpStatusCode.BadRequest); });

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => AiSummaryEngine.AskAsync(client, Ollama, "system", "request", 100, CancellationToken.None));
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    [DataRow("server", true)]
    [DataRow("no status", true)]
    [DataRow("cut", true)]
    [DataRow("ollama", true)]
    [DataRow("stream error", true)]
    [DataRow("bad request", false)]
    [DataRow("too many", false)]
    [DataRow("model not found", false)]
    [DataRow("tools", false)]
    [DataRow("context", false)]
    [DataRow("cancelled", false)]
    public void IsTransient_OnlyWhatTheServerOrTheConnectionFailed(string failure, bool transient)
    {
        Exception exception = failure switch
        {
            "server" => new HttpRequestException("x", null, HttpStatusCode.ServiceUnavailable),
            "no status" => new HttpRequestException("No connection could be made"),
            "cut" => new InvalidOperationException("stream", new IOException("The response ended prematurely")),
            "ollama" => new OllamaException("llama-server process has terminated"),
            "stream error" => new ResponseError("an error of the model runner"),
            "bad request" => new HttpRequestException("x", null, HttpStatusCode.BadRequest),
            "too many" => new HttpRequestException("x", null, HttpStatusCode.TooManyRequests),
            "model not found" => new OllamaException("model \"qwen9\" not found, try pulling it first"),
            "tools" => new ModelDoesNotSupportToolsException("qwen does not support tools"),
            "context" => new HttpRequestException("the input length exceeds the context length", null, HttpStatusCode.InternalServerError),
            _ => new OperationCanceledException()
        };

        Assert.AreEqual(transient, AiResourceTask.IsTransient(exception));
    }

    private static FakeChatClient Client(Func<string> answer) => new()
    {
        GetStreamingResponseImpl = (messages, options, cancellationToken) => Stream(answer)
    };

    private static async IAsyncEnumerable<ChatResponseUpdate> Stream(Func<string> answer)
    {
        await Task.Yield();
        yield return new ChatResponseUpdate(ChatRole.Assistant, answer());
    }
}
