using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The suggested relations without the database (KNote Atlas, stage 3b, RelationSuggestionRules): the citations of a note (B3), its mentions
/// and its similar notes kept, whether they change, the rotation of the notes (B7) and the mark of the changes (B25).
/// </summary>
[TestClass]
public class RelationSuggestionRulesTests
{
    private static readonly Guid Me = Guid.NewGuid();

    private static List<(int Number, int Times)> Cited(string topic, string description, bool isHtml = false, params string[] tasks) =>
        RelationSuggestionRules.CitedNumbers(topic, description, isHtml, tasks).Select(c => (c.Number, c.Times)).ToList();

    [TestMethod]
    public void CitedNumbers_InTheTopicTheTextAndTheTasks_InOrderOfTheirFirstCitation_WithHowManyTimes()
    {
        var cited = Cited("About #7", "See #12, then #7 and #12 again.", false, "Ask #30", "And #12");

        CollectionAssert.AreEqual(new[] { (7, 2), (12, 3), (30, 1) }, cited);
    }

    [TestMethod]
    public void CitedNumbers_InMarkdown_NotInItsCode()
    {
        var text = "See #1 and `#2`.\r\n```\r\n#3 in a block\r\n```\r\nAfter #4, not a #heading.";

        CollectionAssert.AreEqual(new[] { (1, 1), (4, 1) }, Cited("", text));
        CollectionAssert.AreEqual(new[] { (5, 1) }, Cited("", "", false, "`#6` and #5"));
    }

    [TestMethod]
    public void CitedNumbers_InHtml_OnlyInItsText_NotInItsTagsLinksOrCode()
    {
        var html = "<p>See #1 and <a href=\"#2\">#3</a>, <code>#4</code>, <span title=\"#5\">#6</span></p><pre>#7</pre>";

        CollectionAssert.AreEqual(new[] { 1, 6 }, Cited("", html, isHtml: true).Select(c => c.Number).ToArray());
    }

    [TestMethod]
    public void CitedNumbers_WithoutText_AreNone()
    {
        Assert.IsEmpty(Cited(null!, null!));
        Assert.IsEmpty(Cited("", "No citations here, nor #0 nor #abc.", false));
    }

    [TestMethod]
    public void Mentions_OnlyToTheNotesThatCanBeSuggested_NeverItself_NorAPairExcluded()
    {
        var (a, b, excluded) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var eligible = new Dictionary<int, Guid> { [1] = a, [2] = b, [3] = excluded, [4] = Me };
        var cited = new[] { new RelationSuggestionRules.Cited(9, 1), new(2, 3), new(4, 1), new(3, 1), new(1, 2) };

        var mentions = RelationSuggestionRules.Mentions(Me, cited, eligible, id => id == excluded);

        CollectionAssert.AreEqual(new[] { new RelationSuggestionRules.Suggestion(b, 1, 3), new RelationSuggestionRules.Suggestion(a, 2, 2) }, mentions);
    }

    [TestMethod]
    public void Mentions_AreAtMost200()
    {
        var eligible = Enumerable.Range(1, 300).ToDictionary(n => n, _ => Guid.NewGuid());
        var cited = Enumerable.Range(1, 300).Select(n => new RelationSuggestionRules.Cited(n, 1));

        var mentions = RelationSuggestionRules.Mentions(Me, cited, eligible);

        Assert.HasCount(RelationSuggestionRules.MaxMentions, mentions);
        Assert.AreEqual(eligible[200], mentions[^1].ToId);
    }

    [TestMethod]
    public void Similar_TheFirst5_WithTheirSimilarityIn3Decimals_AndTheirPlace()
    {
        var matches = Enumerable.Range(0, 7)
            .Select(i => new SemanticSearchRules.NoteMatch(Guid.NewGuid(), 0.9f - i * 0.01f + 0.00012f, Guid.NewGuid(), NoteChunkSourceType.Text))
            .ToList();

        var similar = RelationSuggestionRules.Similar(matches);

        Assert.HasCount(SemanticSearchRules.MaxSavedSimilarNotes, similar);
        CollectionAssert.AreEqual(matches.Take(5).Select(m => m.NoteId).ToArray(), similar.Select(s => s.ToId).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, similar.Select(s => s.Order).ToArray());
        Assert.AreEqual(0.9, similar[0].Weight, 1e-9);
        Assert.AreEqual(0.86, similar[4].Weight, 1e-9);
    }

