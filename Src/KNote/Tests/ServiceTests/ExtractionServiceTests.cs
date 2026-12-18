using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.ServicesCommands;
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

    // 6.2: by words, a note is found only where the keyword begins a word (in its text, its tasks or the text of its documents), and a
    // keyword of several words is a phrase.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ByWords_TheKeywordBeginsAWord_AndSeveralWordsAreAPhrase(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var apollo = await fixture.AddNoteAsync("Old programmer", "He worked on the inventory of the Apollo programme at the factory for many years.");
        var apology = await fixture.AddNoteAsync("Late computers", "Sinclair issued an apology to the buyers who had been waiting for their computers.");
        var inATask = await fixture.AddNoteAsync("Weekend", "A note about the shopping list for the weekend with several things to buy.");
        Assert.IsTrue((await fixture.Service.Notes.SaveNoteTaskAsync(new NoteTaskDto
        {
            NoteTaskId = Guid.NewGuid(), NoteId = inATask.NoteId, UserId = fixture.UserId, Description = "Read the Apollo guidance computer book"
        }, true)).IsValid);
        var inADocument = await AddDocumentAsync(fixture, "Scanned book", "The missions of Apollo used a guidance computer of their own.");
        var apologyInADocument = await AddDocumentAsync(fixture, "Scanned letter", "We apologize for the delay of the delivery of the machines.");
        var revolution = await fixture.AddNoteAsync("Europe", "The French Revolution changed the history of Europe in the eighteenth century.");
        var split = await fixture.AddNoteAsync("Clubs", "A revolution in the French QL scene came with the new clubs and their magazines.");

        var prepared = await PrepareAsync(fixture, new ExtractionRequestDto
        {
            Request = "A report about the Apollo programme and the French Revolution",
            Concepts = new()
            {
                new() { Name = "Apollo programme", Keywords = { "Apollo" } },
                new() { Name = "French Revolution", Keywords = { "French Revolution" } }
            }
        });

        var found = prepared.Sources.Select(s => s.NoteId).ToList();
        CollectionAssert.IsSubsetOf(new[] { apollo.NoteId, inATask.NoteId, inADocument.NoteId, revolution.NoteId }, found);
        CollectionAssert.DoesNotContain(found, apology.NoteId);
        CollectionAssert.DoesNotContain(found, apologyInADocument.NoteId);
        CollectionAssert.DoesNotContain(found, split.NoteId, "«French» and «revolution» apart are not the phrase");
        Assert.AreEqual("French Revolution", Source(prepared, revolution).Keyword);
    }

    private static async Task<NoteDto> AddDocumentAsync(SemanticIndexFixture fixture, string topic, string text)
    {
        var note = await fixture.AddNoteAsync(topic, "A scanned document kept in the archive of the house for later.");
        var resource = await fixture.Service.Repository.Notes.AddResourceAsync(new ResourceDto
        {
            ResourceId = Guid.NewGuid(), NoteId = note.NoteId, Name = $"{Guid.NewGuid()}_scan.pdf", Description = "scan.pdf", ContentInDB = true,
            ContentArrayBytes = [1], FileType = "application/pdf", Container = "KntResources"
        });
        Assert.IsTrue(resource.IsValid, resource.ErrorMessage);
        Assert.IsTrue((await fixture.Service.Repository.Notes.SaveResourceTextAsync(resource.Entity.ResourceId, text,
            DocumentTextRules.StateOf(DocumentTextRules.Pages(text)), resource.Entity.Name)).Entity);
        return note;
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

    // 5.2b (K31, K35): «Saved extractions» and «Update».
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheUpdate_ReplacesTheTextNobodyChanged_ElseANewNote_AndTheListSaysIt(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var root = Path.Combine(Path.GetTempPath(), $"knote-extraction-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        fixture.Service.Repository.RepositoryRef.ResourcesContainer = "KntResources";
        fixture.Service.Repository.RepositoryRef.ResourcesContainerRootPath = root;
        fixture.Service.Repository.RepositoryRef.ResourcesContainerRootUrl = "http://intranet/KNote";
        try
        {
            await UpdateAndCheckAsync(fixture);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    private static ExtractionSaveDto Saving(ExtractionRequestDto request, ExtractionPreparedDto prepared, string body) => new()
    {
        Request = request, Model = "fake-chat", Language = "English", Calls = 1, Seconds = 10, CharactersRead = 100, Body = body, Prepared = prepared
    };

    private static async Task UpdateAndCheckAsync(SemanticIndexFixture fixture)
    {
        Assert.AreEqual(0, (await fixture.Service.Summaries.GetSavedExtractionsAsync()).Entity.Count, "nothing extracted yet");
        var notes = await AddNotesAsync(fixture);
        var prepared = await PrepareAsync(fixture, Request());
        var first = (await fixture.Service.Summaries.SaveExtractionAsync(Saving(Request(r => r.FolderId = notes.Retro), prepared,
            $"The CPC came in 1984 (#{notes.Direct.NoteNumber})."))).Entity;

        // A person relates it with another note and attaches a file: they stay. From the app: another row of the history than KNote's
        // (the changes of the same user and origin in 10 minutes are one row).
        var mine = await fixture.AddNoteAsync("My own note", "Written by a person.");
        var edited = (await fixture.Service.Notes.GetExtendedAsync(first.NoteId)).Entity;
        edited.TraceNotesTo.Add(new TraceNoteDto { ToId = mine.NoteId, Weight = 1 });
        edited.Resources.Add(new ResourceDto { Name = "photo.txt", FileType = "text/plain", Description = "A photo of the CPC.", ContentArrayBytes = [1, 2] });
        using (KntHistoryOrigin.Begin(EnumHistoryOrigin.Desktop))
            Assert.IsTrue((await fixture.Service.Notes.SaveExtendedAsync(edited)).IsValid);

        var list = (await fixture.Service.Summaries.GetSavedExtractionsAsync()).Entity;
        var listed = list.Single();
        Assert.AreEqual((first.NoteId, first.NoteNumber, true, true), (listed.NoteId, listed.NoteNumber, listed.IsAsWritten, listed.CanUpdate));
        Assert.AreEqual(Request().Request, listed.Header!.Request);
        CollectionAssert.AreEqual(Request().Concepts!.Select(c => c.Name).ToList(), listed.Header.Concepts!.Select(c => c.Name).ToList());

        // Nobody changed its text: the same note, its previous text in its history, the changes since then.
        var update = ExtractionSectionRules.UpdateRequest(listed, null)!.Extraction;
        var cited = await fixture.AddNoteAsync("CPC 6128", "amstrad cpc computer history colour monitor disc drive 6128");
        await fixture.RunAsync();
        var again = await PrepareAsync(fixture, update);
        var replaced = await fixture.Service.Summaries.SaveExtractionAsync(Saving(update, again, $"Then the 6128 (#{cited.NoteNumber})."));

        Assert.IsTrue(replaced.IsValid, string.Join(" | ", replaced.ListErrorMessage));
        Assert.AreEqual(first.NoteId, replaced.Entity.NoteId, "the same note");
        var note = (await fixture.Service.Notes.GetExtendedAsync(first.NoteId)).Entity;
        Assert.AreEqual(notes.Retro, note.FolderId, "where it was");
        StringAssert.Contains(note.Description, "## Changes since ");
        StringAssert.Contains(note.Description, $"- New sources: #{cited.NoteNumber} «CPC 6128»");
        StringAssert.Contains(note.Description, "Then the 6128");
        Assert.IsFalse(note.Description.Contains("The CPC came in 1984"));
        Assert.IsTrue(ExtractionDocument.IsAsWritten(note.Description));
        var history = (await fixture.Service.History.GetNoteHistoryAsync(first.NoteId)).Entity;
        Assert.IsTrue(history.Restorable.Count > 0, "the previous text, in its history");
        var original = note.Resources.Single(ExtractionDocument.IsOriginal);
        StringAssert.Contains(original.Description, "fake-chat");
        Assert.IsNotNull(note.Resources.SingleOrDefault(r => r.Name == "photo.txt"), "the file of the person stays");
        var derivedFrom = note.TraceNotesTo.Where(t => t.ToId != mine.NoteId).Select(t => t.ToId).ToList();
        CollectionAssert.AreEquivalent(Read(again), derivedFrom, "the relations with the notes read now");
        Assert.IsTrue(note.TraceNotesTo.Any(t => t.ToId == mine.NoteId), "the relation of the person stays");

        // A person renames it: the topic is not the text, the update leaves it. Nothing changed in the notes: «No source changed».
        var renamed = (await fixture.Service.Notes.GetAsync(first.NoteId)).Entity;
        renamed.Topic = "My own title";
        using (KntHistoryOrigin.Begin(EnumHistoryOrigin.Desktop))
            Assert.IsTrue((await fixture.Service.Notes.SaveAsync(renamed)).IsValid);
        listed = (await fixture.Service.Summaries.GetSavedExtractionsAsync()).Entity.Single();
        Assert.IsTrue(listed.IsAsWritten, "the topic is not the text");
        var same = ExtractionSectionRules.UpdateRequest(listed, null)!.Extraction;
        Assert.IsTrue((await fixture.Service.Summaries.SaveExtractionAsync(Saving(same, await PrepareAsync(fixture, same), "The same notes."))).IsValid);
        note = (await fixture.Service.Notes.GetExtendedAsync(first.NoteId)).Entity;
        Assert.AreEqual("My own title", note.Topic, "a person's topic stays");
        StringAssert.Contains(note.Description, "No source changed");
        Assert.IsFalse(note.Description.Contains(ExtractionDocument.ConceptsAskedAgain), "its concepts were kept");

        // A note read changes: only it is said.
        var direct = (await fixture.Service.Notes.GetAsync(notes.Direct.NoteId)).Entity;
        direct.Description += " It had a tape.";
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(direct)).IsValid);
        await fixture.RunAsync();
        Assert.IsTrue((await fixture.Service.Summaries.SaveExtractionAsync(Saving(same, await PrepareAsync(fixture, same), "One note changed."))).IsValid);
        note = (await fixture.Service.Notes.GetExtendedAsync(first.NoteId)).Entity;
        StringAssert.Contains(note.Description, $"- Changed since then: #{notes.Direct.NoteNumber} «CPC history».");
        Assert.IsFalse(note.Description.Contains("- New sources") || note.Description.Contains("- No longer read"), note.Description);

        // A person changes its text: it is not touched, a new note related to it.
        note.Description += "\r\nMy own comment.";
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(note.GetSimpleDto<NoteDto>())).IsValid);
        listed = (await fixture.Service.Summaries.GetSavedExtractionsAsync()).Entity.Single();
        Assert.AreEqual((false, ExtractionSectionRules.Edited), (listed.IsAsWritten, ExtractionSectionRules.State(listed)));

        var updateAgain = ExtractionSectionRules.UpdateRequest(listed, null)!.Extraction;
        var created = await fixture.Service.Summaries.SaveExtractionAsync(Saving(updateAgain, await PrepareAsync(fixture, updateAgain), "The third text."));

        Assert.IsTrue(created.IsValid, string.Join(" | ", created.ListErrorMessage));
        Assert.AreNotEqual(first.NoteId, created.Entity.NoteId, "a new note");
        StringAssert.EndsWith((await fixture.Service.Notes.GetAsync(first.NoteId)).Entity.Description, "My own comment.", "not touched");
        var newNote = (await fixture.Service.Notes.GetExtendedAsync(created.Entity.NoteId)).Entity;
        Assert.AreEqual(notes.Retro, newNote.FolderId, "in the folder of the one it updates");
        StringAssert.Contains(newNote.Description, $"> Update of #{first.NoteNumber}, that was changed after KNote wrote it");
        StringAssert.Contains(newNote.Description, "No source changed");
        var last = newNote.TraceNotesTo.OrderBy(t => t.Order).Last();
        Assert.AreEqual(first.NoteId, last.ToId, "related to the one it updates");

        list = (await fixture.Service.Summaries.GetSavedExtractionsAsync()).Entity;
        Assert.AreEqual(2, list.Count);
        Assert.AreEqual(created.Entity.NoteId, list[0].NoteId, "the newest first");

        // Without its header, or another note: it can't be updated.
        note = (await fixture.Service.Notes.GetExtendedAsync(first.NoteId)).Entity;
        note.Description = ExtractionDocument.WithoutHeader(note.Description);
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(note.GetSimpleDto<NoteDto>())).IsValid);
        listed = (await fixture.Service.Summaries.GetSavedExtractionsAsync()).Entity.Single(e => e.NoteId == first.NoteId);
        Assert.AreEqual((false, ExtractionSectionRules.HeaderRemoved), (listed.CanUpdate, ExtractionSectionRules.State(listed)));
        foreach (var noteId in new[] { first.NoteId, notes.Garden.NoteId })
        {
            var refused = await fixture.Service.Summaries.SaveExtractionAsync(Saving(Request(r => r.UpdateNoteId = noteId), again, "Text."));
            Assert.IsFalse(refused.IsValid);
            Assert.AreEqual(KntSummaryTexts.NotAnExtraction, refused.ErrorMessage);
        }
    }
}
