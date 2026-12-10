using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// An extraction of knowledge through the Service layer (KNote Atlas, stage 5, 5.1a, K26-K30), with a repository and the fake embedding
/// model: the notes of each concept by meaning and by words, one level out (the relations of the people, the suggested ones, the notes
/// cited with the repository's mark), the noise policy and KNote's own notes, the folder and the period of the search, the choice of
/// «Review sources…», the search only by words without an index; and the note of the extraction: its type, folder, hidden header, the
/// relations with the notes read and the original of the AI, without touching any of them.
/// </summary>
[TestClass]
public class ExtractionServiceTests
{
    private const string Cpc = "amstrad cpc computer history colour monitor";

    private sealed class Notes
    {
        public NoteDto Direct = null!, ByWords = null!, Related = null!, Cited = null!, Similar = null!, Garden = null!, Archived = null!, Summary = null!;
        public Guid Retro, Archive;
    }

    private static ExtractionRequestDto Request(Action<ExtractionRequestDto>? change = null)
    {
        var request = new ExtractionRequestDto
        {
            Request = "The history of the Amstrad CPC and what it cost",
            Concepts = new()
            {
                new() { Name = "Amstrad CPC", Phrases = { Cpc }, Keywords = { "Locomotive" } },
                new() { Name = "Prices", Phrases = { "price pesetas cost shop invoice" } }
            }
        };
        change?.Invoke(request);
        return request;
    }

    private static async Task<Notes> AddNotesAsync(SemanticIndexFixture fixture, bool index = true)
    {
        var notes = new Notes
        {
            Retro = (await fixture.Service.Folders.SaveAsync(new FolderDto { Name = "Retro", ParentId = fixture.HomeId })).Entity.FolderId,
            Archive = (await fixture.Service.Folders.SaveAsync(new FolderDto { Name = "Archive", ParentId = fixture.HomeId })).Entity.FolderId
        };
        notes.Cited = await fixture.AddNoteAsync("Manual", "The user manual of the machine, chapter about the tape.");
        notes.Direct = await fixture.AddNoteAsync("CPC history", $"{Cpc}. See the manual #{notes.Cited.NoteNumber}.", notes.Retro);
        notes.ByWords = await fixture.AddNoteAsync("Roland", "A game written in Locomotive BASIC for the tape.");
        notes.Related = await fixture.AddNoteAsync("Shop", "Bought it in the shop on the corner.");
        notes.Similar = await fixture.AddNoteAsync("Cassette", "Tapes of games for the machine.");
        notes.Garden = await fixture.AddNoteAsync("Garden", "Planted tomatoes and lettuce.");
        notes.Archived = await fixture.AddNoteAsync("Old CPC history", Cpc, notes.Archive);
        var summaryType = (await fixture.Service.NoteTypes.SaveAsync(new NoteTypeDto { Name = KntConst.SummaryTag })).Entity;
        notes.Summary = await fixture.AddNoteAsync("Summary of the CPC", Cpc, noteTypeId: summaryType.NoteTypeId);
        await RelateAsync(fixture, notes.Related.NoteId, notes.Direct.NoteId, null);
        await RelateAsync(fixture, notes.Direct.NoteId, notes.Similar.NoteId, await TypeAsync(fixture, KntConst.SimilarTraceNoteType));
        Assert.IsTrue((await fixture.Service.Summaries.SaveNoisePolicyAsync(new NoisePolicyDto { ExcludedFolderIds = { notes.Archive } })).IsValid);
        if (index)
            await fixture.RunAsync();
        return notes;
    }

    private static async Task<ExtractionPreparedDto> PrepareAsync(SemanticIndexFixture fixture, ExtractionRequestDto request)
    {
        var result = await fixture.Service.Summaries.PrepareExtractionAsync(request);
        Assert.IsTrue(result.IsValid, string.Join(" | ", result.ListErrorMessage));
        return result.Entity;
    }

    private static ExtractionSourceDto Source(ExtractionPreparedDto prepared, NoteDto note) => prepared.Sources.Single(s => s.NoteId == note.NoteId);

