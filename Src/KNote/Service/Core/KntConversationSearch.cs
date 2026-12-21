using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Resources;

namespace KNote.Service.Core;

/// <summary>
/// Finds conversations kept as notes (the AI sessions, the chat room threads) by the words of their messages (ConversationFilterRules): the
/// repository gives the notes that can match, with its filter of always, and what people read of each one decides (the hidden markers of the
/// conversation don't count).
/// </summary>
internal static class KntConversationSearch
{
    public static Result ValidateText(string text)
    {
        var result = new Result();
        if (ConversationFilterRules.IsEmpty(text))
            result.AddErrorMessage(ServiceTexts.ConversationSearch_TheTextToFindIsRequired);
        else if (text.Length > ConversationFilterRules.MaxLength)
            result.AddErrorMessage(string.Format(ServiceTexts.ConversationSearch_TheTextToFindCanT, ConversationFilterRules.MaxLength));
        return result;
    }

    /// <summary>The ids of the notes of a type (and of a user, by their tasks) with all the words, the most recently modified first.</summary>
    public static async Task<List<Guid>> FindAsync(IKntService service, Guid noteTypeId, Guid? taskUserId, string text,
        Func<string, IEnumerable<string>> textsOf, ResultBase result)
    {
        var words = ConversationFilterRules.Words(text);
        var wanted = ConversationFilterRules.RepositoryText(words);

        var filters = wanted == null
            ? new[] { new NotesFilterDto() }
            : new[] { new NotesFilterDto { Description = wanted }, new NotesFilterDto { Topic = wanted } };
        var notes = new Dictionary<Guid, NoteInfoDto>();
        foreach (var filter in filters)
        {
            filter.NoteTypeId = noteTypeId;
            filter.TaskUserId = taskUserId;
            var resNotes = await service.Notes.GetFilterAsync(filter);
            if (!resNotes.IsValid)
            {
                result.AddErrors(resNotes);
                return null;
            }
            foreach (var note in resNotes.Entity)
                notes.TryAdd(note.NoteId, note);
        }

        return notes.Values
            .Where(n => ConversationFilterRules.Matches(words, n.NoteNumber, n.Topic, textsOf(n.Description)))
            .OrderByDescending(n => n.ModificationDateTime)
            .Select(n => n.NoteId)
            .ToList();
    }
}
