using System.Text.Json;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The candidates of the knowledge base (KNote Atlas, stage 5, 5.5a, K9-K13) with a real repository: what a detection finds and keeps, and
/// accepting, dismissing and proposing. The run of the job, in KnowledgeMaintenanceJobTests.
/// </summary>
[TestClass]
public class KnowledgeCandidatesServiceTests
{
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ADetection_FindsTheNamesOfTheNotes_WithoutWhatThePolicyLeavesOut(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var notes = await AddSubjectAsync(fixture, "Motorola", 9);

        var detected = await DetectAsync(fixture);
        var stored = (await fixture.Service.Knowledge.GetCandidatesAsync()).Entity;

        Assert.AreEqual((true, 1, 1), (detected.Ran, detected.Candidates, detected.New));
        var candidate = stored.Candidates.Single();
        Assert.AreEqual(("motorola", "Motorola", EnumKnowledgeCandidateSource.Name, 9, 3),
            (candidate.Key, candidate.Name, candidate.Source, candidate.Notes, candidate.Folders));
        Assert.IsNotNull(stored.DetectedDate);
        Assert.AreEqual(0, (await DetectAsync(fixture)).New, "the same one is not new");

        // Two notes out by their tag: seven are not enough.
        foreach (var noteId in notes.Take(2).Select(n => n.NoteId))
        {
            var note = (await fixture.Service.Notes.GetAsync(noteId)).Entity;
            note.Tags = KntConst.NoKnowledgeTag;
            Assert.IsTrue((await fixture.Service.Notes.SaveAsync(note)).IsValid);
        }
        var left = await DetectAsync(fixture);
        Assert.AreEqual((0, detected.NotesRead - 2), (left.Candidates, left.NotesRead));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ADetection_FindsTheGroups_OfSimilarNotes(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var other = await AddFolderAsync(fixture);
        var notes = new List<NoteDto>();
        for (var i = 0; i < 5; i++)
            notes.Add(await fixture.AddNoteAsync($"Network {i}", "x", i % 2 == 0 ? other : null));
        await RelateAsync(fixture, null, 0, notes[0], notes[1]);
        Assert.AreEqual(0, (await DetectAsync(fixture)).Candidates);

        var type = await fixture.Service.Repository.TraceNoteTypes.AddAsync(new TraceNoteTypeDto { TraceNoteTypeId = Guid.NewGuid(), Name = KntConst.SimilarTraceNoteType });
        foreach (var to in new[] { 2, 3, 4 })
            await RelateAsync(fixture, type.Entity.TraceNoteTypeId, 0.8, notes[0], notes[to]);
        await DetectAsync(fixture);

        var group = (await fixture.Service.Knowledge.GetCandidatesAsync()).Entity.Candidates.Single();
        Assert.AreEqual(("Network 0", EnumKnowledgeCandidateSource.Similar, 5, 2), (group.Name, group.Source, group.Notes, group.Folders), "with the one a person related");
    }

    [TestMethod]
    public async Task Accepted_ItsCardIsCreated_WithItsNotes_AndItLeavesTheList()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var notes = await AddSubjectAsync(fixture, "Motorola", 9);
        await DetectAsync(fixture);

        var card = await fixture.Service.Knowledge.AcceptCandidateAsync(new KnowledgeCandidateAcceptDto { Key = "motorola", Name = "Motorola Inc", Classes = ["Company"] });

        Assert.IsTrue(card.IsValid, card.ErrorMessage);
        var info = (await fixture.Service.Knowledge.GetCardsAsync()).Entity.Single();
        Assert.AreEqual(("Motorola Inc", "Company", false), (info.Name, info.Classes.Single(), info.IsWritten));
        CollectionAssert.AreEquivalent(notes.Select(n => n.NoteId).ToList(), info.Header.StartNoteIds);
        Assert.IsEmpty((await fixture.Service.Knowledge.GetCandidatesAsync()).Entity.Candidates);
        Assert.AreEqual(0, (await DetectAsync(fixture)).Candidates, "accepted with another name, it does not come back");
        var again = await fixture.Service.Knowledge.AcceptCandidateAsync(new KnowledgeCandidateAcceptDto { Key = "motorola", Name = "Motorola" });
        Assert.AreEqual(KntKnowledgeCandidateTexts.NotThere, again.ErrorMessage);
    }