    private static List<Guid> Read(ExtractionPreparedDto prepared) => prepared.Notes.Select(n => n.NoteId).ToList();

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheSources_ByMeaning_ByWords_AndOneLevelOut(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var notes = await AddNotesAsync(fixture);

        var prepared = await PrepareAsync(fixture, Request());

        var direct = Source(prepared, notes.Direct);
        Assert.AreEqual(("Amstrad CPC", EnumExtractionReason.Meaning, true), (direct.Concept, direct.Reason, direct.IsDirect));
        Assert.IsGreaterThanOrEqualTo(ExtractionSourceRules.MinSimilarity, direct.Similarity ?? 0);
        Assert.AreEqual((EnumExtractionReason.Keywords, "Locomotive"), (Source(prepared, notes.ByWords).Reason, Source(prepared, notes.ByWords).Keyword));
        var related = Source(prepared, notes.Related);
        Assert.AreEqual((EnumExtractionReason.Relation, notes.Direct.NoteNumber, false), (related.Reason, related.FromNoteNumber, related.IsDirect));
        Assert.AreEqual((EnumExtractionReason.Cited, notes.Direct.NoteNumber), (Source(prepared, notes.Cited).Reason, Source(prepared, notes.Cited).FromNoteNumber));
        var similar = Source(prepared, notes.Similar);
        Assert.AreEqual((EnumExtractionReason.Suggested, KntConst.SimilarTraceNoteType), (similar.Reason, similar.RelationType));
        CollectionAssert.DoesNotContain(prepared.Sources.Select(s => s.NoteId).ToList(), notes.Garden.NoteId);

        // The noise policy and KNote's own notes, as in the summaries.
        var archived = Source(prepared, notes.Archived);
        Assert.AreEqual((EnumSelectionDecision.Out, false), (archived.Decision, archived.Included));
        CollectionAssert.DoesNotContain(prepared.Sources.Select(s => s.NoteId).ToList(), notes.Summary.NoteId);
        Assert.AreEqual(1, prepared.KNoteNotes);

        // What is read: the found ones first; the concept without sources.
        CollectionAssert.AreEquivalent(new[] { notes.Direct.NoteId, notes.ByWords.NoteId, notes.Related.NoteId, notes.Cited.NoteId, notes.Similar.NoteId }, Read(prepared));
        Assert.IsTrue(prepared.Sources.TakeWhile(s => s.IsDirect).Count() >= 2, "the ones found by a search first");
        var read = prepared.Notes.Single(n => n.NoteId == notes.Direct.NoteId);
        Assert.AreEqual(("CPC history", @"Home\Retro"), (read.Topic, read.FolderPath.Replace("/", @"\")));
        StringAssert.Contains(read.Text, "colour monitor");
        CollectionAssert.AreEqual(new[] { "Prices" }, prepared.ConceptsWithoutSources);
        Assert.IsNull(prepared.MeaningNotUsed);
        Assert.AreEqual(NoteCitationLinker.DefaultMark, prepared.CitationMark);
    }

    [TestMethod]
    public async Task TheFolder_AndThePeriod_LimitTheSearch_NotOneLevelOut()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var notes = await AddNotesAsync(fixture);

        var inRetro = await PrepareAsync(fixture, Request(r => r.SearchFolderId = notes.Retro));
        var inTheFuture = await PrepareAsync(fixture, Request(r => r.From = DateTime.Today.AddDays(1)));

        Assert.IsTrue(inRetro.Sources.Where(s => s.IsDirect).All(s => s.NoteId == notes.Direct.NoteId), "only Retro by the searches");
        Assert.IsTrue(Read(inRetro).Contains(notes.Related.NoteId), "one level out, wherever it is");
        Assert.IsFalse(Read(inRetro).Contains(notes.ByWords.NoteId));
        Assert.IsEmpty(inTheFuture.Sources);
        CollectionAssert.AreEqual(new[] { "Amstrad CPC", "Prices" }, inTheFuture.ConceptsWithoutSources);
    }

    [TestMethod]
    public async Task TheChoiceOfReviewSources_IsWhatIsRead_AlsoANoteOut()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var notes = await AddNotesAsync(fixture);

        var prepared = await PrepareAsync(fixture, Request(r => r.SourceNoteIds = new() { notes.Archived.NoteId, notes.ByWords.NoteId, notes.Summary.NoteId }));

        CollectionAssert.AreEquivalent(new[] { notes.Archived.NoteId, notes.ByWords.NoteId }, Read(prepared), "KNote's own notes, never");
        Assert.IsTrue(prepared.Sources.Count > 2, "the others are still listed, not read");
    }

    [TestMethod]
    public async Task WithoutTheIndex_OnlyByWords_AndItIsSaid()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var notes = await AddNotesAsync(fixture, index: false);

        var prepared = await PrepareAsync(fixture, Request());

        StringAssert.Contains(prepared.MeaningNotUsed, "no semantic index");
        CollectionAssert.Contains(Read(prepared), notes.ByWords.NoteId);
        Assert.IsFalse(Read(prepared).Contains(notes.Direct.NoteId));
    }

