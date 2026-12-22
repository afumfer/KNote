using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using KNote.Model;
using KNote.Model.Dto;
using Markdig;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Core;

// HTML of the chat view of the AI assistant (KNoteAIAssistantForm in Navigation mode): the page with the
// conversation so far, loaded once, and the fragments its script (window.kntChat) adds or replaces while a
// new turn arrives (see Views/AiChatWebRenderer). Pure functions: no WebView2 here.
public static class AiChatHtml
{
    private const string StyleResourceName = "KNote.ClientWin.Resources.KNoteAIChat.css";

    // Raw HTML in an answer is shown as text: it is written by the model, and the page runs a script.
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .DisableHtml()
        .Build();

    private static string _style;

    // append(html): adds turns at the end and scrolls to them. replaceLast(html): replaces the last message
    // (the answer arriving), following it down only if the user had not scrolled up to read.
    // showModelInfo(visible): shows or hides the usage line of the answers. Links other than web, mail, citations of
    // notes and in-page ones do nothing; the host opens web and mail links outside the view and takes the citations
    // (NoteCitations). The host's shortcuts
    // (window.kntChatShortcuts, written as ShortcutText does) are posted to it: while the page has the focus,
    // the keys reach the browser, not the window's menu. The welcome of an empty conversation (Welcome) posts the example chosen
    // and the request of the whole guide, and goes away with the first turn.
    private const string Script = """
        window.kntChat = (() => {
          const chat = document.getElementById('chat');
          const root = document.documentElement;
          const atBottom = () => window.innerHeight + window.scrollY >= root.scrollHeight - 48;
          const toBottom = () => window.scrollTo(0, root.scrollHeight);
          const shortcutOf = e => {
            const c = e.code;
            const key = c.startsWith('Key') ? c.slice(3) : c.startsWith('Digit') ? 'D' + c.slice(5) : c === 'NumpadEnter' ? 'Enter' : c;
            return (e.ctrlKey ? 'Ctrl+' : '') + (e.shiftKey ? 'Shift+' : '') + (e.altKey ? 'Alt+' : '') + key;
          };
          // An image takes its height once it is loaded, after the page has gone to its end, and then the answer would not be
          // followed. They only load with their message or with the page, so this does not move what the user is reading.
          document.addEventListener('load', e => {
            if (e.target.classList?.contains('attachment-image'))
              toBottom();
          }, true);
          document.addEventListener('keydown', e => {
            const shortcut = shortcutOf(e);
            if (!window.chrome?.webview || !(window.kntChatShortcuts || []).includes(shortcut))
              return;
            e.preventDefault();
            window.chrome.webview.postMessage(shortcut);
          });
          const leaveWelcome = () => document.getElementById('welcome')?.remove();
          document.addEventListener('click', e => {
            const example = e.target.closest('[data-example]');
            if (example && window.chrome?.webview) {
              window.chrome.webview.postMessage('knt-example:' + example.dataset.example);
              return;
            }
            if (e.target.closest('[data-guide]') && window.chrome?.webview) {
              window.chrome.webview.postMessage('knt-guide');
              return;
            }
            const answer = e.target.closest('[data-answer]');
            if (answer && window.chrome?.webview) {
              const card = answer.closest('.actions-card');
              const accepted = answer.dataset.answer === 'accept'
                ? [...card.querySelectorAll('input[data-action]:checked')].map(i => i.dataset.action) : [];
              const dontAsk = answer.dataset.answer === 'accept' && card.querySelector('input.dont-ask')?.checked === true;
              card.querySelectorAll('input, button').forEach(c => c.disabled = true);
              window.chrome.webview.postMessage('knt-actions:' + JSON.stringify({ accepted, dontAsk }));
              return;
            }
            const a = e.target.closest('a[href]');
            if (a && !a.getAttribute('href').startsWith('#') && !/^(https?|mailto|knt-note):$/.test(a.protocol))
              e.preventDefault();
          });
          // A conversation opens at its last turn; the welcome of an empty one, from its start.
          if (!document.getElementById('welcome'))
            toBottom();
          return {
            append(html) {
              leaveWelcome();
              chat.insertAdjacentHTML('beforeend', html);
              toBottom();
            },
            replaceLast(html) {
              const follow = atBottom();
              const reasoningOf = () => chat.lastElementChild?.querySelector('details.reasoning');
              // The reasoning stays as the user left it: open, following what arrives if it was at its end.
              const before = reasoningOf();
              const text = before?.open ? before.querySelector('.reasoning-text') : null;
              const top = text?.scrollTop;
              const atEnd = text && text.scrollTop + text.clientHeight >= text.scrollHeight - 8;
              if (chat.lastElementChild)
                chat.lastElementChild.outerHTML = html;
              else {
                leaveWelcome();
                chat.insertAdjacentHTML('beforeend', html);
              }
              const after = reasoningOf();
              if (text && after) {
                after.open = true;
                const newText = after.querySelector('.reasoning-text');
                newText.scrollTop = atEnd ? newText.scrollHeight : top;
              }
              if (follow)
                toBottom();
            },
            showModelInfo(visible) {
              document.body.classList.toggle('hide-model-info', !visible);
            }
          };
        })();
        """;

