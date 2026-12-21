using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// The filter of the lists of conversations, common to both apps: the sessions of the AI assistant and the threads of the chat room. Every
/// word of the filter has to be in the conversation, in any order, whatever its case and accents: in its topic (in memory, while the user
/// writes) or, if the user asks for it, also in its messages (IKntAiSessionService.FindAsync, IKntChatRoomService.FindThreadsAsync).
/// «#123» is the conversation with that number, or one that cites it.
/// </summary>
public static class ConversationFilterRules
{
    public const int MaxLength = 200;

    #region Texts of the lists

    public static string FilterLabel => KntTexts.ConversationFilter_Filter;

    public static string InMessages => KntTexts.ConversationFilter_AlsoInTheMessages;

    public static string FilterHelp => KntTexts.ConversationFilter_TheConversationsWithAllTheseWords;

    public static string InMessagesHelp => KntTexts.ConversationFilter_LooksForTheWordsAlsoIn;

    public static string ClearHelp => KntTexts.ConversationFilter_ClearTheFilterEsc;

    public static string NothingFound => KntTexts.ConversationFilter_NoConversationMatchesTheFilter;

    public static string Searching => KntTexts.ConversationFilter_Searching;

    /// <summary>The reason given by a search in the messages that could not be done.</summary>
    public static string MessagesNotSearched(string error) => string.Format(KntTexts.ConversationFilter_OnlyTheTitlesAreFiltered, error);

    /// <summary>The title of a list: «Sessions (120)», «Sessions (3 of 120)» with a filter, «Sessions» without any.</summary>
    public static string Title(string name, int shown, int total, string filter) =>
        total == 0 ? name : $"{name} ({Count(shown, total, filter)})";

    /// <summary>How many of a list are shown: «120», «3 of 120» with a filter.</summary>
    public static string Count(int shown, int total, string filter) => IsEmpty(filter) ? $"{total}" : string.Format(KntTexts.ConversationFilter_Of, shown, total);

    #endregion

    #region The filter

    public static bool IsEmpty(string filter) => string.IsNullOrWhiteSpace(filter);

    /// <summary>The words of the filter, in lower case and without accents.</summary>
    public static IReadOnlyList<string> Words(string filter) =>
        GlossaryTable.Normalize(filter).Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();

    /// <summary>
    /// The conversations of a list that meet the filter, in their order: the ones with all its words in the topic, and the ones found in
    /// the messages (null: they were not searched). All of them without a filter.
    /// </summary>
    public static List<AiChatSessionInfoDto> Apply(IEnumerable<AiChatSessionInfoDto> sessions, string filter, ICollection<Guid> found = null) =>
        Apply(sessions, filter, found, s => (s.NoteId, s.NoteNumber, s.Topic));

    public static List<ChatRoomThreadInfoDto> Apply(IEnumerable<ChatRoomThreadInfoDto> threads, string filter, ICollection<Guid> found = null) =>
        Apply(threads, filter, found, t => (t.ThreadId, t.NoteNumber, t.Topic));

    /// <summary>Whether every word (see Words) is in the conversation: its number, its topic or any of its texts.</summary>
    public static bool Matches(IReadOnlyList<string> words, int noteNumber, string topic, IEnumerable<string> texts = null)
    {
        var missing = words.Where(w => NumberOf(w) != noteNumber || noteNumber == 0).ToList();
        foreach (var text in new[] { topic }.Concat(texts ?? Enumerable.Empty<string>()))
        {
            if (missing.Count == 0)
                break;
            if (string.IsNullOrEmpty(text))
                continue;
            var normalized = GlossaryTable.Normalize(text);
            missing.RemoveAll(w => Has(normalized, w));
        }
        return missing.Count == 0;
    }

    #endregion

    #region The messages

    /// <summary>
    /// What the repository looks for first, to read only the conversations that can match: the longest run of letters and digits of the
    /// words (of a «#123» only if there is nothing else). Only letters and digits, so it means the same with both ORMs and engines (no
    /// wildcards of LIKE). Null: nothing to look for, every conversation has to be read.
    /// </summary>
    public static string RepositoryText(IReadOnlyList<string> words)
    {
        static string Longest(IEnumerable<string> texts) =>
            texts.SelectMany(t => Regex.Matches(t, @"[\p{L}\p{Nd}]+").Select(m => m.Value)).OrderByDescending(t => t.Length).FirstOrDefault();

        return Longest(words.Where(w => NumberOf(w) == null)) ?? Longest(words);
    }

    /// <summary>
    /// What is read of a session: the questions (not the ones the app sends after a card, that are not shown), the answers, what the
    /// assistant did and the names of the files. Not the hidden markers of its note, with the tokens and the times.
    /// </summary>
    public static IEnumerable<string> TextsOf(IEnumerable<AiChatTurnDto> turns)
    {
        foreach (var turn in turns)
        {
            if (!turn.Automatic)
                yield return turn.Prompt;
            yield return turn.Answer;
            foreach (var action in turn.Actions)
                yield return AiActionRules.Line(action);
            foreach (var attachment in turn.Attachments)
                yield return attachment.FileName;
        }
    }

    /// <summary>What is read of a thread: who writes and the messages, of the images only their text (their address is not seen).</summary>
    public static IEnumerable<string> TextsOf(IEnumerable<ChatRoomMessageDto> messages)
    {
        foreach (var message in messages)
        {
            yield return message.UserName;
            yield return ImageMarkdown.Replace(message.Text ?? "", "$1");
        }
    }

    #endregion

    #region Private

    private static readonly Regex ImageMarkdown = new(@"!\[([^\]]*)\]\([^)]*\)", RegexOptions.CultureInvariant);

    private static List<T> Apply<T>(IEnumerable<T> list, string filter, ICollection<Guid> found, Func<T, (Guid Id, int Number, string Topic)> data)
    {
        var words = Words(filter);
        return words.Count == 0
            ? list.ToList()
            : list.Where(item =>
            {
                var (id, number, topic) = data(item);
                return found?.Contains(id) == true || Matches(words, number, topic);
            }).ToList();
    }

    // The number of «#123»; null for any other word.
    private static int? NumberOf(string word) =>
        word.Length > 1 && word[0] == '#' && word.Skip(1).All(char.IsAsciiDigit) && int.TryParse(word.AsSpan(1), out var number) ? number : null;

    // A number has to be whole: «#12» is not in «#123».
    private static bool Has(string normalizedText, string word) =>
        NumberOf(word) == null
            ? normalizedText.Contains(word, StringComparison.Ordinal)
            : Regex.IsMatch(normalizedText, Regex.Escape(word) + "(?![0-9])", RegexOptions.CultureInvariant);

    #endregion
}