    [TestMethod]
    public async Task TheCitations_FollowTheMarkOfTheRepository()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var notes = await AddNotesAsync(fixture, index: false);
        Assert.IsTrue((await fixture.Service.SystemValues.SaveCitationMarkAsync("KN#")).IsValid);
        notes.Direct.Description = $"{Cpc}. See the manual KN#{notes.Cited.NoteNumber}, and Redmine #{notes.Garden.NoteNumber}.";
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(notes.Direct)).IsValid);
        await fixture.RunAsync();

        var prepared = await PrepareAsync(fixture, Request());

        Assert.AreEqual(EnumExtractionReason.Cited, Source(prepared, notes.Cited).Reason);
        CollectionAssert.DoesNotContain(prepared.Sources.Select(s => s.NoteId).ToList(), notes.Garden.NoteId, "#123 is of another program");
        Assert.AreEqual("KN#", prepared.CitationMark);
    }

    [TestMethod]
    public async Task TheRequest_AndItsConcepts_AreRequired()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();

        Assert.IsFalse((await fixture.Service.Summaries.PrepareExtractionAsync(Request(r => r.Concepts = null))).IsValid);
        Assert.IsFalse((await fixture.Service.Summaries.PrepareExtractionAsync(Request(r => r.Request = " "))).IsValid);
        Assert.IsFalse((await fixture.Service.Summaries.PrepareExtractionAsync(Request(r => (r.From, r.To) = (DateTime.Today, DateTime.Today.AddDays(-1))))).IsValid);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheExtraction_IsANoteOfKNote_RelatedToTheNotesRead(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        // The original of the AI is a resource: a folder of resources of the test's own.
        var root = Path.Combine(Path.GetTempPath(), $"knote-extraction-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        fixture.Service.Repository.RepositoryRef.ResourcesContainer = "KntResources";
        fixture.Service.Repository.RepositoryRef.ResourcesContainerRootPath = root;
        fixture.Service.Repository.RepositoryRef.ResourcesContainerRootUrl = "http://intranet/KNote";
        try
        {
            await SaveAndCheckAsync(fixture);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    private static async Task SaveAndCheckAsync(SemanticIndexFixture fixture)
    {
        var notes = await AddNotesAsync(fixture);
        var prepared = await PrepareAsync(fixture, Request());
        var before = (await fixture.Service.Notes.GetAsync(notes.Direct.NoteId)).Entity.ModificationDateTime;

        var saved = await fixture.Service.Summaries.SaveExtractionAsync(new ExtractionSaveDto
        {
            Request = Request(r => r.FolderId = notes.Archive), Model = "fake-chat", Language = "English", Calls = 3, Seconds = 30, CharactersRead = 3000,
            Body = $"The CPC came in 1984 (#{notes.Direct.NoteNumber}).\nIts manual (#{notes.Cited.NoteNumber}) and #9999.",
            KeyPoints = $"- A colour monitor (#{notes.Direct.NoteNumber}).", NotFound = "The price.", Contradictions = "", Prepared = prepared
        });

        Assert.IsTrue(saved.IsValid, string.Join(" | ", saved.ListErrorMessage));
        var note = (await fixture.Service.Notes.GetExtendedAsync(saved.Entity.NoteId)).Entity;
        var type = (await fixture.Service.NoteTypes.GetAsync(note.NoteTypeId!.Value)).Entity;
        Assert.AreEqual(KntConst.ExtractionTag, type.Name);
        Assert.AreEqual(notes.Archive, note.FolderId, "the folder asked for");
        Assert.AreEqual(ExtractionDocument.Topic(Request().Request), note.Topic);
        StringAssert.StartsWith(note.Description, "<!-- knt-extraction {");
        StringAssert.Contains(note.Description, "\r\n## Key points\r\n", "CR LF");
        Assert.IsTrue(ExtractionDocument.IsAsWritten(note.Description), "the fingerprint of the text saved");
        Assert.AreEqual(prepared.Notes.Count, ExtractionDocument.ReadHeader(note.Description)!.Sources.Count);
        StringAssert.Contains(note.Description, "1 citation not recognized");

        var traces = (await fixture.Service.Notes.GetTraceNotesToAsync(note.NoteId)).Entity.OrderBy(t => t.Order).ToList();
        CollectionAssert.AreEquivalent(Read(prepared), traces.Select(t => t.ToId).ToList());
        Assert.AreEqual((notes.Direct.NoteId, 1), (traces[0].ToId, traces[0].Order), "the first cited first");
        Assert.AreEqual(notes.Cited.NoteId, traces[1].ToId);
        var original = note.Resources.Single();
        Assert.IsTrue(original.DescriptionByUser, "locked: never described by the AI");
        StringAssert.EndsWith(original.Name, "(original).md");
        Assert.AreEqual(before, (await fixture.Service.Notes.GetAsync(notes.Direct.NoteId)).Entity.ModificationDateTime, "the notes read do not change");

        // A system folder, or one that no longer exists: «KNote Summary».
        var atlas = (await fixture.Service.Folders.SaveAsync(new FolderDto { Name = KntConst.AtlasFolderName, ParentId = fixture.HomeId })).Entity.FolderId;
        foreach (var folderId in new[] { atlas, Guid.NewGuid() })
        {
            var other = await fixture.Service.Summaries.SaveExtractionAsync(new ExtractionSaveDto
            {
                Request = Request(r => r.FolderId = folderId), Model = "fake-chat", Body = "Text.", Prepared = prepared
            });
            Assert.IsTrue(other.IsValid, other.ErrorMessage);
            var folder = (await fixture.Service.Folders.GetAsync((await fixture.Service.Notes.GetAsync(other.Entity.NoteId)).Entity.FolderId)).Entity;
            Assert.AreEqual(KntConst.SummaryFolderName, folder.Name);
        }

        // An extraction is not read by another one: it is KNote's.
        await fixture.RunAsync();
        var again = await PrepareAsync(fixture, Request());
        CollectionAssert.DoesNotContain(again.Sources.Select(s => s.NoteId).ToList(), note.NoteId);
    }

    [TestMethod]
    public async Task NothingIsSaved_WithoutText_SourcesOrModel()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var prepared = new ExtractionPreparedDto { Notes = { new PeriodNoteDto { NoteId = Guid.NewGuid(), NoteNumber = 1 } } };

        Assert.IsFalse((await fixture.Service.Summaries.SaveExtractionAsync(new ExtractionSaveDto { Request = Request(), Model = "m", Body = " ", Prepared = prepared })).IsValid);
        Assert.IsFalse((await fixture.Service.Summaries.SaveExtractionAsync(new ExtractionSaveDto { Request = Request(), Model = "m", Body = "Text.", Prepared = new() })).IsValid);
        Assert.IsFalse((await fixture.Service.Summaries.SaveExtractionAsync(new ExtractionSaveDto { Request = Request(), Body = "Text.", Prepared = prepared })).IsValid);
    }

    private static async Task RelateAsync(SemanticIndexFixture fixture, Guid fromId, Guid toId, Guid? typeId) =>
        Assert.IsTrue((await fixture.Service.Repository.TraceNotes.AddAsync(new TraceNoteDto
        {
            TraceNoteId = Guid.NewGuid(), FromId = fromId, ToId = toId, Weight = 1, TraceNoteTypeId = typeId
        })).IsValid);

    private static async Task<Guid> TypeAsync(SemanticIndexFixture fixture, string name)
    {
        var type = await fixture.Service.Repository.TraceNoteTypes.AddAsync(new TraceNoteTypeDto { TraceNoteTypeId = Guid.NewGuid(), Name = name });
        Assert.IsTrue(type.IsValid, type.ErrorMessage);
        return type.Entity.TraceNoteTypeId;
    }
}