    private const string TypingIndicator = "<div class=\"typing\"><span></span><span></span><span></span></div>";

    // providerAlias: the provider of the answers (one per conversation: switching it starts a new one).
    // markdownStyle: the <style> element of the app's Markdown viewer (Store.KNoteWebViewStyle), for the
    // answers' text; the chat layout goes on top of it. showModelInfo: the usage line of each answer.
    // hostShortcuts: the keys the page passes on to the host (see ShortcutText).
    // previewOf: an image of a message as a data: url, or null (see UserMessage).
    // guide: what the assistant can do in this conversation, shown as its welcome while it has no turns (see Welcome).
    public static string Page(IEnumerable<AiChatTurnDto> turns, string providerAlias, string markdownStyle, bool showModelInfo = true,
        IEnumerable<string> hostShortcuts = null, Func<Guid, string> previewOf = null, string citationMark = NoteCitationLinker.DefaultMark,
        AiAssistantGuideDto guide = null)
    {
        turns = turns.ToList();
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\">");
        html.Append(markdownStyle);
        html.Append("<style>").Append(Style).Append("</style></head>");
        html.Append(showModelInfo ? "<body>" : "<body class=\"hide-model-info\">");
        if (guide != null && !turns.Any())
            html.Append(Welcome(guide));
        html.Append("<main id=\"chat\">");
        foreach (var turn in turns)
            html.Append(turn.Automatic ? "" : UserMessage(turn.Prompt, turn.Attachments, previewOf)).Append(AssistantMessage(turn, providerAlias, citationMark));
        html.Append("</main><script>");
        html.Append("window.kntChatShortcuts = ").Append(JsonSerializer.Serialize(hostShortcuts ?? Array.Empty<string>())).Append(';');
        html.Append(Script).Append("</script></body></html>");
        return html.ToString();
    }

    // A shortcut as the page's script names the keys pressed: "Ctrl+K", "Ctrl+Enter", "Ctrl+Shift+F5".
    public static string ShortcutText(Keys keys)
    {
        var key = keys & Keys.KeyCode;
        // Keys.Enter and Keys.Return are the same value: its name is not reliable.
        var text = key == Keys.Return ? "Enter" : key.ToString();
        if (keys.HasFlag(Keys.Alt))
            text = "Alt+" + text;
        if (keys.HasFlag(Keys.Shift))
            text = WinTexts.AiChatHtml_Shift + text;
        if (keys.HasFlag(Keys.Control))
            text = "Ctrl+" + text;
        return text;
    }

    // The question as typed: plain text, line breaks kept by the style sheet. Its images come as data: urls, never by the url of
    // the resource: it may be in another installation, and those are open to anybody who has them. Without one, its name.
    public static string UserMessage(string prompt, IEnumerable<AiChatAttachmentDto> attachments = null, Func<Guid, string> previewOf = null)
    {
        var files = new StringBuilder();
        foreach (var attachment in attachments ?? Enumerable.Empty<AiChatAttachmentDto>())
        {
            var name = WebUtility.HtmlEncode(attachment.FileName);
            var preview = previewOf?.Invoke(attachment.ResourceId);
            files.Append(preview != null
                ? $"<img class=\"attachment-image\" src=\"{WebUtility.HtmlEncode(preview)}\" alt=\"{name}\">"
                : $"<span class=\"attachment-file\">{name}</span>");
        }

        var attached = files.Length > 0 ? $"<div class=\"attachments\">{files}</div>" : "";
        return $"<div class=\"msg user\"><div class=\"bubble\">{WebUtility.HtmlEncode(prompt?.Trim() ?? "")}{attached}</div></div>";
    }

    // The usage line is model info (hidden by the page's hide-model-info class); the notice of a cut answer
    // is shown always.
    public static string AssistantMessage(AiChatTurnDto turn, string providerAlias, string citationMark = NoteCitationLinker.DefaultMark)
        => Assistant("", providerAlias, Reasoning(turn.ReasoningTitle(), turn.Reasoning) + MarkdownToHtml(turn.Answer, citationMark) + Actions(turn, citationMark), turn.UsageSummary(),
            turn.Truncated ? AiChatTurnDto.TruncatedNotice : null);

    // An answer still arriving: what has arrived of its reasoning, the text received so far (or the typing indicator until
    // the first of it) and what the model is doing, if anything to say.
    public static string PendingAnswer(string providerAlias, string answerSoFar, string activity = null, string reasoningSoFar = null,
        string citationMark = NoteCitationLinker.DefaultMark)
    {
        var content = Reasoning(AiChatTurnDto.ReasoningText, reasoningSoFar)
            + (string.IsNullOrWhiteSpace(answerSoFar) ? TypingIndicator : MarkdownToHtml(answerSoFar, citationMark));
        if (!string.IsNullOrEmpty(activity))
            content += $"<div class=\"activity\">{WebUtility.HtmlEncode(activity)}</div>";
        return Assistant("pending", providerAlias, content, "");
    }

    // What the assistant did, and the card of what it proposes. Its text comes from the model: Markdown without HTML.
    private static string Actions(AiChatTurnDto turn, string citationMark)
    {
        var html = new StringBuilder();
        foreach (var action in turn.Actions.Where(a => a.Status != EnumAiActionStatus.Proposed))
            html.Append($"<div class=\"action-line\">{MarkdownToHtml(AiActionRules.Line(action), citationMark)}</div>");

        var proposed = turn.Actions.Where(a => a.Status == EnumAiActionStatus.Proposed).ToList();
        if (proposed.Count == 0)
            return html.ToString();

        html.Append("<div class=\"actions-card\"><div class=\"card-title\">").Append(WebUtility.HtmlEncode(WinTexts.AIAssistant_TheAssistantWantsToDoThis)).Append("</div>");
        foreach (var action in proposed)
            html.Append($"<div class=\"action\"><input type=\"checkbox\" checked data-action=\"{action.ActionId}\"><div>{MarkdownToHtml(AiActionRules.CardText(action), citationMark)}</div></div>");
        if (AiActionRules.CanDontAskAgain(proposed))
            html.Append($"<label class=\"action\"><input type=\"checkbox\" class=\"dont-ask\"><span>{AiActionRules.DontAskAgainText(proposed)}</span></label>");
        html.Append("<div class=\"card-buttons\"><button data-answer=\"reject\">").Append(WebUtility.HtmlEncode(WinTexts.AIAssistant_Reject))
            .Append("</button><button data-answer=\"accept\" class=\"primary\">").Append(WebUtility.HtmlEncode(WinTexts.AIAssistant_Accept)).Append("</button></div></div>");
        return html.ToString();
    }

    // What the page posts when a card is answered.
    public sealed class ActionsAnswer
    {
        public List<Guid> Accepted { get; set; } = new();
        public bool DontAsk { get; set; }
    }

    private const string ActionsMessagePrefix = "knt-actions:";

    public static bool TryReadActionsAnswer(string message, out ActionsAnswer answer)
    {
        answer = null;
        if (message == null || !message.StartsWith(ActionsMessagePrefix, StringComparison.Ordinal))
            return false;
        try
        {
            answer = JsonSerializer.Deserialize<ActionsAnswer>(message.Substring(ActionsMessagePrefix.Length), new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return answer != null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    // The welcome of a conversation without turns: what the assistant can do, by groups, with examples to try (each one puts its
    // text in the prompt box, see TryReadExample) and a link to the whole guide (GuideMessage). Only the groups available now.
    public static string Welcome(AiAssistantGuideDto guide)
    {
        var html = new StringBuilder("<section id=\"welcome\">");
        html.Append("<p class=\"welcome-about\">").Append(WebUtility.HtmlEncode(guide.About)).Append("</p>");
        html.Append("<p class=\"welcome-intro\">").Append(WebUtility.HtmlEncode(guide.Intro)).Append("</p><div class=\"welcome-groups\">");
        foreach (var group in guide.Groups.Where(g => g.Available && g.Examples.Count > 0))
        {
            html.Append("<div class=\"welcome-group\"><div class=\"welcome-title\">").Append(WebUtility.HtmlEncode(group.Title)).Append("</div>");
            foreach (var example in group.Examples)
            {
                var text = WebUtility.HtmlEncode(example);
                html.Append($"<button type=\"button\" class=\"example\" data-example=\"{text}\">{text}</button>");
            }
            html.Append("</div>");
        }
        html.Append("</div><p class=\"welcome-footer\">").Append(WebUtility.HtmlEncode(guide.Footer)).Append("</p>");
        html.Append("<p class=\"welcome-footer\"><button type=\"button\" class=\"link\" data-guide>").Append(WebUtility.HtmlEncode(guide.MoreLink))
            .Append("</button></p></section>");
        return html.ToString();
    }

    private const string ExampleMessagePrefix = "knt-example:";

    // What the page posts when the link of the welcome to the whole guide is clicked.
    public const string GuideMessage = "knt-guide";

    // An example of the welcome chosen: its text, for the prompt box.
    public static bool TryReadExample(string message, out string example)
    {
        example = null;
        if (message == null || !message.StartsWith(ExampleMessagePrefix, StringComparison.Ordinal))
            return false;
        example = message.Substring(ExampleMessagePrefix.Length);
        return example.Length > 0;
    }

    // The whole guide (the window «What can the assistant do?»): its Markdown, with the chat's style sheet, read only and without
    // scripts. Its texts are KNote's, not the model's.
    public static string GuidePage(AiAssistantGuideDto guide, string markdownStyle)
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\">");
        html.Append(markdownStyle);
        html.Append("<style>").Append(Style).Append("</style></head><body class=\"guide\">");
        html.Append(Markdown.ToHtml(guide.Markdown ?? "", Pipeline));
        html.Append("</body></html>");
        return html.ToString();
    }

    // Folded above the answer, as plain text: it is written by the model and it can be long.
    private static string Reasoning(string title, string reasoning) => string.IsNullOrEmpty(reasoning) ? "" :
        $"<details class=\"reasoning\"><summary>{WebUtility.HtmlEncode(title)}</summary><div class=\"reasoning-text\">{WebUtility.HtmlEncode(reasoning)}</div></details>";

    // An answer cut by an error: whatever arrived of it, marked as not part of the conversation.
    public static string FailedAnswer(string providerAlias, string answerSoFar, string citationMark = NoteCitationLinker.DefaultMark)
        => Assistant("failed", providerAlias, MarkdownToHtml(answerSoFar, citationMark), WinTexts.AiChatHtml_TheRequestFailedThisAnswerIs);

    // An answer stopped by the user (Stop): the same, with its reason.
    public static string StoppedAnswer(string providerAlias, string answerSoFar, string citationMark = NoteCitationLinker.DefaultMark)
        => Assistant("failed", providerAlias, MarkdownToHtml(answerSoFar, citationMark), StoppedText);

    public static string StoppedText => WinTexts.AiChatHtml_StoppedThisAnswerIsNotPart;

    public static string MarkdownToHtml(string markdown, string citationMark = NoteCitationLinker.DefaultMark)
        => string.IsNullOrEmpty(markdown) ? "" : NoteCitationLinker.LinkForDesktop(Markdown.ToHtml(markdown, Pipeline), citationMark);

    // A call to one of window.kntChat's functions with a text argument: serialized as JSON, which is a
    // JavaScript string literal with everything that could break out of it escaped.
    public static string ScriptCall(string function, string argument)
        => $"window.kntChat.{function}({JsonSerializer.Serialize(argument ?? "")});";

    private static string Assistant(string state, string providerAlias, string contentHtml, string footer, string notice = null)
    {
        var author = string.IsNullOrEmpty(providerAlias) ? WinTexts.AiChatHtml_Assistant : string.Format(WinTexts.AiChatHtml_Assistant2, WebUtility.HtmlEncode(providerAlias));
        var noticeHtml = string.IsNullOrEmpty(notice) ? "" : $"<div class=\"notice\">{WebUtility.HtmlEncode(notice)}</div>";
        var meta = string.IsNullOrEmpty(footer) ? "" : $"<div class=\"meta\">{WebUtility.HtmlEncode(footer)}</div>";
        var classes = string.IsNullOrEmpty(state) ? "msg assistant" : $"msg assistant {state}";
        return $"<div class=\"{classes}\"><div class=\"author\">{author}</div><div class=\"content\">{contentHtml}</div>{noticeHtml}{meta}</div>";
    }

    private static string Style
    {
        get
        {
            if (_style == null)
            {
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(StyleResourceName)
                    ?? throw new InvalidOperationException($"Embedded resource {StyleResourceName} not found.");
                using var reader = new StreamReader(stream);
                _style = reader.ReadToEnd();
            }
            return _style;
        }
    }
}
