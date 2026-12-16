using System.Runtime.CompilerServices;
using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.ServicesCommands;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The knowledge base through the Service layer (KNote Atlas, stage 5, 5.3a, K1-K8, K15, K36), with a repository, the fake embedding
/// model and a fake chat model: a card created (its structure, its classes from the profile, only added, its name unique, the catalog);
/// a card written («Write now»: its sources, its facts marked, «People's notes» as it is, its relations @DerivedFrom, noted as KNote's);
/// a card edited by hand only written again with «Rewrite»; an archived one never; and the settings.
/// </summary>
[TestClass]
public class KnowledgeServiceTests
{
    private const string Cpc = "amstrad cpc computer history colour monitor";
    private const string ProfileClasses = "## Knowledge base classes\n\n- Computers\n- Manufacturers\n";
    private static readonly AiProviderRef Provider = new() { Alias = "Fake", Provider = EnumAiProvider.OpenAI, Model = "fake-llm", ApiKey = "k" };

    private static async Task WriteProfileAsync(SemanticIndexFixture fixture, string classes)
    {
        var created = await fixture.Service.AtlasContext.CreateProfileAsync();
        Assert.IsTrue(created.IsValid, created.ErrorMessage);
        var profile = (await fixture.Service.Notes.GetAsync(created.Entity.NoteId)).Entity;
        profile.Description = $"# Profile\n\n{classes}";
        var saved = await fixture.Service.Notes.SaveAsync(profile);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
    }

    private static async Task<List<string>> ClassesListAsync(SemanticIndexFixture fixture)
    {
        var type = (await fixture.Service.NoteTypes.GetAllAsync()).Entity.Single(t => t.Name == KntConst.KnowledgeCardTag);
        var attribute = (await fixture.Service.KAttributes.GetAllAsync(type.NoteTypeId)).Entity
            .Single(a => a.NoteTypeId == type.NoteTypeId && a.Name == KntConst.KnowledgeClassesAttribute);
        Assert.AreEqual(EnumKAttributeDataType.TagsValue, attribute.KAttributeDataType);
        return (await fixture.Service.KAttributes.GetKAttributeTabulatedValuesAsync(attribute.KAttributeId)).Entity
            .OrderBy(v => v.Order).Select(v => v.Value).ToList();
    }

