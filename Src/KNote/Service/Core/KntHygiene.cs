using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using Microsoft.Extensions.Logging;
using KNote.Service.Resources;

namespace KNote.Service.Core;

/// <summary>
/// What could be tidied up in a repository (KNote Atlas, stage 6, L10-L12; HygieneRules), calculated each time and without the AI: only of
/// the notes of the people (the ones «Suggested relations» looks at), never what is KNote's; the lost files, of any note but the ones of
/// the system. Nothing is written.
/// </summary>
internal static class KntHygiene
{
    // The «period» of the reading of notes by their ids only (GetSelectionSourcesAsync from == to: no note of a period).
    private static readonly DateTime NoPeriod = new(2000, 1, 1);
    // The notes whose text is in memory at a time.
    private const int Page = 100;
    private const int MaxDepth = 64;

    public static async Task<Result<HygieneReportDto>> GetAsync(IKntService service, DateTime now, int maxItems)
    {
        var result = new Result<HygieneReportDto>();
        var report = new HygieneReportDto();

        var all = await service.Repository.Notes.GetClassificationsAsync();
        var eligible = await KntRelationsMaintainer.EligibleNotesAsync(service, result);
        if (eligible == null || !Valid(all, result))
            return result;
        var resFolders = await service.Repository.Folders.GetAllAsync();
        if (!Valid(resFolders, result))
            return result;
        var paths = Paths(resFolders.Entity);
        var eligibleIds = eligible.Select(n => n.NoteId).ToHashSet();

        // L11: the similar notes kept by «Suggested relations». Dismissed or confirmed, KNote's relation is no longer there.
        report.SuggestionsOn = await Jobs.RelationsMaintenanceJob.IsOnAsync(service);
        var state = await KntRelationsState.ReadAsync(service);
        report.SuggestionsComplete = state.FirstPassDone && state.IndexKey != null;
        var pairs = await PairsAsync(service, eligibleIds, result);
        if (pairs == null)
            return result;
        var ofPairs = await NotesAsync(service, pairs.SelectMany(p => new[] { p.FromId, p.ToId }), paths, result);

        // L11: the short notes nobody touched for months, without anything else.
        var forgottenIds = await service.Repository.Notes.GetForgottenNoteIdsAsync(HygieneRules.ForgottenBefore(now), HygieneRules.MaxStoredCharacters);
        if (!Valid(forgottenIds, result))
            return result;
        var forgotten = await NotesAsync(service, forgottenIds.Entity.Where(eligibleIds.Contains), paths, result);

        // L11: the folders.
        var counts = all.Entity.GroupBy(n => n.FolderId).ToDictionary(g => g.Key, g => g.Count());
        var folders = HygieneRules.AlmostEmptyFolders(resFolders.Entity, counts, await ExcludedFoldersAsync(service, resFolders.Entity));
        var listed = folders.Take(maxItems).ToList();
        // The only note of a folder, also one KNote wrote (a summary, a card), never one of the system.
        var types = await service.Repository.NoteTypes.GetAllAsync();
        if (!Valid(types, result))
            return result;
        var systemTypeIds = types.Entity.Where(t => KntConst.IsSystemNoteType(t.Name)).Select(t => t.NoteTypeId).ToHashSet();
        var onlyNote = all.Entity.Where(n => counts[n.FolderId] == 1 && !(n.NoteTypeId is Guid typeId && systemTypeIds.Contains(typeId)))
            .ToDictionary(n => n.FolderId, n => n.NoteId);
        var ofFolders = await NotesAsync(service, listed.Where(f => onlyNote.ContainsKey(f.FolderId)).Select(f => onlyNote[f.FolderId]), paths, result);
        if (!result.IsValid)
            return result;

        if (!await AddMissingFilesAsync(service, systemTypeIds, maxItems, paths, report, result))
            return result;

        var duplicates = pairs
            .Where(p => ofPairs.ContainsKey(p.FromId) && ofPairs.ContainsKey(p.ToId))
            .Select(p => (Pair: p, Notes: new[] { ofPairs[p.FromId], ofPairs[p.ToId] }.OrderBy(n => n.NoteNumber).ToArray()))
            .Where(p => !p.Notes.Any(n => HygieneRules.IsShort(n.Characters)))
            .OrderByDescending(p => p.Pair.Weight).ThenBy(p => p.Notes[0].NoteNumber).ThenBy(p => p.Notes[1].NoteNumber).ToList();
        report.DuplicatesCount = duplicates.Count;
        report.Duplicates = duplicates.Take(maxItems)
            .Select(p => new HygienePairDto { Note = p.Notes[0], OtherNote = p.Notes[1], Similarity = p.Pair.Weight }).ToList();

        var shortNotes = forgotten.Values.Where(n => HygieneRules.IsShort(n.Characters)).OrderBy(n => n.ModificationDateTime).ThenBy(n => n.NoteNumber).ToList();
        report.ForgottenNotesCount = shortNotes.Count;
        report.ForgottenNotes = shortNotes.Take(maxItems).ToList();

        report.FoldersCount = folders.Count;
        report.Folders = listed.Select(f => new HygieneFolderDto
        {
            FolderId = f.FolderId, FolderNumber = f.FolderNumber, Name = f.Name, Path = paths[f.FolderId], Notes = counts.GetValueOrDefault(f.FolderId),
            Note = onlyNote.TryGetValue(f.FolderId, out var noteId) ? ofFolders.GetValueOrDefault(noteId) : null
        }).ToList();

        result.Entity = report;
        return result;
    }