    [TestMethod]
    public void Diff_SaysWhatIsAddedAndRemoved_AndWhetherAnythingChanges()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var kept = new List<TraceNoteDto> { new() { ToId = a, Order = 1, Weight = 0.8 }, new() { ToId = b, Order = 2, Weight = 0.7 } };

        Assert.AreEqual((0, 0, false), RelationSuggestionRules.Diff(kept, new[] { new RelationSuggestionRules.Suggestion(a, 1, 0.8), new(b, 2, 0.7002) }));
        Assert.AreEqual((0, 0, true), RelationSuggestionRules.Diff(kept, new[] { new RelationSuggestionRules.Suggestion(b, 1, 0.7), new(a, 2, 0.8) }),
            "the same notes in another order");
        Assert.AreEqual((0, 0, true), RelationSuggestionRules.Diff(kept, new[] { new RelationSuggestionRules.Suggestion(a, 1, 0.8), new(b, 2, 0.75) }));
        Assert.AreEqual((1, 1, true), RelationSuggestionRules.Diff(kept, new[] { new RelationSuggestionRules.Suggestion(a, 1, 0.8), new(c, 2, 0.6) }));
        Assert.AreEqual((0, 2, true), RelationSuggestionRules.Diff(kept, Array.Empty<RelationSuggestionRules.Suggestion>()));
        Assert.AreEqual((0, 0, false), RelationSuggestionRules.Diff(new List<TraceNoteDto>(), Array.Empty<RelationSuggestionRules.Suggestion>()));
    }

    private static readonly List<(Guid NoteId, int Number)> Notes = Enumerable.Range(1, 5).Select(n => (Guid.NewGuid(), n * 10)).ToList();

    [TestMethod]
    public void Rotation_TheNextNotesByTheirNumber_FromTheCursor_BackToTheFirstAfterTheLast()
    {
        var first = RelationSuggestionRules.Rotation(Notes, 0, 2);
        var second = RelationSuggestionRules.Rotation(Notes, first.Cursor, 2);
        var third = RelationSuggestionRules.Rotation(Notes, second.Cursor, 2);

        CollectionAssert.AreEqual(new[] { 10, 20 }, first.Notes.Select(n => n.Number).ToArray());
        Assert.AreEqual((20, false), (first.Cursor, first.Completed));
        CollectionAssert.AreEqual(new[] { 30, 40 }, second.Notes.Select(n => n.Number).ToArray());
        CollectionAssert.AreEqual(new[] { 50, 10 }, third.Notes.Select(n => n.Number).ToArray());
        Assert.AreEqual((10, true), (third.Cursor, third.Completed), "it went through the last note");
    }

    [TestMethod]
    public void Rotation_SkipsTheNotesAlreadyDone_AndNeverTakesANoteTwice()
    {
        var skip = new HashSet<Guid> { Notes[1].NoteId };

        var rotation = RelationSuggestionRules.Rotation(Notes, 0, 2, skip);
        var all = RelationSuggestionRules.Rotation(Notes, 20, 10);

        CollectionAssert.AreEqual(new[] { 10, 30 }, rotation.Notes.Select(n => n.Number).ToArray());
        Assert.AreEqual(30, rotation.Cursor);
        CollectionAssert.AreEqual(new[] { 30, 40, 50, 10, 20 }, all.Notes.Select(n => n.Number).ToArray());
        Assert.IsTrue(all.Completed);
        Assert.IsEmpty(RelationSuggestionRules.Rotation(new List<(Guid, int)>(), 0, 5).Notes);
        Assert.IsEmpty(RelationSuggestionRules.Rotation(Notes, 0, 0).Notes);
    }

    [TestMethod]
    public void NextMark_TheStartLessTheMargin_IfItDidEveryChange_OrTheLastChangeDone_IfItStopped()
    {
        var mark = new DateTime(2026, 12, 8, 9, 0, 0);
        var started = new DateTime(2026, 12, 8, 10, 0, 0);
        var changes = new[] { mark.AddMinutes(1), mark.AddMinutes(2), mark.AddMinutes(3) };

        Assert.AreEqual(started - RelationSuggestionRules.ChangesMargin, RelationSuggestionRules.NextMark(mark, started, changes, 3));
        Assert.AreEqual(started - RelationSuggestionRules.ChangesMargin, RelationSuggestionRules.NextMark(mark, started, Array.Empty<DateTime>(), 0));
        Assert.AreEqual(changes[1], RelationSuggestionRules.NextMark(mark, started, changes, 2), "always after the previous mark: it goes on");
        Assert.AreEqual(mark, RelationSuggestionRules.NextMark(mark, started, changes, 0));
    }

    [TestMethod]
    public void Line_SaysTheNotesAndWhatChanged()
    {
        Assert.AreEqual("120 notes · Similar +34 −12 · Mentions +5 −1", RelationSuggestionRules.Line(new RelationsProgressDto
        {
            NotesDone = 120, SimilarAdded = 34, SimilarRemoved = 12, MentionsAdded = 5, MentionsRemoved = 1
        }));
        Assert.AreEqual("1 note · only mentions (no semantic index) · 1 failed: #7: boom", RelationSuggestionRules.Line(new RelationsProgressDto
        {
            NotesDone = 1, WithoutIndex = true, Errors = 1, LastError = "#7: boom"
        }));
    }

    [TestMethod]
    public void IsPending_WithoutItsState_InTheFirstPassAfterTheCursor_ChangedSinceTheMark_OrOfAnotherIndex()
    {
        var mark = new DateTime(2026, 12, 8, 10, 0, 0);
        var done = new RelationsStateDto { FirstPassDone = true, ChangesSeenUntil = mark, IndexKey = "model" };

        Assert.IsTrue(RelationSuggestionRules.IsPending(null, 5, null, "model"));
        Assert.IsFalse(RelationSuggestionRules.IsPending(done, 5, mark.AddMinutes(-1), "model"));
        Assert.IsFalse(RelationSuggestionRules.IsPending(done, 5, null, "model"), "never changed");
        Assert.IsTrue(RelationSuggestionRules.IsPending(done, 5, mark, "model"), "the changes are seen from the mark");
        Assert.IsTrue(RelationSuggestionRules.IsPending(done, 5, mark.AddMinutes(-1), "another"), "the similar notes kept are of another index");

        var firstPass = new RelationsStateDto { Cursor = 10, FirstPassStarted = mark, IndexKey = "model" };
        Assert.IsTrue(RelationSuggestionRules.IsPending(firstPass, 11, null, "model"), "not done yet");
        Assert.IsFalse(RelationSuggestionRules.IsPending(firstPass, 10, mark.AddMinutes(-6), "model"));
        Assert.IsTrue(RelationSuggestionRules.IsPending(firstPass, 10, mark.AddMinutes(-4), "model"), "changed since the pass began (its margin)");
    }

    [TestMethod]
    public void IsPending_WithAnotherMarkOfCitations()
    {
        var mark = new DateTime(2026, 12, 8, 10, 0, 0);
        var before = new RelationsStateDto { FirstPassDone = true, ChangesSeenUntil = mark, IndexKey = "model" };
        var kn = new RelationsStateDto { FirstPassDone = true, ChangesSeenUntil = mark, IndexKey = "model", CitationMark = "KN#" };

        Assert.IsFalse(RelationSuggestionRules.IsPending(before, 5, null, "model", "#"), "a state without a mark was made with #");
        Assert.IsTrue(RelationSuggestionRules.IsPending(before, 5, null, "model", "KN#"), "the mentions are read again");
        Assert.IsFalse(RelationSuggestionRules.IsPending(kn, 5, null, "model", "kn#"));
        Assert.IsTrue(RelationSuggestionRules.IsPending(kn, 5, null, "model", "#"));
    }

    [TestMethod]
    public void CitedNumbers_FollowTheMarkOfCitations()
    {
        var tasks = new[] { "Then KN#4.", "And #5." };

        CollectionAssert.AreEqual(new[] { 2, 4 }, RelationSuggestionRules.CitedNumbers("About KN#2", "Redmine #9, [issue #8](https://x.org/8)", false, tasks, "KN#").Select(c => c.Number).ToList());
        CollectionAssert.AreEqual(new[] { 9, 5 }, RelationSuggestionRules.CitedNumbers("About KN#2", "Redmine #9, [issue #8](https://x.org/8)", false, tasks).Select(c => c.Number).ToList());
    }

    [TestMethod]
    public void Lines_OneForEachPair_SimilarFirst_ThenTheOnesItCites_ThenTheOnesThatCiteIt()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();
        SuggestedRelationRowDto Row(Guid from, Guid to, string type, int order, double weight, Guid other, int number) =>
            new() { FromId = from, ToId = to, TraceNoteTypeName = type, Order = order, Weight = weight, OtherNoteId = other, OtherNoteNumber = number, OtherNoteTopic = $"#{number}" };

        var lines = RelationSuggestionRules.Lines(Me, new[]
        {
            Row(d, Me, KntConst.MentionsTraceNoteType, 1, 1, d, 4),
            Row(Me, c, KntConst.MentionsTraceNoteType, 2, 1, c, 3),
            Row(Me, b, KntConst.MentionsTraceNoteType, 1, 3, b, 2),
            Row(b, Me, KntConst.MentionsTraceNoteType, 1, 1, b, 2),
            Row(Me, a, KntConst.SimilarTraceNoteType, 1, 0.71, a, 1),
            Row(a, Me, KntConst.SimilarTraceNoteType, 2, 0.72, a, 1),
            Row(Me, b, KntConst.SimilarTraceNoteType, 2, 0.91, b, 2)
        });

        CollectionAssert.AreEqual(new[] { b, a, c, d }, lines.Select(l => l.NoteId).ToArray());
        Assert.AreEqual((true, true, 3, 0.91), (lines[0].Cites, lines[0].CitedBy, lines[0].Times, lines[0].Similarity));
        Assert.AreEqual(0.72, lines[1].Similarity, "the greater of the two directions");
        Assert.AreEqual((false, true, 1), (lines[3].Cites, lines[3].CitedBy, lines[3].Times));
    }

    [TestMethod]
    public void TheTextsOfALine_AndTheDirectionToConfirmIt()
    {
        var both = new SuggestedRelationDto { Cites = true, CitedBy = true, Times = 2, Similarity = 0.874 };
        var citedBy = new SuggestedRelationDto { CitedBy = true, Times = 1 };
        var similar = new SuggestedRelationDto { Similarity = 0.6 };

        Assert.AreEqual("Mentions ×2 · Similar 0.87", RelationSuggestionRules.KindText(both));
        Assert.AreEqual(("They cite each other", "It cites this note", ""),
            (RelationSuggestionRules.DirectionText(both), RelationSuggestionRules.DirectionText(citedBy), RelationSuggestionRules.DirectionText(similar)));
        Assert.AreEqual((true, false, true),
            (RelationSuggestionRules.ConfirmOutgoing(both), RelationSuggestionRules.ConfirmOutgoing(citedBy), RelationSuggestionRules.ConfirmOutgoing(similar)));
        Assert.AreEqual("Similar 0.60", RelationSuggestionRules.SuggestedText(false, 0.6));
        Assert.AreEqual("", RelationSuggestionRules.SuggestedText(false, null));
    }
}
