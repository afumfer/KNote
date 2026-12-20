using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;
using KNote.Model.Resources;

namespace KNote.Model.Dto;

// An AI assistant conversation as it is persisted (one note per session, see IKntAiSessionService). Shared by
// ClientWin and the Web client, so both resume the sessions the other one saved.

// One question and its answer, with what it cost.
public class AiChatTurnDto
{
    public string Prompt { get; set; } = "";

    public string Answer { get; set; } = "";

    public long? InputTokens { get; set; }

    public long? OutputTokens { get; set; }

    public long TotalTokens { get; set; }

    // Of the output tokens, the ones spent on reasoning, when the provider tells them apart (Ollama does not).
    public long? ReasoningTokens { get; set; }

    // How the model thought the answer, while the conversation is open: never saved, nor sent back to the model or to the
    // server with the turns. The app that receives the answer through the API puts it together from the reasoning events.
    [JsonIgnore]
    public string Reasoning { get; set; }

    // How long it reasoned before writing or using its tools. Not saved.
    public TimeSpan? ReasoningTime { get; set; }

    // What the assistant did or proposed in this turn (the record of the conversation, D13).
    public List<AiActionDto> Actions { get; set; } = new();

    // The files of the message of the user (D12): what is kept of them, their content is in the resources of the session.
    public List<AiChatAttachmentDto> Attachments { get; set; } = new();

    // Sent by the app after a card, not by the user (D3): its prompt is not shown.
    public bool Automatic { get; set; }

    // The tokens were estimated, not reported by the provider.
    public bool TokensEstimated { get; set; }

    // The answer stopped at the output token limit, not because the model had finished.
    public bool Truncated { get; set; }

    public TimeSpan ProcessingTime { get; set; }

    public static string TruncatedNotice => KntTexts.AiChatSession_TheAnswerWasCutItReached;

    // While the model reasons; the title of its reasoning until the answer is complete.
    public static string ThinkingText => KntTexts.AiChatSession_Thinking;
    public static string ReasoningText => KntTexts.AiChatSession_Reasoning;

    // While a tool works: what the user sees.
    public static string ToolActivityText(string toolName) => toolName switch
    {
        AiWebSearchRules.WebSearchName => KntTexts.AiChatSession_SearchingTheInternet,
        AiWebSearchRules.WebFetchName => KntTexts.AiChatSession_ReadingAPageOfTheInternet,
        _ => string.Format(KntTexts.AiChatSession_Using, toolName)
    };

    // The title of the reasoning of an answer: "Thought for 63 s".
    public string ReasoningTitle() =>
        ReasoningTime is TimeSpan time ? string.Format(KntTexts.AiChatSession_ThoughtForS, Math.Max(1, (int)Math.Round(time.TotalSeconds))) : ReasoningText;

    // What the answer cost, in one line: "3 in · 2 out · 5 tokens · 1.2 s".
    public string UsageSummary()
    {
        string tokens;
        if (TokensEstimated)
            tokens = string.Format(KntTexts.AiChatSession_TokensEstimated, TotalTokens);
        else if (InputTokens.HasValue || OutputTokens.HasValue)
            tokens = ReasoningTokens is long reasoning
                ? string.Format(KntTexts.AiChatSession_InOutReasoningTokens, InputTokens ?? 0, OutputTokens ?? 0, reasoning, TotalTokens)
                : string.Format(KntTexts.AiChatSession_InOutTokens, InputTokens ?? 0, OutputTokens ?? 0, TotalTokens);
        else
            tokens = string.Format(KntTexts.AiChatSession_Tokens, TotalTokens);

        return $"{tokens} · {ProcessingTime.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s";
    }
}

// A session as listed in the sessions panel.
public class AiChatSessionInfoDto
{
    // Guid.Empty for a session not saved yet.
    public Guid NoteId { get; set; }

    public int NoteNumber { get; set; }

    public string Topic { get; set; }

    public DateTime CreationDateTime { get; set; }

    public DateTime ModificationDateTime { get; set; }
}

public class AiChatSessionDto : AiChatSessionInfoDto
{
    // EnumAiProvider value and model the session was held with.
    public string Provider { get; set; }

    public string Model { get; set; }

    public List<AiChatTurnDto> Turns { get; set; } = new();
}