    private static async Task<NoteDto> CreateCardAsync(SemanticIndexFixture fixture, string name, IEnumerable<string>? classes = null, params Guid[] start)
    {
        var created = await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto
        {
            Name = name, Classes = (classes ?? Array.Empty<string>()).ToList(), StartNoteIds = start.ToList()
        });
        Assert.IsTrue(created.IsValid, created.ErrorMessage);
        return created.Entity;
    }

    private static DocumentProcessRequestDto Write(Guid noteId, bool rewrite = false) => new()
    {
        Kind = EnumDocumentProcessKind.KnowledgeCard,
        Language = "English",
        KnowledgeCard = new KnowledgeCardRequestDto { NoteId = noteId, Rewrite = rewrite }
    };

    // The model: notes of each batch; the final text with its parts and a term for the glossary, citing the note given.
    private static FakeModel Model(Func<int> cited, List<string>? requests = null) => new(request =>
    {
        requests?.Add(request);
        return request.StartsWith("Read these notes", StringComparison.Ordinal)
            ? $"- A computer with a green monitor #{cited()}"
            : $"The Amstrad CPC was a home computer (#{cited()}).\n\n## Facts\n\n- It came with a green monitor #{cited()}\n- A fact without a note\n\n" +
              "## Timeline\n\nNone.\n\n## Open questions\n\n- What it cost.\n\n## Contradictions\n\nNone.\n\n" +
              $"## Glossary terms\n\n- CPC | The home computer of Amstrad | | (#{cited()})";
    });

    private static async Task<KnowledgeCardInfoDto> CardAsync(SemanticIndexFixture fixture, Guid noteId) =>
        (await fixture.Service.Knowledge.GetCardsAsync()).Entity.Single(c => c.NoteId == noteId);

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardCreated_ItsClassesFromTheProfile_OnlyAdded_ItsNameUnique_AndTheCatalog(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var direct = await fixture.AddNoteAsync("CPC history", Cpc);

        await WriteProfileAsync(fixture, ProfileClasses);
        Assert.IsEmpty((await fixture.Service.Knowledge.GetCardsAsync()).Entity);
        Assert.IsFalse((await fixture.Service.NoteTypes.GetAllAsync()).Entity.Any(t => t.Name == KntConst.KnowledgeCardTag), "reading creates nothing");

        var note = await CreateCardAsync(fixture, " Amstrad  CPC ", new[] { "computers", "Board games" }, direct.NoteId, Guid.NewGuid());

        var card = await CardAsync(fixture, note.NoteId);
        Assert.AreEqual("Amstrad CPC", card.Name);
        CollectionAssert.AreEqual(new[] { "Computers", "Board games" }, card.Classes, "as the profile writes them");
        Assert.AreEqual(KntConst.KnowledgeActive, card.State);
        Assert.IsFalse(card.EditedByHand);
        Assert.IsFalse(card.IsWritten);
        CollectionAssert.AreEqual(new[] { direct.NoteId }, card.Header.StartNoteIds, "only the notes that exist");
        CollectionAssert.AreEqual(new[] { "Computers", "Manufacturers", "Board games" }, await ClassesListAsync(fixture));
        var folder = (await fixture.Service.Folders.GetAllAsync()).Entity.Single(f => f.Name == KntConst.KnowledgeFolderName);
        Assert.AreEqual(folder.FolderId, (await fixture.Service.Notes.GetAsync(note.NoteId)).Entity.FolderId);

        var duplicate = await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = "AMSTRAD cpc" });
        Assert.IsFalse(duplicate.IsValid);
        StringAssert.Contains(duplicate.ErrorMessage, $"#{note.NoteNumber}");

        // The profile saved with a class more and one less: the list only grows.
        await WriteProfileAsync(fixture, "## Knowledge base classes\n\n- People\n- Computers\n");
        CollectionAssert.AreEqual(new[] { "Computers", "Manufacturers", "Board games", "People" }, await ClassesListAsync(fixture));

        // The filter of the notes by one of its classes.
        var classesId = (await fixture.Service.Notes.GetAsync(note.NoteId)).Entity.KAttributesDto.Single(a => a.Name == KntConst.KnowledgeClassesAttribute).KAttributeId;
        var found = await fixture.Service.Notes.GetFilterAsync(new NotesFilterDto { AttributesFilter = { new AtrFilterDto { AtrId = classesId, Value = "Board games" } } });
        CollectionAssert.AreEqual(new[] { note.NoteId }, found.Entity.Select(n => n.NoteId).ToList());

        var catalog = (await fixture.Service.Notes.GetFilterAsync(new NotesFilterDto { Topic = KntConst.KnowledgeCatalogTopic })).Entity.Single();
        var catalogText = (await fixture.Service.Notes.GetAsync(catalog.NoteId)).Entity.Description;
        StringAssert.Contains(catalogText, $"| #{note.NoteNumber} Amstrad CPC | 0 | not yet |");
        StringAssert.Contains(catalogText, "## Board games");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardWritten_ItsFactsWithTheirNotes_PeoplesNotesAsTheyAre_AndNotedAsKNotes(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var direct = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}. It came with a green monitor.");
        var garden = await fixture.AddNoteAsync("Garden", "Planted tomatoes and lettuce.");
        await fixture.RunAsync();
        var note = await CreateCardAsync(fixture, "Amstrad CPC");
        var people = "## People's notes\r\n\r\nI had one in 1986.\r\n";
        var card = (await fixture.Service.Notes.GetAsync(note.NoteId)).Entity;
        card.Description = card.Description[..card.Description.IndexOf("## People's notes", StringComparison.Ordinal)] + people;
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(card)).IsValid);
        Assert.IsFalse((await CardAsync(fixture, note.NoteId)).EditedByHand, "People's notes is of the people");
        var requests = new List<string>();

        var estimate = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Write(note.NoteId));
        var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => Model(() => direct.NoteNumber, requests), Provider, Write(note.NoteId));

        Assert.IsTrue(estimate.IsValid, estimate.ErrorMessage);
        Assert.AreEqual("CPC", (await fixture.Service.AtlasContext.GetGlossaryProposalsAsync()).Entity.Single().Term, "proposed for the glossary");
        Assert.IsTrue(estimate.Entity.Notes >= 1);
        Assert.IsTrue(result.IsValid, result.ErrorMessage);
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, result.Entity.Phase);
        Assert.AreEqual(note.NoteId, result.Entity.NoteId);
        StringAssert.Contains(requests.Last(), "I had one in 1986.", "the AI reads «People's notes»");
        StringAssert.EndsWith(requests.Last(), "Write it in English.");

        var written = (await fixture.Service.Notes.GetExtendedAsync(note.NoteId)).Entity;
        StringAssert.EndsWith(written.Description, people);
        StringAssert.Contains(written.Description, $"- It came with a green monitor (#{direct.NoteNumber}) <!-- knt-fact {direct.NoteId} -->");
        Assert.IsFalse(written.Description.Contains("A fact without a note"));
        StringAssert.Contains(written.Description, "- What it cost.");
        Assert.AreEqual("Amstrad CPC", written.Topic);
        var info = await CardAsync(fixture, note.NoteId);
        Assert.IsTrue(info.IsWritten);
        Assert.IsFalse(info.EditedByHand);
        CollectionAssert.Contains(info.Header.Sources.Select(s => s.NoteId).ToList(), direct.NoteId);
        CollectionAssert.DoesNotContain(info.Header.Sources.Select(s => s.NoteId).ToList(), garden.NoteId);
        var derivedFrom = (await fixture.Service.TraceNoteTypes.GetAllAsync()).Entity.Single(t => t.Name == KntConst.DerivedFromTraceNoteType);
        CollectionAssert.Contains(written.TraceNotesTo.Where(t => t.TraceNoteTypeId == derivedFrom.TraceNoteTypeId).Select(t => t.ToId).ToList(), direct.NoteId);
        var rows = (await fixture.Service.Repository.History.GetEntityHistoryAsync(HistoryEntities.Note, note.NoteId)).Entity;
        Assert.AreEqual(nameof(EnumHistoryOrigin.KNote), rows.OrderByDescending(r => r.LastDateTime).First().Origin);
        Assert.IsTrue(written.Description.Contains("\r\n") && !written.Description.Replace("\r\n", "").Contains('\n'), "CR LF");

        // Nothing changed: «Write now» writes nothing; «Rewrite» writes it again, the same note, «People's notes» as it is.
        var upToDate = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => Model(() => direct.NoteNumber), Provider, Write(note.NoteId));
        Assert.AreEqual(EnumDocumentProcessPhase.Failed, upToDate.Entity.Phase);
        StringAssert.Contains(upToDate.Entity.Message, "is up to date");
        var again = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => Model(() => direct.NoteNumber), Provider, Write(note.NoteId, rewrite: true));
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, again.Entity.Phase, again.Entity.Message);
        StringAssert.EndsWith((await fixture.Service.Notes.GetAsync(note.NoteId)).Entity.Description, people);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardEditedByHand_OnlyWrittenAgainWithRewrite_AndAnArchivedOneNever(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var direct = await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var note = await CreateCardAsync(fixture, "Amstrad CPC");
        var card = (await fixture.Service.Notes.GetAsync(note.NoteId)).Entity;
        card.Description = card.Description.Replace(KnowledgeCard.NotWrittenYet + "\r\n\r\n## Facts", "A person wrote this.\r\n\r\n## Facts");
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(card)).IsValid);
        Assert.IsTrue((await CardAsync(fixture, note.NoteId)).EditedByHand);
        var calls = 0;
        var model = new FakeModel(request => { calls++; return Model(() => direct.NoteNumber).Answer(request); });

        var refused = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Write(note.NoteId));

        Assert.AreEqual(EnumDocumentProcessPhase.Failed, refused.Entity.Phase);
        Assert.AreEqual(KntKnowledgeTexts.EditedByHand("Amstrad CPC"), refused.Entity.Message);
        Assert.AreEqual(0, calls, "no call to the model");
        StringAssert.Contains((await fixture.Service.Notes.GetAsync(note.NoteId)).Entity.Description, "A person wrote this.");

        var rewritten = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Write(note.NoteId, rewrite: true));
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, rewritten.Entity.Phase, rewritten.Entity.Message);
        Assert.IsFalse((await CardAsync(fixture, note.NoteId)).EditedByHand);

        // Archived: not written.
        card = (await fixture.Service.Notes.GetAsync(note.NoteId)).Entity;
        card.KAttributesDto.Single(a => a.Name == KntConst.KnowledgeStateAttribute).Value = KntConst.KnowledgeArchived;
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(card)).IsValid);
        var archived = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Write(note.NoteId, rewrite: true));
        Assert.AreEqual(KntKnowledgeTexts.Archived("Amstrad CPC"), archived.Entity.Message);

        var other = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Write(direct.NoteId));
        Assert.AreEqual(KntKnowledgeTexts.NotACard, other.Entity.Message);
    }

    // A call cut by the HttpClient's timeout (a TaskCanceledException, nobody canceled): the card fails and is not touched. It escaped as
    // an exception before (found by KnowledgeCardMeasure with a model of 35B).
    [TestMethod]
    public async Task ACallCutByTheTimeout_TheCardFails_AndIsNotTouched()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await fixture.AddNoteAsync("CPC history", $"The Amstrad CPC: {Cpc}.");
        await fixture.RunAsync();
        var note = await CreateCardAsync(fixture, "Amstrad CPC");
        var before = (await fixture.Service.Notes.GetAsync(note.NoteId)).Entity.Description;
        var model = new FakeModel(_ => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing.",
            new TimeoutException()));

        var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Write(note.NoteId));

        Assert.AreEqual(EnumDocumentProcessPhase.Failed, result.Entity.Phase);
        StringAssert.Contains(result.Entity.Message, "Timeout");
        Assert.AreEqual(before, (await fixture.Service.Notes.GetAsync(note.NoteId)).Entity.Description);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheSettings_TheDefaults_SavedValidated_AndNoted(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);

        var defaults = (await fixture.Service.Knowledge.GetSettingsAsync()).Entity;
        Assert.AreEqual((null, KnowledgeSettingsDto.DefaultWords, KnowledgeSettingsDto.MaxSourcesLimit), (defaults.Language, defaults.Words, defaults.MaxSources));

        Assert.IsFalse((await fixture.Service.Knowledge.SaveSettingsAsync(new KnowledgeSettingsDto { Words = 50, MaxSources = 40 })).IsValid);
        var saved = await fixture.Service.Knowledge.SaveSettingsAsync(new KnowledgeSettingsDto { Language = " Spanish ", Words = 900, MaxSources = 10 });

        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        var read = (await fixture.Service.Knowledge.GetSettingsAsync()).Entity;
        Assert.AreEqual(("Spanish", 900, 10), (read.Language, read.Words, read.MaxSources));
        var rows = (await fixture.Service.Repository.History.GetEntityHistoryAsync(HistoryEntities.SystemValue,
            HistoryRules.SettingId(KntConst.AiScope, KntConst.AiKnowledgeSettingsKey))).Entity;
        StringAssert.Contains(rows.Single().RegistryMessage, "900");
    }

    // Answers by what it is asked (the last user message).
    private sealed class FakeModel(Func<string, string> answer) : IChatClient
    {
        public string Answer(string request) => answer(request);

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The cards stream.");

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var request = messages.Last(m => m.Role == ChatRole.User).Text;
            await Task.Yield();
            var text = answer(request);
            cancellationToken.ThrowIfCancellationRequested();
            yield return new ChatResponseUpdate(ChatRole.Assistant, text);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
