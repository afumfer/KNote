using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Jobs;

namespace KNote.Service.Core;

/// <summary>
/// The graph of a note (KNote Atlas, stage 3b, B15, CU-23): its relations read here and chosen by RelationGraphRules.Select. The relations of
/// the people and @DerivedFrom, as the readings of always (without the suggestions); the suggestions of the note, the ones of its group
/// «Suggested by KNote» (KntSuggestedRelations.GetAsync: calculated at the moment with the job off or the note pending); the ones of its
/// neighbours (second level), only the ones the job keeps (with it on): calculating the similar notes of up to 40 notes would be too slow.
/// Never a note of the system (its type or its folder), neither in the centre nor around it.
/// </summary>
internal static class KntRelationGraph
{
    public const string DerivedFromLabel = "Derived from";

    public static async Task<Result<RelationGraphDto>> GetAsync(IKntService service, RelationGraphRequest request, CancellationToken cancellationToken)
    {
        var levels = RelationGraphRules.Levels(request.Levels);
        var result = new Result<RelationGraphDto>
        {
            Entity = new RelationGraphDto { NoteId = request.NoteId, Levels = levels, Suggested = request.Suggested }
        };
        var graph = result.Entity;

        var note = (await service.Repository.Notes.GetAsync(request.NoteId)).Entity;
        var systemNotes = await SystemNoteIdsAsync(service, result);
        if (systemNotes == null)
            return result;
        if (note == null || systemNotes.Contains(request.NoteId))
        {
            result.AddErrorMessage("The note does not exist, or it is a note of KNote's system.");
            return result;
        }

        var types = (await service.Repository.TraceNoteTypes.GetAllAsync()).Entity ?? new();
        var typeNames = types.ToDictionary(t => t.TraceNoteTypeId, t => t.Name);
        var excluded = types.Where(t => KntConst.IsSuggestionTraceNoteType(t.Name)).Select(t => t.TraceNoteTypeId).ToList();
        var suggestedTypeIds = types.Where(t => t.Name == KntConst.MentionsTraceNoteType || t.Name == KntConst.SimilarTraceNoteType)
            .Select(t => t.TraceNoteTypeId).ToList();
        var jobOn = request.Suggested && levels > 1 && await RelationsMaintenanceJob.IsOnAsync(service);

        var links = await RelationsOfAsync(service, request.NoteId, typeNames, excluded, systemNotes, result);
        if (links == null)
            return result;
        if (request.Suggested)
        {
            var group = await KntSuggestedRelations.GetAsync(service, request.NoteId, cancellationToken);
            if (group.IsValid)
                links.AddRange(SuggestedLinks(request.NoteId, group.Entity?.Relations, systemNotes));
            else
                graph.SuggestedNotice = group.ErrorMessage;
        }

        Dictionary<Guid, IReadOnlyList<RelationGraphRules.Link>> neighbourLinks = null;
        if (levels > 1)
        {
            neighbourLinks = new();
            foreach (var neighbour in RelationGraphRules.FirstLevel(request.NoteId, links))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var ofNeighbour = await RelationsOfAsync(service, neighbour, typeNames, excluded, systemNotes, result);
                if (ofNeighbour == null)
                    return result;
                if (jobOn)
                {
                    var kept = await service.Repository.TraceNotes.GetSuggestedAsync(neighbour, suggestedTypeIds);
                    if (!kept.IsValid)
                    {
                        result.AddListErrorMessage(kept.ListErrorMessage);
                        return result;
                    }
                    ofNeighbour.AddRange(SuggestedLinks(neighbour, RelationSuggestionRules.Lines(neighbour, kept.Entity ?? new()), systemNotes));
                }
                neighbourLinks[neighbour] = ofNeighbour;
            }
        }

