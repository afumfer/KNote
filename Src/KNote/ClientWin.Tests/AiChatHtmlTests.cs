using System.Net;
using System.Text.Json;
using KNote.ClientWin.Core;
using KNote.Model.Dto;

namespace KNote.ClientWin.Tests;

[TestClass]
public class AiChatHtmlTests
{
    private const string Provider = "Claude";

    private static AiChatTurnDto Turn(string prompt, string answer, bool truncated = false) => new()
    {
        Prompt = prompt,
        Answer = answer,
        InputTokens = 3,
        OutputTokens = 2,
        TotalTokens = 5,
        ProcessingTime = TimeSpan.FromSeconds(1.2),
        Truncated = truncated
    };

    [TestMethod]
    public void Page_ShowsEveryTurnInOrder_WithTheChatStyleAndScript()
    {
        var html = AiChatHtml.Page(new[] { Turn("First question", "First answer"), Turn("Second question", "Second answer") }, Provider, "<style>/*md*/</style>");

        var positions = new[] { "First question", "First answer", "Second question", "Second answer" }
            .Select(text => html.IndexOf(text, StringComparison.Ordinal)).ToArray();
        CollectionAssert.DoesNotContain(positions, -1);
        CollectionAssert.AreEqual(positions.OrderBy(p => p).ToArray(), positions);
        StringAssert.Contains(html, "<style>/*md*/</style>");
        StringAssert.Contains(html, ".msg.user");          // KNoteAIChat.css, embedded
        StringAssert.Contains(html, "window.kntChat");
    }

    [TestMethod]
    public void Page_NoTurns_HasAnEmptyChat()
    {
        var html = AiChatHtml.Page(Array.Empty<AiChatTurnDto>(), Provider, "");

        StringAssert.Contains(html, "<main id=\"chat\"></main>");
    }

    [TestMethod]
    public void UserMessage_IsPlainText()
    {
        var html = AiChatHtml.UserMessage("Is <b>this</b> & **that** bold?");

        StringAssert.Contains(html, "Is &lt;b&gt;this&lt;/b&gt; &amp; **that** bold?");
        StringAssert.Contains(html, "class=\"msg user\"");
    }

    [TestMethod]
    public void AssistantMessage_RendersMarkdown_WithAuthorAndFooter()
    {
        var turn = Turn("q", "Some **bold** text");

        var html = AiChatHtml.AssistantMessage(turn, Provider);

        StringAssert.Contains(html, "<strong>bold</strong>");
        StringAssert.Contains(html, "Assistant · Claude");
        StringAssert.Contains(html, $"<div class=\"meta\">{WebUtility.HtmlEncode(turn.UsageSummary())}</div>");
        StringAssert.Contains(html, "class=\"msg assistant\"");
    }

