using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Model.Core;

/// <summary>
/// The graph of a note (KNote Atlas, stage 3b, B15, CU-23), without the database: which notes go in it and which lines join them
/// (Select), and its text for Mermaid (ToMermaid), drawn in both apps by the one copy of Mermaid. The note in the centre, its relations
/// (level 1) and, asked for, the ones of its neighbours (level 2, at most MaxPerNeighbour new notes each); at most MaxNotes notes: first the
/// relations of the people, then @DerivedFrom, then the suggestions of KNote; what doesn't fit, «+N more» in the notes whose relations were
/// read.
/// </summary>
public static class RelationGraphRules
{
    public const int MaxNotes = 40;
    public const int MaxPerNeighbour = 5;
    public const int MaxLevels = 2;
    // The topic in a note of the drawing: longer ones end with «…».
    public const int MaxTopicLength = 48;

    /// <summary>
    /// A relation as the graph reads it, from FromId to ToId. Weight and Order put first the stronger ones of each kind (the relations of the
    /// people: their weight and order; the suggestions: their place in the group, as Order).
    /// </summary>
    public sealed record Link(Guid FromId, Guid ToId, EnumRelationGraphEdgeKind Kind, EnumRelationGraphArrow Arrow, string Label,
        double Weight = 0, int Order = 0)
    {
        /// <summary>The other note of the relation, seen from noteId.</summary>
        public Guid Other(Guid noteId) => FromId == noteId ? ToId : FromId;
    }

    /// <summary>A note chosen: its level (0 the centre) and how many of its relations were left out (only of the notes whose relations were read).</summary>
    public sealed record Note(Guid NoteId, int Level, int More);

    /// <summary>The notes of the graph, the centre first, and the lines between them.</summary>
    public sealed record Selection(List<Note> Notes, List<Link> Links);

    /// <summary>The levels asked for, from 1 to MaxLevels.</summary>
    public static int Levels(int levels) => Math.Clamp(levels, 1, MaxLevels);

    /// <summary>
    /// The other notes of the relations of noteId, each one once, the first first: by kind (people, @DerivedFrom, suggestions), then the
    /// higher weight, the lower order and as they came.
    /// </summary>
    public static List<Guid> Neighbours(Guid noteId, IEnumerable<Link> links) =>
        (links ?? Enumerable.Empty<Link>())
            .Select((link, index) => (Link: link, Index: index))
            .Where(x => x.Link.FromId != x.Link.ToId && (x.Link.FromId == noteId || x.Link.ToId == noteId))
            .OrderBy(x => x.Link.Kind).ThenByDescending(x => x.Link.Weight).ThenBy(x => x.Link.Order).ThenBy(x => x.Index)
            .Select(x => x.Link.Other(noteId))
            .Distinct()
            .ToList();

    /// <summary>The notes of the first level (whose relations are read for the second one).</summary>
    public static List<Guid> FirstLevel(Guid noteId, IEnumerable<Link> links, int maxNotes = MaxNotes) =>
        Neighbours(noteId, links).Take(Math.Max(0, maxNotes - 1)).ToList();