    private static async Task<List<NotePairDto>> PairsAsync(IKntService service, HashSet<Guid> eligibleIds, ResultBase result)
    {
        var types = await service.Repository.TraceNoteTypes.GetAllAsync();
        if (!Valid(types, result))
            return null;
        if (types.Entity.FirstOrDefault(t => t.Name == KntConst.SimilarTraceNoteType) is not { } similar)
            return new List<NotePairDto>();

        // The first reading gives the relations of the people too, as similar as 1: the second one tells them apart.
        var kNoteTypeIds = types.Entity.Where(t => KntConst.IsKNoteTraceNoteType(t.Name)).Select(t => t.TraceNoteTypeId).ToList();
        var linked = await service.Repository.TraceNotes.GetLinkedPairsAsync(similar.TraceNoteTypeId, SemanticSearchRules.PossibleDuplicateSimilarity, kNoteTypeIds);
        var related = await service.Repository.TraceNotes.GetLinkedPairsAsync(null, 0, kNoteTypeIds);
        if (!Valid(linked, result) || !Valid(related, result))
            return null;
        return HygieneRules.Duplicates(linked.Entity.Where(p => eligibleIds.Contains(p.FromId) && eligibleIds.Contains(p.ToId)), related.Entity);
    }

    // The resources whose file is lost. A resource kept in the database needs no file.
    private static async Task<bool> AddMissingFilesAsync(IKntService service, HashSet<Guid> systemTypeIds, int maxItems,
        IReadOnlyDictionary<Guid, string> paths, HygieneReportDto report, ResultBase result)
    {
        var all = await service.Repository.Notes.GetResourceTextStatesAsync(systemTypeIds.ToList());
        if (!Valid(all, result))
            return false;
        var read = await service.Repository.Notes.GetResourcesWithoutContentAsync(all.Entity.Select(r => r.ResourceId).ToList());
        if (!Valid(read, result))
            return false;
        var byId = read.Entity.ToDictionary(r => r.ResourceId);
        // By note and in its order.
        var inFiles = all.Entity.Select(r => byId.GetValueOrDefault(r.ResourceId)).Where(r => r is { ContentInDB: false }).ToList();
        report.FilesCount = inFiles.Count;

        // Out of the thread of the window: the folder may be in a slow network.
        var missing = await Task.Run(() => MissingFiles(service, inFiles));
        report.FilesChecked = missing != null;
        if (missing == null)
            return true;
        report.MissingFilesCount = missing.Count;
        var listed = missing.Take(maxItems).ToList();
        var notes = await NotesAsync(service, listed.Select(r => r.NoteId), paths, result);
        report.MissingFiles = listed.Select(r => new HygieneFileDto { ResourceId = r.ResourceId, Name = r.NameOut, Note = notes.GetValueOrDefault(r.NoteId) }).ToList();
        return result.IsValid;
    }