    [TestMethod]
    public async Task AcceptedWithTheNameOfACard_IsNotCreated_AndStays()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await AddSubjectAsync(fixture, "Motorola", 9);
        await DetectAsync(fixture);
        Assert.IsTrue((await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = "Intel" })).IsValid);

        var card = await fixture.Service.Knowledge.AcceptCandidateAsync(new KnowledgeCandidateAcceptDto { Key = "motorola", Name = "INTEL" });

        Assert.IsFalse(card.IsValid);
        Assert.HasCount(1, (await fixture.Service.Knowledge.GetCandidatesAsync()).Entity.Candidates);
        // A card made by hand with its name takes it out.
        Assert.IsTrue((await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = "motorola" })).IsValid);
        Assert.IsEmpty((await fixture.Service.Knowledge.GetCandidatesAsync()).Entity.Candidates);
    }

    [TestMethod]
    public async Task Dismissed_ItIsNotFoundAgain()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await AddSubjectAsync(fixture, "Motorola", 9);
        await DetectAsync(fixture);

        var left = await fixture.Service.Knowledge.DismissCandidateAsync("motorola");

        Assert.IsTrue(left.IsValid, left.ErrorMessage);
        Assert.IsEmpty(left.Entity.Candidates);
        Assert.IsNotNull(left.Entity.DetectedDate);
        Assert.AreEqual(0, (await DetectAsync(fixture)).Candidates);
        Assert.AreEqual(KntKnowledgeCandidateTexts.NotThere, (await fixture.Service.Knowledge.DismissCandidateAsync("motorola")).ErrorMessage);
    }

    [TestMethod]
    public async Task ADetectionWhileAPersonDismisses_DoesNotBringItBack()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await AddSubjectAsync(fixture, "Motorola", 9);
        await DetectAsync(fixture);
        var result = new Result();
        var detection = await KntKnowledgeCandidates.DetectAsync(fixture.Service, result, CancellationToken.None);

        Assert.IsTrue((await fixture.Service.Knowledge.DismissCandidateAsync("motorola")).IsValid);
        var kept = await KntKnowledgeCandidates.KeepAsync(fixture.Service, detection, DateTime.Now, result);

        Assert.AreEqual(0, kept.Candidates, "what was dismissed is read when it is kept, not when the notes were read");
    }

    [TestMethod]
    public async Task AnExtractionProposed_IsACandidate_ThatADetectionKeeps()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var service = fixture.Service;
        var sources = new[] { await fixture.AddNoteAsync("Source A", "x"), await fixture.AddNoteAsync("Source B", "x", await AddFolderAsync(fixture)) };
        var extraction = await AddExtractionAsync(fixture, sources.Select(s => (s.NoteId, s.NoteNumber)).Append((Guid.NewGuid(), 999)));

        var proposed = await service.Knowledge.ProposeCardAsync(new KnowledgeCardProposalDto { ExtractionNoteId = extraction.NoteId, Name = " The  networks " });

        Assert.IsTrue(proposed.IsValid, proposed.ErrorMessage);
        await DetectAsync(fixture);
        var candidate = (await service.Knowledge.GetCandidatesAsync()).Entity.Candidates.Single();
        Assert.AreEqual(("The networks", EnumKnowledgeCandidateSource.Extraction, 2, 2, extraction.NoteNumber),
            (candidate.Name, candidate.Source, candidate.Notes, candidate.Folders, candidate.ExtractionNoteNumber), "without the deleted source");
        CollectionAssert.AreEqual(new[] { "Source A", "Source B" }, candidate.Samples.Select(s => s.Topic).ToArray());
        Assert.AreEqual(service.UserIdentityName, candidate.ProposedBy);

        var twice = await service.Knowledge.ProposeCardAsync(new KnowledgeCardProposalDto { ExtractionNoteId = extraction.NoteId, Name = "the networks" });
        Assert.AreEqual(KntKnowledgeCandidateTexts.Proposed("the networks"), twice.ErrorMessage);
        // A person can propose again what was dismissed.
        Assert.IsTrue((await service.Knowledge.DismissCandidateAsync(candidate.Key)).IsValid);
        Assert.IsTrue((await service.Knowledge.ProposeCardAsync(new KnowledgeCardProposalDto { ExtractionNoteId = extraction.NoteId, Name = "The networks" })).IsValid);
        var accepted = await service.Knowledge.AcceptCandidateAsync(new KnowledgeCandidateAcceptDto { Key = candidate.Key, Name = "The networks" });
        Assert.IsTrue(accepted.IsValid, accepted.ErrorMessage);
        CollectionAssert.AreEqual(sources.Select(s => s.NoteId).ToList(), (await service.Knowledge.GetCardsAsync()).Entity.Single().Header.StartNoteIds);
    }

    [TestMethod]
    public async Task OnlyAnExtraction_WithAFreeName_IsProposed()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var note = await fixture.AddNoteAsync("A note", "x");
        var extraction = await AddExtractionAsync(fixture, [(note.NoteId, note.NoteNumber)]);
        Assert.IsTrue((await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = "Networks" })).IsValid);

        Assert.AreEqual(KntKnowledgeCandidateTexts.NotAnExtraction,
            (await fixture.Service.Knowledge.ProposeCardAsync(new KnowledgeCardProposalDto { ExtractionNoteId = note.NoteId, Name = "X" })).ErrorMessage);
        Assert.IsFalse((await fixture.Service.Knowledge.ProposeCardAsync(new KnowledgeCardProposalDto { ExtractionNoteId = extraction.NoteId, Name = "networks" })).IsValid);
        Assert.IsFalse((await fixture.Service.Knowledge.ProposeCardAsync(new KnowledgeCardProposalDto { ExtractionNoteId = extraction.NoteId, Name = " " })).IsValid);
    }

    // A detection as the job does it, without its conditions (the job on, its lease here, once a day).
    private static async Task<KnowledgeDetectionDto> DetectAsync(SemanticIndexFixture fixture)
    {
        var result = new Result();
        var detection = await KntKnowledgeCandidates.DetectAsync(fixture.Service, result, CancellationToken.None);
        Assert.IsTrue(result.IsValid, result.ErrorMessage);
        var kept = await KntKnowledgeCandidates.KeepAsync(fixture.Service, detection, DateTime.Now, result);
        Assert.IsTrue(result.IsValid, result.ErrorMessage);
        return kept;
    }

    // Notes that name a subject, in three folders, two of them with it in their topic.
    internal static async Task<List<NoteDto>> AddSubjectAsync(SemanticIndexFixture fixture, string name, int count)
    {
        Guid?[] folders = [null, await AddFolderAsync(fixture), await AddFolderAsync(fixture)];
        var notes = new List<NoteDto>();
        for (var i = 0; i < count; i++)
            notes.Add(await fixture.AddNoteAsync(i is 3 or 4 ? $"About {name} {i}" : $"Note {i}", $"we read that {name} made it", folders[i % 3]));
        return notes;
    }

    private static async Task<Guid> AddFolderAsync(SemanticIndexFixture fixture)
    {
        var res = await fixture.Service.Folders.SaveAsync(new FolderDto { Name = $"Folder {Guid.NewGuid():N}" });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
        return res.Entity.FolderId;
    }

    private static async Task RelateAsync(SemanticIndexFixture fixture, Guid? typeId, double weight, NoteDto from, NoteDto to)
    {
        var res = await fixture.Service.Repository.TraceNotes.AddAsync(new TraceNoteDto
        {
            TraceNoteId = Guid.NewGuid(), FromId = from.NoteId, ToId = to.NoteId, TraceNoteTypeId = typeId, Weight = weight
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
    }

    private static async Task<NoteDto> AddExtractionAsync(SemanticIndexFixture fixture, IEnumerable<(Guid Id, int Number)> sources)
    {
        var type = await fixture.Service.Repository.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = KntConst.ExtractionTag });
        Assert.IsTrue(type.IsValid, type.ErrorMessage);
        var header = new ExtractionHeaderDto
        {
            Request = "The networks", Sources = sources.Select(s => new ExtractionHeaderSourceDto { NoteId = s.Id, NoteNumber = s.Number, Hash = "h" }).ToList()
        };
        return await fixture.AddNoteAsync("The networks",
            $"<!-- knt-extraction {JsonSerializer.Serialize(header, new JsonSerializerOptions(JsonSerializerDefaults.Web))} -->\nText", noteTypeId: type.Entity.NoteTypeId);
    }
}
