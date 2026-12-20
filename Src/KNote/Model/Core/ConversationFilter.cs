using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model.Dto;

namespace KNote.Model;

/// <summary>
/// The filter of one list of conversations as its user has it now, the same in both apps (see ConversationFilterRules): the topics are
/// filtered at once, and the messages, if the user asks for them, are searched when the user stops writing. Only the last search counts: the
/// answer of an older one is ignored. Used from the thread of the interface.
/// </summary>
public sealed class ConversationFilter
{
    private readonly Func<string, Task<Result<List<Guid>>>> _find;
    private ICollection<Guid> _found;
    private int _lastSearch;

    /// <param name="find">Searches in the messages: the ids of the conversations with all the words of a filter.</param>
    public ConversationFilter(Func<string, Task<Result<List<Guid>>>> find)
    {
        _find = find;
    }

    /// <summary>How long the user stops writing before the messages are searched.</summary>
    public TimeSpan Pause { get; set; } = TimeSpan.FromMilliseconds(500);

    public string Text { get; private set; } = "";

    /// <summary>Whether the messages are searched too.</summary>
    public bool InMessages { get; private set; }

    /// <summary>The messages are being searched: the list only has the ones found so far.</summary>
    public bool Searching { get; private set; }

    /// <summary>Why the messages could not be searched; null if they could.</summary>
    public string Notice { get; private set; }

    /// <summary>The list, or what is said about it, has to be shown again.</summary>
    public event Action Changed;

    /// <summary>What the user has written and chosen. Completed when the messages have been searched.</summary>
    public Task SetAsync(string text, bool inMessages)
    {
        text ??= "";
        if (text == Text && inMessages == InMessages)
            return Task.CompletedTask;

        var sameWords = inMessages == InMessages && ConversationFilterRules.Words(text).SequenceEqual(ConversationFilterRules.Words(Text));
        Text = text;
        InMessages = inMessages;
        if (sameWords)
        {
            Changed?.Invoke();
            return Task.CompletedTask;
        }

        _found = null;
        return SearchAsync();
    }

    /// <summary>No text: every conversation is shown.</summary>
    public void Clear() => _ = SetAsync("", InMessages);

    /// <summary>The conversations may have changed: their messages are searched again, if they were.</summary>
    public Task RefreshAsync() => SearchesMessages ? SearchAsync() : Task.CompletedTask;

    public List<AiChatSessionInfoDto> Apply(IEnumerable<AiChatSessionInfoDto> sessions) => ConversationFilterRules.Apply(sessions, Text, _found);

    public List<ChatRoomThreadInfoDto> Apply(IEnumerable<ChatRoomThreadInfoDto> threads) => ConversationFilterRules.Apply(threads, Text, _found);

    private bool SearchesMessages => InMessages && !ConversationFilterRules.IsEmpty(Text);

    private async Task SearchAsync()
    {
        var search = ++_lastSearch;
        Searching = SearchesMessages;
        // The notice stays until the next answer: it would come and go while the user writes.
        if (!Searching)
            Notice = null;
        Changed?.Invoke();
        if (!Searching)
            return;

        await Task.Delay(Pause);
        if (search != _lastSearch)
            return;

        List<Guid> found = null;
        string error = null;
        try
        {
            var result = await _find(Text);
            if (result.IsValid)
                found = result.Entity ?? new List<Guid>();
            else
                error = result.ErrorMessage;
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        if (search != _lastSearch)
            return;

        Searching = false;
        // What an earlier search of the same words found is still good.
        if (found != null)
            _found = found.ToHashSet();
        Notice = error == null ? null : ConversationFilterRules.MessagesNotSearched(error);
        Changed?.Invoke();
    }
}