        var selection = RelationGraphRules.Select(request.NoteId, links, neighbourLinks);
        var keys = new Dictionary<Guid, string>();
        foreach (var chosen in selection.Notes)
        {
            var other = chosen.NoteId == request.NoteId ? note : (await service.Repository.Notes.GetAsync(chosen.NoteId)).Entity;
            if (other == null)
                continue;  // deleted meanwhile
            var key = $"n{keys.Count}";
            keys[chosen.NoteId] = key;
            graph.Nodes.Add(new RelationGraphNodeDto
            {
                Key = key, NoteId = other.NoteId, NoteNumber = other.NoteNumber, Topic = other.Topic, Level = chosen.Level, More = chosen.More
            });
        }
        foreach (var link in selection.Links)
        {
            if (!keys.TryGetValue(link.FromId, out var fromKey) || !keys.TryGetValue(link.ToId, out var toKey))
                continue;
            graph.Edges.Add(new RelationGraphEdgeDto
            {
                FromKey = fromKey, ToKey = toKey, Kind = link.Kind, Arrow = link.Arrow, Label = link.Label
            });
        }
        return result;
    }

    // The relations of the people and @DerivedFrom of a note, both ways, without the ones with notes of the system.
    private static async Task<List<RelationGraphRules.Link>> RelationsOfAsync(IKntService service, Guid noteId,
        IReadOnlyDictionary<Guid, string> typeNames, IReadOnlyCollection<Guid> excluded, ISet<Guid> systemNotes, ResultBase result)
    {
        var from = await service.Repository.TraceNotes.GetAllByFromIdAsync(noteId, excluded);
        var to = await service.Repository.TraceNotes.GetAllByToIdAsync(noteId, excluded);
        if (!from.IsValid || !to.IsValid)
        {
            result.AddListErrorMessage(from.ListErrorMessage);
            result.AddListErrorMessage(to.ListErrorMessage);
            return null;
        }

        return (from.Entity ?? new()).Concat(to.Entity ?? new())
            .Where(t => t.FromId != t.ToId && !systemNotes.Contains(t.FromId) && !systemNotes.Contains(t.ToId))
            .Select(t =>
            {
                var name = t.TraceNoteTypeId is Guid typeId && typeNames.TryGetValue(typeId, out var n) ? n : null;
                var derived = name == KntConst.DerivedFromTraceNoteType;
                return new RelationGraphRules.Link(t.FromId, t.ToId,
                    derived ? EnumRelationGraphEdgeKind.DerivedFrom : EnumRelationGraphEdgeKind.Person,
                    EnumRelationGraphArrow.Forward, derived ? DerivedFromLabel : name, t.Weight, t.Order);
            })
            .ToList();
    }

    // The lines of a group of suggestions as relations of the graph, in their order: from the note that cites to the cited one (both ways if
    // they cite each other), without an arrow if they are only similar.
    private static IEnumerable<RelationGraphRules.Link> SuggestedLinks(Guid noteId, IEnumerable<SuggestedRelationDto> lines, ISet<Guid> systemNotes) =>
        (lines ?? Enumerable.Empty<SuggestedRelationDto>())
            .Where(l => l.NoteId != noteId && !systemNotes.Contains(l.NoteId))
            .Select((line, index) =>
            {
                var arrow = line.Cites && line.CitedBy ? EnumRelationGraphArrow.Both
                    : line.Cites || line.CitedBy ? EnumRelationGraphArrow.Forward
                    : EnumRelationGraphArrow.None;
                var (fromId, toId) = line.CitedBy && !line.Cites ? (line.NoteId, noteId) : (noteId, line.NoteId);
                return new RelationGraphRules.Link(fromId, toId, EnumRelationGraphEdgeKind.Suggested, arrow,
                    RelationSuggestionRules.KindText(line), 0, index);
            });

    // The notes of the system: of a type of the system (KntConst.SystemNoteTypeNames) or in a folder of the system (SystemFolderNames).
    private static async Task<HashSet<Guid>> SystemNoteIdsAsync(IKntService service, ResultBase result)
    {
        var resNotes = await service.Repository.Notes.GetClassificationsAsync();
        if (!resNotes.IsValid)
        {
            result.AddListErrorMessage(resNotes.ListErrorMessage);
            return null;
        }
        var systemTypes = (await KntSystemNotes.GetSystemNoteTypeIdsAsync(service.Repository)).ToHashSet();
        var folders = (await service.Repository.Folders.GetAllAsync()).Entity ?? new();
        var systemFolders = folders.Where(f => KntConst.SystemFolderNames.Contains(f.Name)).Select(f => f.FolderId).ToHashSet();
        return (resNotes.Entity ?? new())
            .Where(n => (n.NoteTypeId is Guid typeId && systemTypes.Contains(typeId)) || systemFolders.Contains(n.FolderId))
            .Select(n => n.NoteId)
            .ToHashSet();
    }
}
