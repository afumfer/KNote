using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The cards of the knowledge base in the tools of the assistant (KNote Atlas, stage 6, 6.1, L1-L5) against a real repository, called by
/// name as the model does: the cards before the notes, the archived ones among them and the empty ones nowhere; what KNote wrote, marked;
/// a card read without its hidden parts and with what changed since it was written; and its text never replaced.
/// </summary>
[TestClass]
public class AssistantKnowledgeToolsTests
{
    private const string Query = "keyboard membrane of the Spectrum";

    private sealed class NoHost : IKNoteAiToolsHost
    {
        public Task<AiNoteDestination> GetNewNoteDestinationAsync() => Task.FromResult<AiNoteDestination>(null!);
        public void OnNoteCreated(IKntService service, NoteExtendedDto note, bool openEditor = true) { }
    }

    private static async Task<SemanticIndexFixture> FixtureAsync(string orm)
    {
        var fixture = await SemanticIndexFixture.CreateAsync(orm);
        fixture.Service.UserIdentityName = (await fixture.Service.Users.GetAsync(fixture.UserId)).Entity.UserName;
        return fixture;
    }

    private static async Task<string> CallAsync(SemanticIndexFixture fixture, string tool, params (string Name, object Value)[] arguments)
    {
        var function = new KNoteAiTools(fixture.Service, new NoHost()).GetTools().OfType<AIFunction>().Single(t => t.Name == tool);
        var result = await function.InvokeAsync(new AIFunctionArguments(arguments.ToDictionary(a => a.Name, a => (object?)a.Value)));
        return result is System.Text.Json.JsonElement json ? json.GetString()! : result?.ToString()!;
    }