    // Null: the resources folder can't be read. Each folder is listed once: asking for the files one by one is slow in a network, and
    // File.Exists says no also without permissions.
    private static List<ResourceDto> MissingFiles(IKntService service, List<ResourceDto> resources)
    {
        if (resources.Count == 0)
            return new List<ResourceDto>();
        var root = service.Repository.RepositoryRef.ResourcesContainerRootPath;
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            return null;

        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var folders = new Dictionary<string, HashSet<string>>(comparer);
        var missing = new List<ResourceDto>();
        try
        {
            foreach (var resource in resources)
            {
                var path = service.Notes.UtilGetResourceFilePath(resource);
                var folder = Path.GetDirectoryName(path) ?? "";
                if (!folders.TryGetValue(folder, out var files))
                    folders[folder] = files = FilesOf(folder, comparer);
                if (!files.Contains(Path.GetFileName(path)))
                    missing.Add(resource);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            service.Logger?.LogWarning(ex, "KNote Atlas: the files of the resources could not be checked in {folder}.", root);
            return null;
        }
        return missing;
    }

    private static HashSet<string> FilesOf(string folder, StringComparer comparer)
    {
        try
        {
            return folder.Length == 0 ? new(comparer) : Directory.EnumerateFiles(folder).Select(Path.GetFileName).ToHashSet(comparer);
        }
        catch (DirectoryNotFoundException)
        {
            return new(comparer);
        }
    }

    // The path of each folder, as IKntFolderService.GetPathAsync writes it.
    private static Dictionary<Guid, string> Paths(List<FolderInfoDto> folders)
    {
        var byId = folders.ToDictionary(f => f.FolderId);
        string Path(FolderInfoDto folder, int depth) =>
            depth < MaxDepth && folder.ParentId is Guid parentId && byId.TryGetValue(parentId, out var parent) ? $@"{Path(parent, depth + 1)}\{folder.Name}" : folder.Name;
        return folders.ToDictionary(f => f.FolderId, f => Path(f, 0));
    }

    // KNote's folders (the system ones with what is inside, the ones of what it writes) and the home one, where the new notes go.
    private static async Task<HashSet<Guid>> ExcludedFoldersAsync(IKntService service, List<FolderInfoDto> folders)
    {
        var excluded = folders.Where(f => KntConst.SystemFolderNames.Contains(f.Name)).SelectMany(f => KntNoteSelection.Subtree(folders, f.FolderId)).ToHashSet();
        excluded.UnionWith(folders.Where(f => f.Name == KntConst.SummaryFolderName || f.Name == KntConst.KnowledgeFolderName).Select(f => f.FolderId));
        var home = await service.Folders.GetHomeAsync();
        if (home.IsValid && home.Entity != null)
            excluded.Add(home.Entity.FolderId);
        return excluded;
    }

    // The data of these notes, with the length of their text as it is read; their texts are not kept.
    private static async Task<Dictionary<Guid, HygieneNoteDto>> NotesAsync(IKntService service, IEnumerable<Guid> noteIds,
        IReadOnlyDictionary<Guid, string> paths, ResultBase result)
    {
        var notes = new Dictionary<Guid, HygieneNoteDto>();
        foreach (var ids in noteIds.Distinct().Chunk(Page))
        {
            var read = await service.Repository.Notes.GetSelectionSourcesAsync(NoPeriod, NoPeriod, ids);
            if (!Valid(read, result))
                return notes;
            foreach (var note in read.Entity)
                notes[note.NoteId] = new HygieneNoteDto
                {
                    NoteId = note.NoteId, NoteNumber = note.NoteNumber, Topic = note.Topic, FolderId = note.FolderId,
                    FolderPath = paths.GetValueOrDefault(note.FolderId),
                    ModificationDateTime = note.ModificationDateTime,
                    Characters = KntNoteSelection.ReadingText(service, note.ContentType, note.Description).Trim().Length
                };
        }
        return notes;
    }

    private static bool Valid<T>(Result<List<T>> read, ResultBase result)
    {
        if (read.IsValid && read.Entity != null)
            return true;
        result.AddErrors(read);
        if (result.IsValid)
            result.AddErrorMessage(ServiceTexts.Hygiene_TheRepositoryCouldNotBeRead);
        return false;
    }
}