    [TestMethod]
    public void MarkdownToHtml_RawHtmlOfTheModel_IsShownAsText()
    {
        var html = AiChatHtml.MarkdownToHtml("Hi <img src=x onerror=alert(1)> <script>alert(2)</script>");

        Assert.IsFalse(html.Contains("<img", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(html.Contains("<script", StringComparison.OrdinalIgnoreCase));
        StringAssert.Contains(html, "&lt;script&gt;");
    }

    [TestMethod]
    public void PendingAnswer_NothingReceivedYet_ShowsTheTypingIndicator()
    {
        var html = AiChatHtml.PendingAnswer("Claude", null);

        StringAssert.Contains(html, "class=\"typing\"");
        StringAssert.Contains(html, "msg assistant pending");
    }

    [TestMethod]
    public void PendingAnswer_TextReceived_RendersIt()
    {
        var html = AiChatHtml.PendingAnswer("Claude", "- one\r\n- tw");

        StringAssert.Contains(html, "<li>tw</li>");
        Assert.IsFalse(html.Contains("class=\"typing\""));
    }

    [TestMethod]
    public void FailedAnswer_KeepsWhatArrived_MarkedAsFailed()
    {
        var html = AiChatHtml.FailedAnswer("Claude", "partial");

        StringAssert.Contains(html, "msg assistant failed");
        StringAssert.Contains(html, "partial");
        StringAssert.Contains(html, "request failed");
    }

    [TestMethod]
    public void StoppedAnswer_KeepsWhatArrived_MarkedAsStopped()
    {
        var html = AiChatHtml.StoppedAnswer("Claude", "partial");

        StringAssert.Contains(html, "msg assistant failed");
        StringAssert.Contains(html, "partial");
        StringAssert.Contains(html, "Stopped: this answer is not part of the conversation.");
    }

    [TestMethod]
    public void UsageSummary_ReportedTokens_ShowsInOutAndTotal()
    {
        Assert.AreEqual("3 in · 2 out · 5 tokens · 1.2 s", Turn("q", "a").UsageSummary());
    }

    [TestMethod]
    public void UsageSummary_EstimatedTokens_SaysSo()
    {
        var turn = new AiChatTurnDto { Prompt = "q", Answer = "a", ProcessingTime = TimeSpan.FromSeconds(2), TotalTokens = 12, TokensEstimated = true };

        Assert.AreEqual("~12 tokens (estimated) · 2.0 s", turn.UsageSummary());
    }

    [TestMethod]
    public void Page_ModelInfoHidden_HidesItWithTheBodyClass()
    {
        Assert.IsFalse(AiChatHtml.Page(new[] { Turn("q", "a") }, Provider, "", showModelInfo: true).Contains("hide-model-info\">"));
        StringAssert.Contains(AiChatHtml.Page(new[] { Turn("q", "a") }, Provider, "", showModelInfo: false), "<body class=\"hide-model-info\">");
    }

    [TestMethod]
    [DataRow(Keys.Control | Keys.K, "Ctrl+K")]
    [DataRow(Keys.Control | Keys.Return, "Ctrl+Enter")]
    [DataRow(Keys.Control | Keys.Shift | Keys.F5, "Ctrl+Shift+F5")]
    [DataRow(Keys.Alt | Keys.D1, "Alt+D1")]
    public void ShortcutText_NamesTheKeysAsThePageScriptDoes(Keys keys, string expected)
    {
        Assert.AreEqual(expected, AiChatHtml.ShortcutText(keys));
    }

    [TestMethod]
    public void Page_PassesTheHostShortcutsToItsScript()
    {
        var shortcuts = new[] { "Ctrl+K", "Ctrl+Enter" };

        var html = AiChatHtml.Page(Array.Empty<AiChatTurnDto>(), Provider, "", hostShortcuts: shortcuts);

        // As a JSON array, a valid JavaScript literal ("+" may be escaped as +: the same string).
        StringAssert.Contains(html, $"window.kntChatShortcuts = {JsonSerializer.Serialize(shortcuts)};");
        StringAssert.Contains(html, "window.chrome.webview.postMessage(shortcut)");
    }

    [TestMethod]
    public void AssistantMessage_TruncatedAnswer_ShowsTheNoticeApartFromTheModelInfo()
    {
        var html = AiChatHtml.AssistantMessage(Turn("q", "Once upon a", truncated: true), Provider);

        StringAssert.Contains(html, $"<div class=\"notice\">{WebUtility.HtmlEncode(AiChatTurnDto.TruncatedNotice)}</div>");
        Assert.IsFalse(AiChatHtml.AssistantMessage(Turn("q", "The end."), Provider).Contains("class=\"notice\""));
    }

    private static AiAssistantGuideDto Guide() => new()
    {
        Title = "What the assistant can do",
        About = "Chat about anything, & also with your notes.",
        Intro = "I work with your notes. Try, for example:",
        Footer = "Most changes are proposed first.",
        MoreLink = "What can it do, and what not?",
        RepositoryName = "Work",
        Groups =
        [
            new() { Id = "find", Title = "Find and read", Available = true, Examples = ["What notes do I have about <budget>?", "Summarize note #123"] },
            new() { Id = "hygiene", Title = "Tidy up", Available = true, Examples = [] },
            new() { Id = "internet", Title = "Internet", Available = false, Examples = ["Search the news"], Limits = ["No Internet."] }
        ],
        Markdown = "## Find and read\n\n- *Summarize note #123*\n\n> No Internet.\n\n<b>raw</b>"
    };

    [TestMethod]
    public void Page_NoTurnsWithAGuide_StartsWithTheWelcome_OnlyWithTheGroupsToTry()
    {
        var html = AiChatHtml.Page(Array.Empty<AiChatTurnDto>(), Provider, "", guide: Guide());

        StringAssert.Contains(html, "<section id=\"welcome\">");
        Assert.IsTrue(html.IndexOf("id=\"welcome\"", StringComparison.Ordinal) < html.IndexOf("id=\"chat\"", StringComparison.Ordinal));
        StringAssert.Contains(html, "<main id=\"chat\"></main>");
        StringAssert.Contains(html, "<p class=\"welcome-about\">Chat about anything, &amp; also with your notes.</p><p class=\"welcome-intro\">");
        StringAssert.Contains(html, "I work with your notes. Try, for example:");
        StringAssert.Contains(html, "Find and read");
        // The example is a button with its text, encoded, in the button and in what it posts.
        var example = WebUtility.HtmlEncode("What notes do I have about <budget>?");
        StringAssert.Contains(html, $"data-example=\"{example}\">{example}</button>");
        // Without examples or not available now: not in the welcome (the whole guide says why).
        Assert.IsFalse(html.Contains("Tidy up"));
        Assert.IsFalse(html.Contains("Search the news"));
        StringAssert.Contains(html, "Most changes are proposed first.");
        StringAssert.Contains(html, "data-guide>What can it do, and what not?</button>");
    }

    [TestMethod]
    public void Page_WithTurns_HasNoWelcome()
    {
        var html = AiChatHtml.Page(new[] { Turn("q", "a") }, Provider, "", guide: Guide());

        Assert.IsFalse(html.Contains("id=\"welcome\""));
    }

    [TestMethod]
    public void TryReadExample_ReadsWhatTheWelcomePosts_AndNothingElse()
    {
        Assert.IsTrue(AiChatHtml.TryReadExample("knt-example:Summarize note #123", out var example));
        Assert.AreEqual("Summarize note #123", example);
        Assert.IsFalse(AiChatHtml.TryReadExample("knt-example:", out _));
        Assert.IsFalse(AiChatHtml.TryReadExample(AiChatHtml.GuideMessage, out _));
        Assert.IsFalse(AiChatHtml.TryReadExample("F1", out _));
        Assert.IsFalse(AiChatHtml.TryReadExample(null, out _));
        // The page's script posts these same texts.
        var page = AiChatHtml.Page(Array.Empty<AiChatTurnDto>(), Provider, "");
        StringAssert.Contains(page, "'knt-example:' + example.dataset.example");
        StringAssert.Contains(page, $"postMessage('{AiChatHtml.GuideMessage}')");
    }

    [TestMethod]
    public void GuidePage_IsTheGuideMarkdown_WithoutScripts_AndWithoutRawHtml()
    {
        var html = AiChatHtml.GuidePage(Guide(), "<style>/*md*/</style>");

        StringAssert.Contains(html, "<style>/*md*/</style>");
        StringAssert.Contains(html, "<body class=\"guide\">");
        StringAssert.Contains(html, "<h2 id=\"find-and-read\">Find and read</h2>");
        StringAssert.Contains(html, "<em>Summarize note #123</em>");
        StringAssert.Contains(html, "<blockquote>");
        Assert.IsFalse(html.Contains("<script"));
        Assert.IsFalse(html.Contains("<b>raw</b>"));
    }

    [TestMethod]
    public void ScriptCall_ArgumentIsAnEscapedStringLiteral()
    {
        var argument = "<div>\"quotes\" 'single' \\ \r\n</script></div>";

        var script = AiChatHtml.ScriptCall("append", argument);

        StringAssert.StartsWith(script, "window.kntChat.append(\"");
        StringAssert.EndsWith(script, "\");");
        Assert.IsFalse(script.Contains('\n'));
        Assert.IsFalse(script.Contains("</script>"));
        var literal = script["window.kntChat.append(".Length..^2];
        Assert.AreEqual(argument, JsonSerializer.Deserialize<string>(literal));
    }
}
