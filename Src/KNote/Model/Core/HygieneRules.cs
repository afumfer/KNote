using System;
using System.Collections.Generic;
using System.Linq;
using KNote.Model.Dto;

namespace KNote.Model.Core;

/// <summary>
/// What could be tidied up in a repository (KNote Atlas, stage 6, L10-L12), without the AI: the pairs of notes that may be duplicates, the
/// short notes nobody has touched for months, the folders with nothing or almost nothing, and the attached files that are lost. Nothing is kept: a pair leaves the list
/// when it is dismissed or related (KNote's suggestion goes), and the rest while it is as it is. And what the assistant is told with it.
/// </summary>
public static class HygieneRules
{
    /// <summary>Of each list, at most, for the assistant (the report gives them all); how many there are is always said.</summary>
    public const int MaxItems = 20;
    /// <summary>A note with less text is short: forgotten if it has nothing else, and too little to say that it is a duplicate.</summary>
    public const int ShortNoteCharacters = 200;
    public const int ForgottenMonths = 6;
    /// <summary>What the repository looks at: a text stored longer than this (with its HTML) is not a short note.</summary>
    public const int MaxStoredCharacters = 4000;

    public static bool IsShort(int characters) => characters < ShortNoteCharacters;

    /// <summary>The notes not modified since then are forgotten ones.</summary>
    public static DateTime ForgottenBefore(DateTime now) => now.AddMonths(-ForgottenMonths);

    /// <summary>
    /// The pairs that may be duplicates, the most similar first: the similar ones from the mark of a possible duplicate, each pair once
    /// (with its highest similarity), without the ones a person related.
    /// </summary>
    public static List<NotePairDto> Duplicates(IEnumerable<NotePairDto> similar, IEnumerable<NotePairDto> related)
    {
        var done = (related ?? Enumerable.Empty<NotePairDto>()).Select(Key).ToHashSet();
        return (similar ?? Enumerable.Empty<NotePairDto>())
            .Where(p => p.FromId != p.ToId && SemanticSearchRules.IsPossibleDuplicate((float)p.Weight) && !done.Contains(Key(p)))
            .GroupBy(Key).Select(g => new NotePairDto { FromId = g.Key.Item1, ToId = g.Key.Item2, Weight = g.Max(p => p.Weight) })
            .OrderByDescending(p => p.Weight).ThenBy(p => p.FromId).ThenBy(p => p.ToId)
            .ToList();
    }

    /// <summary>The folders with no note or only one and without subfolders, the empty ones first; never the ones of excluded (KNote's, the home one).</summary>
    public static List<FolderInfoDto> AlmostEmptyFolders(IReadOnlyCollection<FolderInfoDto> folders, IReadOnlyDictionary<Guid, int> notes, ISet<Guid> excluded)
    {
        var parents = folders.Where(f => f.ParentId != null).Select(f => f.ParentId.Value).ToHashSet();
        return folders.Where(f => !excluded.Contains(f.FolderId) && !parents.Contains(f.FolderId) && notes.GetValueOrDefault(f.FolderId) <= 1)
            .OrderBy(f => notes.GetValueOrDefault(f.FolderId)).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(f => f.FolderNumber)
            .ToList();
    }

    private static (Guid, Guid) Key(NotePairDto pair) =>
        pair.FromId.CompareTo(pair.ToId) < 0 ? (pair.FromId, pair.ToId) : (pair.ToId, pair.FromId);

    // What the assistant receives.

    public const string NothingToTidy = "There is nothing to tidy up: no possible duplicates, no short forgotten notes, no empty folders and no lost files found.";

    public static string DuplicatesTitle(int count, int shown) => $"Possible duplicates: {Count(count, "pair", "pairs")} of notes that say almost the same{Shown(count, shown)}. " +
        "They may also be two versions or a translation, so say «possible»:";

    public static string ForgottenTitle(int count, int shown) => $"Short forgotten notes: {Count(count, "note", "notes")} with less than {ShortNoteCharacters} characters, " +
        $"without files, tasks or alarms, not modified for {ForgottenMonths} months{Shown(count, shown)}:";

    public static string FoldersTitle(int count, int shown) => $"Folders without subfolders that are empty or have only one note: {count}{Shown(count, shown)}:";

    public static string MissingFilesTitle(int count, int shown) => $"Attached files that are lost: {Count(count, "file", "files")} that their note still lists, but that " +
        $"are not in the resources folder{Shown(count, shown)}:";

    /// <summary>What can be wrong with the resources folder itself, or null. Also in the report.</summary>
    public static string FilesWarning(bool isChecked, int missing, int files) =>
        !isChecked ? "The attached files could not be checked: the resources folder of the repository can't be read from here."
        : missing > 1 && missing == files ? "Not one of the attached files was found: the resources folder set for this repository here is probably not the right one."
        : null;

    public const string Guidance = "Tell the user all of this, in these groups (only the group asked about, if it was only one), citing every note by its number; " +
        "say how many there are if not all are listed. You can offer to move a note or to change its tags, and nothing else: you CANNOT delete or merge notes or " +
        "folders, the user does it by hand, so do not offer it. A lost file comes back by copying it " +
        "to the resources folder from a backup; if there is none, the user attaches it again or deletes it from its note. If there are possible duplicates, end by saying that a pair that is not one leaves this list with " +
        "«Dismiss», in the tab «Trace notes» of either note.";

    /// <summary>Why duplicates may be missing, or null. Also in the report.</summary>
    public static string SuggestionsWarning(bool on, bool complete) =>
        !on ? "The job «Suggested relations», that finds the duplicates, is off: there may be more, or these may be out of date. An Admin turns it on in «Background jobs»."
        : !complete ? "The job «Suggested relations» has not compared all the notes yet (it needs the semantic index): there may be more duplicates."
        : null;

    private static string Count(int count, string one, string many) => $"{count} {(count == 1 ? one : many)}";

    private static string Shown(int count, int shown) => count > shown ? $" (the first {shown} are listed)" : "";
}