    /// <summary>
    /// The graph of noteId from its relations (links) and, for the second level, the ones of its neighbours of the first level
    /// (neighbourLinks; null: one level). The lines are the relations read whose two notes are in the graph, each one once (a suggestion,
    /// once for each pair: the first one read).
    /// </summary>
    public static Selection Select(Guid noteId, IReadOnlyList<Link> links, IReadOnlyDictionary<Guid, IReadOnlyList<Link>> neighbourLinks = null,
        int maxNotes = MaxNotes, int perNeighbour = MaxPerNeighbour)
    {
        links ??= Array.Empty<Link>();
        var inGraph = new HashSet<Guid> { noteId };
        var levels = new List<(Guid NoteId, int Level)> { (noteId, 0) };
        foreach (var other in FirstLevel(noteId, links, maxNotes))
        {
            inGraph.Add(other);
            levels.Add((other, 1));
        }

        // The notes whose relations were read, in that order: the centre and, for the second level, its neighbours.
        var read = new List<(Guid NoteId, IReadOnlyList<Link> Links)> { (noteId, links) };
        if (neighbourLinks != null)
        {
            foreach (var neighbour in levels.Where(n => n.Level == 1).Select(n => n.NoteId).ToList())
            {
                if (!neighbourLinks.TryGetValue(neighbour, out var ofNeighbour) || ofNeighbour == null)
                    continue;
                read.Add((neighbour, ofNeighbour));
                var added = 0;
                foreach (var other in Neighbours(neighbour, ofNeighbour))
                {
                    if (added == perNeighbour || levels.Count >= maxNotes)
                        break;
                    if (!inGraph.Add(other))
                        continue;
                    levels.Add((other, 2));
                    added++;
                }
            }
        }

        var more = read.ToDictionary(r => r.NoteId, r => Neighbours(r.NoteId, r.Links).Count(o => !inGraph.Contains(o)));
        var notes = levels.Select(n => new Note(n.NoteId, n.Level, more.TryGetValue(n.NoteId, out var m) ? m : 0)).ToList();

        var lines = new List<Link>();
        var seen = new HashSet<(Guid, Guid, EnumRelationGraphEdgeKind, string)>();
        var suggestedPairs = new HashSet<(Guid, Guid)>();
        foreach (var link in read.SelectMany(r => r.Links))
        {
            if (link.FromId == link.ToId || !inGraph.Contains(link.FromId) || !inGraph.Contains(link.ToId))
                continue;
            if (link.Kind == EnumRelationGraphEdgeKind.Suggested)
            {
                var pair = link.FromId.CompareTo(link.ToId) < 0 ? (link.FromId, link.ToId) : (link.ToId, link.FromId);
                if (!suggestedPairs.Add(pair))
                    continue;
            }
            else if (!seen.Add((link.FromId, link.ToId, link.Kind, link.Label ?? "")))
                continue;
            lines.Add(link);
        }

        return new Selection(notes, lines);
    }

    /// <summary>
    /// The text of the graph for Mermaid (a flowchart from left to right): each note «#123 · Topic» (and «+N more»), the one in the centre
    /// marked (class kntCentre); solid lines for the relations of the people, with their type; dashed for @DerivedFrom and the
    /// suggestions. The texts are escaped, so that a topic can't change the drawing (its «#», quotes and brackets).
    /// </summary>
    public static string ToMermaid(RelationGraphDto graph)
    {
        var text = new StringBuilder("flowchart LR\n");
        if (graph == null || graph.Nodes.Count == 0)
            return text.ToString();

        foreach (var node in graph.Nodes)
        {
            var label = $"#{node.NoteNumber} · {Shorten(node.Topic)}";
            text.Append("    ").Append(node.Key).Append("[\"").Append(Escape(label));
            if (node.More > 0)
                text.Append("<br/>").Append(Escape(string.Format(KntTexts.RelationGraph_More, node.More)));
            text.Append("\"]\n");
        }

        foreach (var edge in graph.Edges)
        {
            text.Append("    ").Append(edge.FromKey).Append(' ').Append(Arrow(edge));
            if (!string.IsNullOrWhiteSpace(edge.Label))
                text.Append("|\"").Append(Escape(edge.Label)).Append("\"|");
            text.Append(' ').Append(edge.ToKey).Append('\n');
        }

        text.Append("    classDef kntCentre stroke-width:3px\n");
        text.Append("    class ").Append(graph.Nodes[0].Key).Append(" kntCentre\n");
        return text.ToString();
    }

    private static string Arrow(RelationGraphEdgeDto edge) => edge.Kind == EnumRelationGraphEdgeKind.Person
        ? "-->"
        : edge.Arrow switch
        {
            EnumRelationGraphArrow.Both => "<-.->",
            EnumRelationGraphArrow.None => "-.-",
            _ => "-.->"
        };

    /// <summary>The topic as it goes in a note of the drawing: in one line and at most MaxTopicLength characters.</summary>
    public static string Shorten(string topic)
    {
        var line = string.Join(" ", (topic ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= MaxTopicLength ? line : line[..(MaxTopicLength - 1)].TrimEnd() + "…";
    }

    /// <summary>
    /// A text inside the quotes of a Mermaid label: its «#» first (Mermaid reads «#name;» as a character), then the quotes, the brackets,
    /// «&amp;» and «`» as Mermaid's character codes, and the line breaks as spaces.
    /// </summary>
    public static string Escape(string text)
    {
        var escaped = new StringBuilder();
        foreach (var c in text ?? "")
        {
            escaped.Append(c switch
            {
                '#' => "#35;",
                '"' => "#quot;",
                '<' => "#lt;",
                '>' => "#gt;",
                '&' => "#amp;",
                '`' => "#96;",
                '\r' or '\n' or '\t' => " ",
                _ => c.ToString()
            });
        }
        return escaped.ToString();
    }
}