    // A card as KNote writes it, without the AI: read (its sources) at that moment.
    private static async Task<NoteDto> AddCardAsync(SemanticIndexFixture fixture, string name, string state, DateTime read, params NoteDto[] sources)
    {
        var created = await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = name });
        Assert.IsTrue(created.IsValid, created.ErrorMessage);
        var note = (await fixture.Service.Notes.GetAsync(created.Entity.NoteId)).Entity;
        note.Description = KnowledgeCard.WithHeader(
            $"## Current state\n\nEl teclado: {Query}.\n\n## Facts\n\n- It breaks (#{sources.FirstOrDefault()?.NoteNumber}). <!-- knt-fact {sources.FirstOrDefault()?.NoteId} -->\n",
            new KnowledgeCardHeaderDto
            {
                Name = name, Date = read.AddMinutes(5), ReadDate = read,
                Sources = sources.Select(s => new ExtractionHeaderSourceDto { NoteId = s.NoteId, NoteNumber = s.NoteNumber }).ToList()
            });
        note.KAttributesDto.Single(a => a.Name == KntConst.KnowledgeStateAttribute).Value = state;
        var saved = await fixture.Service.Notes.SaveAsync(note);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        return saved.Entity;
    }

    private static int At(string text, NoteDto note) => text.IndexOf($"\"NoteNumber\":{note.NoteNumber},", StringComparison.Ordinal);

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheCardsFoundComeBeforeTheNotes_TheArchivedAmongThem_TheEmptyNowhere(string orm)
    {
        using var fixture = await FixtureAsync(orm);
        var note = await fixture.AddNoteAsync("Spectrum repair", Query);
        // Without a knowledge base, the searches answer as before.
        await fixture.RunAsync();
        Assert.IsFalse((await CallAsync(fixture, "find_notes_about", ("text", Query))).Contains(AssistantKnowledgeRules.CardsTitle));
        Assert.IsFalse((await CallAsync(fixture, "search_notes", ("textSearch", "Spectrum"))).Contains("Kind"));

        var card = await AddCardAsync(fixture, "Spectrum keyboard", KntConst.KnowledgeActive, DateTime.Now, note);
        var archived = await AddCardAsync(fixture, "Old Spectrum keyboard", KntConst.KnowledgeArchived, DateTime.Now, note);
        var mentions = await AddCardAsync(fixture, "Amstrad", KntConst.KnowledgeActive, DateTime.Now, note);
        var empty = (await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = "Spectrum keyboard membrane" })).Entity;
        await fixture.RunAsync();

        var byMeaning = await CallAsync(fixture, "find_notes_about", ("text", Query));
        StringAssert.StartsWith(byMeaning, AssistantKnowledgeRules.CardsTitle);
        var notesAt = byMeaning.IndexOf(AssistantKnowledgeRules.NotesTitle, StringComparison.Ordinal);
        Assert.IsTrue(At(byMeaning, card) > 0 && At(byMeaning, card) < notesAt, byMeaning);
        Assert.IsTrue(At(byMeaning, note) > notesAt && At(byMeaning, archived) > notesAt, byMeaning);
        Assert.AreEqual(-1, At(byMeaning, empty), byMeaning);
        StringAssert.Contains(byMeaning, "\"Kind\":\"Knowledge card\",\"Written\":\"");
        StringAssert.Contains(byMeaning, $"\"Kind\":\"{AssistantKnowledgeRules.ArchivedCard}\"");

        // By words, only the cards the search names come first; one that only mentions them is one more note, marked.
        var byWords = await CallAsync(fixture, "search_notes", ("textSearch", "Spectrum"), ("includeContent", true));
        notesAt = byWords.IndexOf(AssistantKnowledgeRules.NotesTitle, StringComparison.Ordinal);
        Assert.IsTrue(At(byWords, card) > 0 && At(byWords, card) < notesAt, byWords);
        Assert.IsTrue(At(byWords, mentions) > notesAt && At(byWords, note) > notesAt && At(byWords, archived) > notesAt, byWords);
        Assert.AreEqual(-1, At(byWords, empty), byWords);

        // A filter that leaves them out, and the list of filter_notes.
        var folder = (await fixture.Service.Folders.SaveAsync(new FolderDto { Name = "Collection", ParentId = fixture.HomeId })).Entity;
        Assert.IsFalse((await CallAsync(fixture, "find_notes_about", ("text", Query), ("folder", folder.Name))).Contains(AssistantKnowledgeRules.CardsTitle));
        StringAssert.Contains(await CallAsync(fixture, "filter_notes", ("folder", KntConst.KnowledgeFolderName)), "\"Kind\":\"Knowledge card\"");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardBehindTheNotesShownComesFirst_ThreeAtMost(string orm)
    {
        using var fixture = await FixtureAsync(orm);
        NoteDto note = null!;
        for (var i = 0; i < 22; i++)
            note = await fixture.AddNoteAsync($"Spectrum {i}", Query);
        var cards = new List<NoteDto>();
        for (var i = 0; i < 4; i++)
            cards.Add(await AddCardAsync(fixture, $"Spectrum card {i}", KntConst.KnowledgeActive, DateTime.Now, note));
        await fixture.RunAsync();

        foreach (var found in new[] { await CallAsync(fixture, "find_notes_about", ("text", Query)), await CallAsync(fixture, "search_notes", ("textSearch", "Spectrum")) })
        {
            var notesAt = found.IndexOf(AssistantKnowledgeRules.NotesTitle, StringComparison.Ordinal);
            StringAssert.StartsWith(found, AssistantKnowledgeRules.CardsTitle);
            Assert.AreEqual(AssistantKnowledgeRules.MaxCardsFirst, cards.Count(c => At(found, c) is var at && at > 0 && at < notesAt), found);
            StringAssert.Contains(found, "... and 3 more");
        }
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardIsReadWithoutItsHiddenParts_AndSaysWhichOfItsNotesChanged(string orm)
    {
        using var fixture = await FixtureAsync(orm);
        var same = await fixture.AddNoteAsync("Spectrum repair", Query);
        var deleted = await fixture.AddNoteAsync("Deleted", Query);
        await Task.Delay(50);
        var read = DateTime.Now;
        await Task.Delay(50);
        var changed = await fixture.AddNoteAsync("Spectrum changed", Query);
        var card = await AddCardAsync(fixture, "Spectrum keyboard", KntConst.KnowledgeActive, read, same, deleted, changed);
        Assert.IsTrue((await fixture.Service.Notes.DeleteAsync(deleted.NoteId)).IsValid);

        var sources = await fixture.Service.Knowledge.GetCardSourcesAsync(card.NoteId);
        Assert.IsTrue(sources.IsValid, sources.ErrorMessage);
        CollectionAssert.AreEqual(new[] { changed.NoteNumber }, sources.Entity.Changed);
        CollectionAssert.AreEqual(new[] { deleted.NoteNumber }, sources.Entity.Deleted);

        var details = await CallAsync(fixture, "get_note_details", ("noteNumber", card.NoteNumber));
        StringAssert.StartsWith(details, $"[Knowledge card written on {read.AddMinutes(5):yyyy-MM-dd} from 3 notes · 1 of them changed since: #{changed.NoteNumber} · " +
            $"1 of them deleted since: #{deleted.NoteNumber}");
        Assert.IsFalse(details.Contains("knt-"), details);
        StringAssert.Contains(details, $"- It breaks (#{same.NoteNumber}).");
        StringAssert.EndsWith(details, AssistantKnowledgeRules.CardGuidance(KnowledgeCard.Info(card), sources.Entity), "what to do with it, the last thing read");

        var plain = await fixture.AddNoteAsync("Teclado", "Añadí la membrana <!-- mine --> ayer.");
        var usual = await CallAsync(fixture, "get_note_details", ("noteNumber", plain.NoteNumber));
        StringAssert.Contains(usual, "Añadí la membrana <!-- mine --> ayer.", "any other note as it is, its accents too");
        Assert.IsFalse((await fixture.Service.Knowledge.GetCardSourcesAsync(plain.NoteId)).IsValid, "not a card");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheTextOfACardIsNeverReplaced_AndItCanBeAddedTo(string orm)
    {
        using var fixture = await FixtureAsync(orm);
        var note = await fixture.AddNoteAsync("Spectrum repair", Query);
        var card = await AddCardAsync(fixture, "Spectrum keyboard", KntConst.KnowledgeActive, DateTime.Now, note);

        var refused = await CallAsync(fixture, AiActionRules.ReplaceNoteText, ("noteNumber", card.NoteNumber), ("content", "All new."));
        StringAssert.StartsWith(refused, "Error: the text of this note is written by KNote");
        StringAssert.Contains(await CallAsync(fixture, AiActionRules.AppendToNote, ("noteNumber", card.NoteNumber), ("content", "More.")), "NOT done yet: Add to #");

        // The executor does not trust what it gets.
        var forged = new AiActionDto
        {
            Kind = AiActionRules.ReplaceNoteText, NoteId = card.NoteId, Content = "Forged", Text = "Forged",
            TextStamp = AiActionRules.TextStamp((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description)
        };
        await new KNoteAiTools(fixture.Service, new NoHost()).ExecuteActionsAsync(new[] { forged });
        Assert.AreEqual(EnumAiActionStatus.Failed, forged.Status);
        StringAssert.Contains(forged.Result, "written by KNote");
        Assert.IsNotNull(KnowledgeCard.ReadHeader((await fixture.Service.Notes.GetAsync(card.NoteId)).Entity.Description));
    }
}
