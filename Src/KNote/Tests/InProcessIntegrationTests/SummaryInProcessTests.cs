using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Server.Ai;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace KNote.Tests.InProcessIntegrationTests;

/// <summary>
/// api/summaries (KNote Atlas, stage 2, 2.1a): the summary of a long document of a note, by someone who edits notes and not by a
/// guest; its estimate; a run of the Server's queue of the user who asks, with its progress until the new note; an unknown model.
/// The model is a ScriptedAiChatClientProvider.
/// </summary>
[TestClass]
public class SummaryInProcessTests
{
    private const string Password = "InProcess-Summary-Password-1!";

    private static KNoteWebApplicationFactory _factory = null!;
    private static HttpClient _admin = null!;
    private static readonly ScriptedAiChatClientProvider _chatClients = new();
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    [ClassInitialize]
    public static async Task ClassInitialize(TestContext context)
    {
        (_factory, _admin) = await InProcessTestHost.CreateAuthenticatedClientAsync(factory =>
        {
            factory.AppConfiguration["RateLimits:SignInPerMinute"] = "1000";
            factory.AppConfiguration["ai:providers:0:alias"] = "Fake provider";
            factory.AppConfiguration["ai:providers:0:provider"] = EnumAiProvider.OpenAI;
            factory.AppConfiguration["ai:providers:0:model"] = "fake-model";
            factory.AppConfiguration["ai:providers:0:apiKey"] = "test-key";
            factory.TestServices = services => services.AddSingleton<IAiChatClientProvider>(_chatClients);
        });
    }

    [ClassCleanup]
    public static async Task ClassCleanup()
    {
        _admin.Dispose();
        await _factory.DisposeAsync();
    }

    [TestMethod]
    public async Task ADocument_IsSummarizedInANewNote_BySomeoneWhoEditsNotes()
    {
        var (noteId, documentId) = await AddDocumentAsync();
        _chatClients.Script = () => Enumerable.Range(0, 20).Select(_ => new List<ChatResponseUpdate> { new(ChatRole.Assistant, "The manual of the Sinclair QL.") }).ToList();
        var (staff, staffName) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        var (guest, _) = await NewClientAsync(nameof(EnumRoles.Guest));
        using var __ = guest;
        var request = new DocumentProcessRequestDto { ResourceId = documentId, Language = "English", Length = EnumSummaryLength.Short };

        var forbidden = await guest.PostAsJsonAsync("api/summaries/documents", request);
        var estimate = await staff.PostAsJsonAsync("api/summaries/documents/estimate", request);
        var started = await staff.PostAsJsonAsync("api/summaries/documents", request);

        Assert.AreEqual(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var estimateBody = await estimate.Content.ReadAsStringAsync();
        Assert.IsTrue(estimate.IsSuccessStatusCode, estimateBody);
        var estimated = JsonSerializer.Deserialize<Result<DocumentProcessEstimateDto>>(estimateBody, _json)!.Entity;
        Assert.AreEqual(1, estimated.Pages);
        Assert.AreEqual(2, estimated.Calls, "a batch and the final call");
        Assert.IsTrue(estimated.IsPaid);
        Assert.AreEqual(32_000, estimated.ContextTokens);
        Assert.IsTrue(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());

        DocumentProcessProgressDto? progress = null;
        for (var i = 0; i < 200 && progress?.IsFinished != true; i++)
        {
            await Task.Delay(50);
            progress = await LastRunAsync(staff);
        }
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, progress!.Phase, progress.Message);
        Assert.AreEqual(staffName, progress.RequestedBy);
        Assert.AreEqual(0, _chatClients.LastTools.Count, "No tools.");
        Assert.IsNull(await LastRunAsync(_admin),
            "each user sees their own");

        using var service = _factory.CreateServiceForRepository(0);
        var summary = (await service.Notes.GetExtendedAsync(progress.NoteId!.Value)).Entity;
        Assert.AreEqual(KntConst.SummaryTag, summary.NoteTypeDto.Name);
        Assert.AreEqual(noteId, summary.TraceNotesTo.Single().ToId);
        StringAssert.EndsWith(summary.Description, "The manual of the Sinclair QL.");
    }

    // 2.2 (D3): the noise policy of the session's repository: anyone reads it and its recount; only ProjectManager and Admin keep it.
    [TestMethod]
    public async Task TheNoisePolicy_IsReadByAnyone_AndKeptByWhoIsResponsible()
    {
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        using var service = _factory.CreateServiceForRepository(0);
        var type = await service.NoteTypes.SaveAsync(new NoteTypeDto { Name = $"Noise {Guid.NewGuid():N}"[..20] });
        Assert.IsTrue(type.IsValid, type.ErrorMessage);
        var policy = new NoisePolicyDto { ExcludedNoteTypeIds = { type.Entity.NoteTypeId } };

        var refused = await staff.PostAsJsonAsync("api/summaries/noise-policy", policy);
        var saved = await _admin.PostAsJsonAsync("api/summaries/noise-policy", policy);
        var read = await staff.GetFromJsonAsync<Result<NoisePolicyDto>>("api/summaries/noise-policy", _json);
        var count = await staff.PostAsJsonAsync("api/summaries/noise-policy/count", policy);

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.IsTrue(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        CollectionAssert.Contains(read!.Entity.ExcludedNoteTypeIds, type.Entity.NoteTypeId);
        var countBody = await count.Content.ReadAsStringAsync();
        Assert.IsTrue(count.IsSuccessStatusCode, countBody);
        var counted = JsonSerializer.Deserialize<Result<NoiseCountDto>>(countBody, _json)!.Entity;
        Assert.IsGreaterThan(0, counted.Notes);
    }

    // 3b.4 (B16, B20): the scheduled summaries of the session's repository, read and kept by who is responsible (they carry email
    // addresses), validated; «Run now» marks one and says why it is not made at once (here, the repository has no recommended LLM).
    [TestMethod]
    public async Task TheScheduledSummaries_AreForWhoIsResponsible_AndRunNowSaysWhy()
    {
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        var schedule = new ScheduledSummaryDto { Name = $"Week {Guid.NewGuid():N}"[..20], EmailAddresses = { "ana@example.com" } };

        var refusedRead = await staff.GetAsync("api/summaries/schedules");
        var refusedSave = await staff.PutAsJsonAsync("api/summaries/schedules", new ScheduledSummariesDto { Schedules = { schedule } });
        var wrong = await _admin.PutAsJsonAsync("api/summaries/schedules",
            new ScheduledSummariesDto { Schedules = { new ScheduledSummaryDto { Name = "Bad", EmailAddresses = { "not an address" } } } });
        var saved = await _admin.PutAsJsonAsync("api/summaries/schedules", new ScheduledSummariesDto { Schedules = { schedule } });
        var read = await _admin.GetFromJsonAsync<Result<ScheduledSummariesInfoDto>>("api/summaries/schedules", _json);
        var id = read!.Entity.Schedules.Single().ScheduleId;
        var run = await _admin.PostAsync($"api/summaries/schedules/{id}/run", null);
        var refusedRun = await staff.PostAsync($"api/summaries/schedules/{id}/run", null);

        Assert.AreEqual(HttpStatusCode.Forbidden, refusedRead.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, refusedSave.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, refusedRun.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        StringAssert.Contains(JsonSerializer.Deserialize<Result<ScheduledSummariesDto>>(await wrong.Content.ReadAsStringAsync(), _json)!.ErrorMessage,
            "not valid email address");
        Assert.IsTrue(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        CollectionAssert.AreEqual(new[] { "ana@example.com" }, read.Entity.Schedules.Single().EmailAddresses);
        var runBody = await run.Content.ReadAsStringAsync();
        Assert.IsTrue(run.IsSuccessStatusCode, runBody);
        StringAssert.StartsWith(JsonSerializer.Deserialize<Result<string>>(runBody, _json)!.Entity, JobTexts.NoRecommendedLlm);
        var after = await _admin.GetFromJsonAsync<Result<ScheduledSummariesInfoDto>>("api/summaries/schedules", _json);
        Assert.IsTrue(after!.Entity.States.Single().RunNowRequested);

        Assert.IsTrue((await _admin.PutAsJsonAsync("api/summaries/schedules", new ScheduledSummariesDto())).IsSuccessStatusCode);
    }

    // 2.3 (CU-15): the selection of a summary and the corrections of «Review selection», for a Staff; not for a Guest.
    [TestMethod]
    public async Task TheSelection_AndItsCorrections_AreForAStaff()
    {
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        var (guest, _) = await NewClientAsync(nameof(EnumRoles.Guest));
        using var __ = guest;
        using var service = _factory.CreateServiceForRepository(0);
        var note = (await service.Notes.NewAsync()).Entity;
        note.Topic = $"Selection {Guid.NewGuid():N}";
        note.Description = string.Join(" ", Enumerable.Range(1, 60).Select(i => $"word{i}"));
        note.FolderId = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        var saved = await service.Notes.SaveAsync(note);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        note = saved.Entity;
        var request = new NoteSelectionRequestDto { From = DateTime.Today, To = DateTime.Today };

        var refused = await guest.PostAsJsonAsync("api/summaries/selection", request);
        var answer = await staff.PostAsJsonAsync("api/summaries/selection", request);
        var corrected = await staff.PostAsJsonAsync("api/summaries/relevance/corrections", new RelevanceCorrectionsSaveDto
        {
            Changes = { new RelevanceCorrectionChangeDto { NoteId = note.NoteId, Decision = EnumSelectionDecision.Out } }
        });
        var again = await staff.PostAsJsonAsync("api/summaries/selection", request);

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        var body = await answer.Content.ReadAsStringAsync();
        Assert.IsTrue(answer.IsSuccessStatusCode, body);
        Assert.AreEqual(EnumSelectionDecision.In, JsonSerializer.Deserialize<Result<NoteSelectionResultDto>>(body, _json)!.Entity.Notes.Single(n => n.NoteId == note.NoteId).Decision);
        Assert.IsTrue(corrected.IsSuccessStatusCode, await corrected.Content.ReadAsStringAsync());
        var corrections = JsonSerializer.Deserialize<Result<NoteSelectionResultDto>>(await again.Content.ReadAsStringAsync(), _json)!.Entity;
        Assert.AreEqual(EnumSelectionSource.Correction, corrections.Notes.Single(n => n.NoteId == note.NoteId).Source);
    }

    // 2.5 (CU-16, CU-17): a period summary in the queue of the Server, as the summary of a document: estimated, made and kept in
    // a new note of «KNote Summary».
    [TestMethod]
    public async Task APeriodSummary_IsMadeInTheQueue_AndKeptInANewNote()
    {
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        using var service = _factory.CreateServiceForRepository(0);
        var note = (await service.Notes.NewAsync()).Entity;
        note.Topic = $"Period {Guid.NewGuid():N}";
        note.Description = string.Join(" ", Enumerable.Range(1, 60).Select(i => $"word{i}"));
        note.FolderId = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        Assert.IsTrue((await service.Notes.SaveAsync(note)).IsValid);
        _chatClients.Script = () => Enumerable.Range(0, 40).Select(_ => new List<ChatResponseUpdate> { new(ChatRole.Assistant, "The week in short.") }).ToList();
        var request = new DocumentProcessRequestDto
        {
            Kind = EnumDocumentProcessKind.PeriodSummary, Language = "English",
            Period = new PeriodSummaryRequestDto { Subject = "Week in short", Words = 200, Selection = new NoteSelectionRequestDto { From = DateTime.Today, To = DateTime.Today } }
        };

        var estimate = await staff.PostAsJsonAsync("api/summaries/documents/estimate", request);
        var started = await staff.PostAsJsonAsync("api/summaries/documents", request);

        var estimateBody = await estimate.Content.ReadAsStringAsync();
        Assert.IsTrue(estimate.IsSuccessStatusCode, estimateBody);
        Assert.IsGreaterThan(0, JsonSerializer.Deserialize<Result<DocumentProcessEstimateDto>>(estimateBody, _json)!.Entity.Notes);
        Assert.IsTrue(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
        DocumentProcessProgressDto? progress = null;
        for (var i = 0; i < 200 && progress?.IsFinished != true; i++)
        {
            await Task.Delay(50);
            progress = await LastRunAsync(staff);
        }
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, progress!.Phase, progress.Message);
        Assert.AreEqual(EnumDocumentProcessKind.PeriodSummary, progress.Kind);
        Assert.AreEqual("Week in short", progress.FileName);

        var summary = (await service.Notes.GetExtendedAsync(progress.NoteId!.Value)).Entity;
        Assert.AreEqual(KntConst.SummaryTag, summary.NoteTypeDto.Name);
        Assert.AreEqual("Week in short", summary.Topic);
        StringAssert.Contains(summary.Description, "## Executive summary\r\n\r\nThe week in short.");
        StringAssert.Contains(summary.Description, "## What happened\r\n\r\n### Home\r\n\r\nThe week in short.");
        CollectionAssert.Contains(summary.TraceNotesTo.Select(r => r.ToId).ToList(), note.NoteId, "related with the note it comes from (D17)");
    }

    // Stage 5 (5.1b, K32): an extraction of knowledge in the queue of the Server, by a Staff and not by a guest: estimated (its concepts
    // asked to the AI), made and kept in a new note @KNoteExtraction. Without a semantic index, by words.
    [TestMethod]
    public async Task AnExtraction_IsMadeInTheQueue_AndKeptInANewNote_ByAStaff()
    {
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        var (guest, _) = await NewClientAsync(nameof(EnumRoles.Guest));
        using var __ = guest;
        using var service = _factory.CreateServiceForRepository(0);
        var word = $"Zx{Guid.NewGuid():N}"[..14];
        var note = (await service.Notes.NewAsync()).Entity;
        note.Topic = $"About {word}";
        note.Description = $"The {word} was a computer with a rubber keyboard.";
        note.FolderId = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        var saved = await service.Notes.SaveAsync(note);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        // Each client: the concepts first, then the notes of the batch and the final text.
        _chatClients.Script = () => new[] { $"Concept: The computer\nSearch: a computer with a keyboard\nKeywords: {word}" }
            .Concat(Enumerable.Repeat($"It had a rubber keyboard (#{saved.Entity.NoteNumber}).", 10))
            .Select(text => new List<ChatResponseUpdate> { new(ChatRole.Assistant, text) }).ToList();
        var request = new DocumentProcessRequestDto
        {
            Kind = EnumDocumentProcessKind.Extraction, Language = "English",
            Extraction = new ExtractionRequestDto { Request = $"What was the {word}?", Words = 300 }
        };

        var forbidden = await guest.PostAsJsonAsync("api/summaries/documents", request);
        var noRequest = await staff.PostAsJsonAsync("api/summaries/documents/estimate",
            new DocumentProcessRequestDto { Kind = EnumDocumentProcessKind.Extraction });
        var estimate = await staff.PostAsJsonAsync("api/summaries/documents/estimate", request);
        var started = await staff.PostAsJsonAsync("api/summaries/documents", request);

        Assert.AreEqual(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, noRequest.StatusCode);
        StringAssert.Contains(await noRequest.Content.ReadAsStringAsync(), "The request of the extraction is required.");
        var estimateBody = await estimate.Content.ReadAsStringAsync();
        Assert.IsTrue(estimate.IsSuccessStatusCode, estimateBody);
        var estimated = JsonSerializer.Deserialize<Result<DocumentProcessEstimateDto>>(estimateBody, _json)!.Entity;
        Assert.AreEqual("The computer", estimated.Extraction.Concepts.Single().Name);
        Assert.AreEqual(1, estimated.Notes);
        Assert.AreEqual(saved.Entity.NoteId, estimated.Extraction.Sources.Single(s => s.Included).NoteId);
        Assert.IsTrue(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
        DocumentProcessProgressDto? progress = null;
        for (var i = 0; i < 200 && progress?.IsFinished != true; i++)
        {
            await Task.Delay(50);
            progress = await LastRunAsync(staff);
        }
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, progress!.Phase, progress.Message);
        Assert.AreEqual(EnumDocumentProcessKind.Extraction, progress.Kind);
        Assert.AreEqual($"What was the {word}?", progress.FileName);

        var extraction = (await service.Notes.GetExtendedAsync(progress.NoteId!.Value)).Entity;
        Assert.AreEqual(KntConst.ExtractionTag, extraction.NoteTypeDto.Name);
        StringAssert.Contains(extraction.Description, $"It had a rubber keyboard (#{saved.Entity.NoteNumber}).");
        CollectionAssert.Contains(extraction.TraceNotesTo.Select(r => r.ToId).ToList(), saved.Entity.NoteId, "related with the note it comes from");

        // 5.2b (K31, K35): the saved extractions, for a Staff; «Update» is a run of the same queue, in the same note.
        var refusedList = await guest.GetAsync("api/summaries/extractions");
        var list = await staff.GetFromJsonAsync<Result<List<SavedExtractionDto>>>("api/summaries/extractions", _json);

        Assert.AreEqual(HttpStatusCode.Forbidden, refusedList.StatusCode);
        var listed = list!.Entity.Single(e => e.NoteId == extraction.NoteId);
        Assert.IsTrue(listed.IsAsWritten && listed.CanUpdate);
        Assert.AreEqual("The computer", listed.Header!.Concepts!.Single().Name);
        var update = await staff.PostAsJsonAsync("api/summaries/documents", ExtractionSectionRules.UpdateRequest(listed, null));
        Assert.IsTrue(update.IsSuccessStatusCode, await update.Content.ReadAsStringAsync());
        var updateJob = JsonSerializer.Deserialize<Result<DocumentProcessProgressDto>>(await update.Content.ReadAsStringAsync(), _json)!.Entity.JobId;
        for (var i = 0; i < 200 && (progress?.JobId != updateJob || progress?.IsFinished != true); i++)
        {
            await Task.Delay(50);
            progress = await LastRunAsync(staff);
        }
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, progress!.Phase, progress.Message);
        Assert.AreEqual(extraction.NoteId, progress.NoteId, "the same note: nobody changed it");
        StringAssert.Contains((await service.Notes.GetAsync(extraction.NoteId)).Entity.Description, "## Changes since ");
    }

    // Stage 5 (5.3a, K1, K15, K36): the knowledge base. A ProjectManager creates a card (api/knowledge) and writes it in the queue of the
    // Server (Kind KnowledgeCard), not a Staff; anyone with a session reads the cards and the settings. Without a semantic index, by words.
    [TestMethod]
    public async Task ACard_IsCreatedAndWrittenInTheQueue_ByWhoIsResponsible()
    {
        var (manager, _) = await NewClientAsync(nameof(EnumRoles.ProjectManager));
        using var _ = manager;
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var __ = staff;
        var (guest, _) = await NewClientAsync(nameof(EnumRoles.Guest));
        using var ___ = guest;
        using var service = _factory.CreateServiceForRepository(0);
        var word = $"Qd{Guid.NewGuid():N}"[..14];
        var note = (await service.Notes.NewAsync()).Entity;
        note.Topic = $"About {word}";
        note.Description = $"The {word} was the operating system of a computer.";
        note.FolderId = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        var saved = await service.Notes.SaveAsync(note);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        _chatClients.Script = () => new[] { $"- An operating system #{saved.Entity.NoteNumber}" }
            .Concat(Enumerable.Repeat($"It was an operating system (#{saved.Entity.NoteNumber}).\n\n## Facts\n\n- An operating system #{saved.Entity.NoteNumber}", 10))
            .Select(text => new List<ChatResponseUpdate> { new(ChatRole.Assistant, text) }).ToList();
        var card = new KnowledgeCardNewDto { Name = word, Classes = { "Software" } };

        var refusedCreate = await staff.PostAsJsonAsync("api/knowledge/cards", card);
        var created = await manager.PostAsJsonAsync("api/knowledge/cards", card);
        var refusedSettings = await staff.PutAsJsonAsync("api/knowledge/settings", new KnowledgeSettingsDto { Words = 300, MaxSources = 10 });
        var settings = await guest.GetFromJsonAsync<Result<KnowledgeSettingsDto>>("api/knowledge/settings", _json);

        Assert.AreEqual(HttpStatusCode.Forbidden, refusedCreate.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, refusedSettings.StatusCode);
        Assert.AreEqual(KnowledgeSettingsDto.DefaultWords, settings!.Entity.Words);
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.IsTrue(created.IsSuccessStatusCode, createdBody);
        var cardId = JsonSerializer.Deserialize<Result<NoteDto>>(createdBody, _json)!.Entity.NoteId;
        var cards = await guest.GetFromJsonAsync<Result<List<KnowledgeCardInfoDto>>>("api/knowledge/cards", _json);
        Assert.AreEqual("Software", cards!.Entity.Single(c => c.NoteId == cardId).Classes.Single());

        var write = new DocumentProcessRequestDto
        {
            Kind = EnumDocumentProcessKind.KnowledgeCard, Language = "English", KnowledgeCard = new KnowledgeCardRequestDto { NoteId = cardId }
        };
        var refusedWrite = await staff.PostAsJsonAsync("api/summaries/documents/estimate", write);
        var started = await manager.PostAsJsonAsync("api/summaries/documents", write);

        Assert.IsFalse(refusedWrite.IsSuccessStatusCode, "the command is of a ProjectManager");
        Assert.IsTrue(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
        DocumentProcessProgressDto? progress = null;
        for (var i = 0; i < 200 && progress?.IsFinished != true; i++)
        {
            await Task.Delay(50);
            progress = await LastRunAsync(manager);
        }
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, progress!.Phase, progress.Message);
        Assert.AreEqual(EnumDocumentProcessKind.KnowledgeCard, progress.Kind);
        Assert.AreEqual(cardId, progress.NoteId, "the card itself");
        var written = (await service.Notes.GetAsync(cardId)).Entity.Description;
        StringAssert.Contains(written, $"- An operating system (#{saved.Entity.NoteNumber}) <!-- knt-fact {saved.Entity.NoteId} -->");
        StringAssert.Contains(written, KnowledgeCard.PeopleNotesHeading);
    }

    // 5.4a: the section «Knowledge base». Anyone with a session reads it (the cards, the classes, the catalog) and «To review»; a
    // ProjectManager creates a card with notes to start from by their numbers, archives, reactivates and keeps it, not a Staff.
    [TestMethod]
    public async Task TheKnowledgeBase_ItsSectionAndItsActions_ByWhoIsResponsible()
    {
        var (manager, _) = await NewClientAsync(nameof(EnumRoles.ProjectManager));
        using var _ = manager;
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var __ = staff;
        var (guest, _) = await NewClientAsync(nameof(EnumRoles.Guest));
        using var ___ = guest;
        using var service = _factory.CreateServiceForRepository(0);
        var word = $"Kb{Guid.NewGuid():N}"[..14];
        var note = (await service.Notes.NewAsync()).Entity;
        note.Topic = $"About {word}";
        note.Description = $"The {word} was a network.";
        note.FolderId = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        var saved = await service.Notes.SaveAsync(note);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);

        var wrongStart = await manager.PostAsJsonAsync("api/knowledge/cards", new KnowledgeCardNewDto { Name = word, StartNoteNumbers = { 999999 } });
        var created = await manager.PostAsJsonAsync("api/knowledge/cards",
            new KnowledgeCardNewDto { Name = word, Classes = { "Networks" }, StartNoteNumbers = { saved.Entity.NoteNumber } });

        Assert.AreEqual(HttpStatusCode.BadRequest, wrongStart.StatusCode);
        StringAssert.Contains(await wrongStart.Content.ReadAsStringAsync(), "#999999");
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.IsTrue(created.IsSuccessStatusCode, createdBody);
        var cardId = JsonSerializer.Deserialize<Result<NoteDto>>(createdBody, _json)!.Entity.NoteId;
        var knowledgeBase = (await guest.GetFromJsonAsync<Result<KnowledgeBaseDto>>("api/knowledge/base", _json))!.Entity;
        var card = knowledgeBase.Cards.Single(c => c.NoteId == cardId);
        CollectionAssert.AreEqual(new[] { saved.Entity.NoteId }, card.Header!.StartNoteIds);
        Assert.IsNotNull(knowledgeBase.CatalogNoteNumber, "the catalog, written with the first card");
        Assert.IsNotNull(knowledgeBase.Settings);

        var refusedArchive = await staff.PostAsync($"api/knowledge/cards/{cardId}/archive", null);
        var archived = await manager.PostAsync($"api/knowledge/cards/{cardId}/archive", null);
        var afterArchive = (await guest.GetFromJsonAsync<Result<KnowledgeBaseDto>>("api/knowledge/base", _json))!.Entity;
        var reactivated = await manager.PostAsync($"api/knowledge/cards/{cardId}/reactivate", null);
        var kept = await manager.PostAsync($"api/knowledge/cards/{cardId}/keep", null);
        var refusedKeepEdited = await staff.PostAsync($"api/knowledge/cards/{cardId}/keep-edited", null);
        var notEdited = await manager.PostAsync($"api/knowledge/cards/{cardId}/keep-edited", null);
        var refusedReviewed = await staff.PostAsJsonAsync("api/knowledge/contradictions/reviewed", new KnowledgeContradictionDto { NoteId = cardId, Hash = "x" });
        var review = await guest.GetFromJsonAsync<Result<List<KnowledgeReviewItemDto>>>("api/knowledge/review", _json);

        Assert.AreEqual(HttpStatusCode.Forbidden, refusedArchive.StatusCode);
        Assert.IsTrue(archived.IsSuccessStatusCode, await archived.Content.ReadAsStringAsync());
        Assert.IsTrue(afterArchive.Cards.Single(c => c.NoteId == cardId).IsArchived);
        Assert.IsTrue(reactivated.IsSuccessStatusCode, await reactivated.Content.ReadAsStringAsync());
        Assert.IsTrue(kept.IsSuccessStatusCode, await kept.Content.ReadAsStringAsync());
        Assert.AreEqual(HttpStatusCode.Forbidden, refusedKeepEdited.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, notEdited.StatusCode, "not written yet: no edition to keep");
        StringAssert.Contains(await notEdited.Content.ReadAsStringAsync(), "no edition to keep");
        Assert.AreEqual(HttpStatusCode.Forbidden, refusedReviewed.StatusCode);
        Assert.IsTrue(review!.IsValid, review.ErrorMessage);
        Assert.IsFalse((await service.Knowledge.GetCardsAsync()).Entity.Single(c => c.NoteId == cardId).IsArchived);
    }

    // 5.5b (K12, K13): the candidates. A Staff proposes a saved extraction; anyone reads them; only a ProjectManager accepts or dismisses.
    [TestMethod]
    public async Task TheCandidates_ProposedByAStaff_DecidedByAProjectManager()
    {
        var (manager, _) = await NewClientAsync(nameof(EnumRoles.ProjectManager));
        using var _ = manager;
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var __ = staff;
        var (guest, _) = await NewClientAsync(nameof(EnumRoles.Guest));
        using var ___ = guest;
        using var service = _factory.CreateServiceForRepository(0);
        var word = $"Cand{Guid.NewGuid():N}"[..14];
        var home = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        var source = (await service.Notes.NewAsync()).Entity;
        (source.Topic, source.Description, source.FolderId) = ($"About {word}", "x", home);
        source = (await service.Notes.SaveAsync(source)).Entity;
        var type = (await service.Repository.NoteTypes.GetAllAsync()).Entity.FirstOrDefault(t => t.Name == KntConst.ExtractionTag)
            ?? (await service.Repository.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = KntConst.ExtractionTag })).Entity;
        var header = new ExtractionHeaderDto { Request = word, Sources = { new() { NoteId = source.NoteId, NoteNumber = source.NoteNumber, Hash = "h" } } };
        var extraction = (await service.Notes.NewAsync()).Entity;
        (extraction.Topic, extraction.FolderId, extraction.NoteTypeId) = (word, home, type.NoteTypeId);
        extraction.Description = $"<!-- knt-extraction {JsonSerializer.Serialize(header, new JsonSerializerOptions(JsonSerializerDefaults.Web))} -->\nText";
        extraction = (await service.Notes.SaveAsync(extraction)).Entity;

        var refusedProposal = await guest.PostAsJsonAsync("api/knowledge/candidates/propose",
            new KnowledgeCardProposalDto { ExtractionNoteId = extraction.NoteId, Name = word });
        var first = await ProposeAsync($"{word} one");
        var second = await ProposeAsync($"{word} two");
        var twice = await staff.PostAsJsonAsync("api/knowledge/candidates/propose",
            new KnowledgeCardProposalDto { ExtractionNoteId = extraction.NoteId, Name = first.Name });
        var read = await ReadAsync();

        Assert.AreEqual(HttpStatusCode.Forbidden, refusedProposal.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, twice.StatusCode);
        StringAssert.Contains(await twice.Content.ReadAsStringAsync(), "is proposed already");
        Assert.AreEqual(source.NoteNumber, read.Candidates.Single(c => c.Key == first.Key).Samples.Single().NoteNumber);

        var accept = new KnowledgeCandidateAcceptDto { Key = first.Key, Name = first.Name, Classes = { "Networks" } };
        var refusedAccept = await staff.PostAsJsonAsync("api/knowledge/candidates/accept", accept);
        var accepted = await manager.PostAsJsonAsync("api/knowledge/candidates/accept", accept);
        var refusedDismiss = await staff.PostAsJsonAsync("api/knowledge/candidates/dismiss", second.Key);
        var dismissed = await manager.PostAsJsonAsync("api/knowledge/candidates/dismiss", second.Key);
        var gone = await manager.PostAsJsonAsync("api/knowledge/candidates/dismiss", second.Key);

        Assert.AreEqual(HttpStatusCode.Forbidden, refusedAccept.StatusCode);
        var acceptedBody = await accepted.Content.ReadAsStringAsync();
        Assert.IsTrue(accepted.IsSuccessStatusCode, acceptedBody);
        var cardId = JsonSerializer.Deserialize<Result<NoteDto>>(acceptedBody, _json)!.Entity.NoteId;
        var card = (await service.Knowledge.GetCardsAsync()).Entity.Single(c => c.NoteId == cardId);
        CollectionAssert.AreEqual(new[] { source.NoteId }, card.Header!.StartNoteIds);
        Assert.AreEqual(HttpStatusCode.Forbidden, refusedDismiss.StatusCode);
        Assert.IsTrue(dismissed.IsSuccessStatusCode, await dismissed.Content.ReadAsStringAsync());
        Assert.AreEqual(HttpStatusCode.BadRequest, gone.StatusCode);

        // «Add to a card…» (5.5c): of a ProjectManager too.
        var third = await ProposeAsync($"{word} three");
        var add = new KnowledgeAddNotesDto { CardNoteId = cardId, CandidateKey = third.Key };
        var refusedAdd = await staff.PostAsJsonAsync("api/knowledge/cards/add-notes", add);
        var added = await manager.PostAsJsonAsync("api/knowledge/cards/add-notes", add);
        var nothingNew = await manager.PostAsJsonAsync("api/knowledge/cards/add-notes",
            new KnowledgeAddNotesDto { CardNoteId = cardId, ExtractionNoteId = extraction.NoteId });
        Assert.AreEqual(HttpStatusCode.Forbidden, refusedAdd.StatusCode);
        var addedBody = await added.Content.ReadAsStringAsync();
        Assert.IsTrue(added.IsSuccessStatusCode, addedBody);
        var addedNotes = JsonSerializer.Deserialize<Result<KnowledgeAddedNotesDto>>(addedBody, _json)!.Entity;
        Assert.AreEqual((cardId, 0, 1), (addedNotes.Card.NoteId, addedNotes.Added, addedNotes.AlreadyThere));
        Assert.AreEqual(HttpStatusCode.BadRequest, nothingNew.StatusCode);
        Assert.IsFalse((await ReadAsync()).Candidates.Any(c => c.Key == third.Key));
        Assert.IsFalse((await ReadAsync()).Candidates.Any(c => c.Key == first.Key || c.Key == second.Key));

        async Task<KnowledgeCandidateDto> ProposeAsync(string name)
        {
            var response = await staff.PostAsJsonAsync("api/knowledge/candidates/propose",
                new KnowledgeCardProposalDto { ExtractionNoteId = extraction.NoteId, Name = name });
            var body = await response.Content.ReadAsStringAsync();
            Assert.IsTrue(response.IsSuccessStatusCode, body);
            return JsonSerializer.Deserialize<Result<KnowledgeCandidateDto>>(body, _json)!.Entity;
        }

        async Task<KnowledgeCandidatesDto> ReadAsync() =>
            (await guest.GetFromJsonAsync<Result<KnowledgeCandidatesDto>>("api/knowledge/candidates", _json))!.Entity;
    }

    // 2.4 (D9, C2): a batch of doubtful notes asked to the AI, by a Staff, and its answers used by the selection.
    [TestMethod]
    public async Task TheDoubtfulNotes_AreAskedToTheAi_ByAStaff()
    {
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        var (guest, _) = await NewClientAsync(nameof(EnumRoles.Guest));
        using var __ = guest;
        using var service = _factory.CreateServiceForRepository(0);
        var note = (await service.Notes.NewAsync()).Entity;
        note.Topic = $"Doubtful {Guid.NewGuid():N}";
        note.Description = string.Join(" ", Enumerable.Range(1, 15).Select(i => $"word{i}"));
        note.FolderId = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        var saved = await service.Notes.SaveAsync(note);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        note = saved.Entity;
        _chatClients.Script = () => [[new(ChatRole.Assistant, $"#{note.NoteNumber} | Out | a list of words")]];
        var request = new NoteClassificationRequestDto { NoteIds = { note.NoteId } };

        var refused = await guest.PostAsJsonAsync("api/summaries/selection/classify", request);
        var answer = await staff.PostAsJsonAsync("api/summaries/selection/classify", request);
        var selection = await staff.PostAsJsonAsync("api/summaries/selection", new NoteSelectionRequestDto { From = DateTime.Today, To = DateTime.Today });

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        var body = await answer.Content.ReadAsStringAsync();
        Assert.IsTrue(answer.IsSuccessStatusCode, body);
        Assert.AreEqual(EnumSelectionDecision.Out, JsonSerializer.Deserialize<Result<List<RelevanceAiAnswerDto>>>(body, _json)!.Entity.Single().Decision);
        var decided = JsonSerializer.Deserialize<Result<NoteSelectionResultDto>>(await selection.Content.ReadAsStringAsync(), _json)!.Entity
            .Notes.Single(n => n.NoteId == note.NoteId);
        Assert.AreEqual((EnumSelectionDecision.Out, EnumSelectionSource.Ai), (decided.Decision, decided.Source));
        StringAssert.Contains(decided.Reason, "fake-model");
    }

    // 2.1b2b: process_document of the assistant, accepted in its card, queues the same run for the user of the conversation.
    [TestMethod]
    public async Task TheAssistant_StartsTheSummaryOfADocument_WhenItsCardIsAccepted()
    {
        var (_, documentId) = await AddDocumentAsync();
        _chatClients.Script = () => Enumerable.Range(0, 20).Select(_ => new List<ChatResponseUpdate> { new(ChatRole.Assistant, "The manual of the Sinclair QL.") }).ToList();
        var (staff, staffName) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        var action = new AiActionDto
        {
            Kind = AiActionRules.ProcessDocument, Text = "Write an extended summary of manual.pdf", ResourceId = documentId,
            ProcessKind = EnumDocumentProcessKind.Summarize, Length = EnumSummaryLength.Short
        };

        var answer = await staff.PostAsJsonAsync("api/aiassistant/actions", new List<AiActionDto> { action });

        var body = await answer.Content.ReadAsStringAsync();
        Assert.IsTrue(answer.IsSuccessStatusCode, body);
        var ran = JsonSerializer.Deserialize<Result<List<AiActionDto>>>(body, _json)!.Entity.Single();
        Assert.AreEqual(EnumAiActionStatus.Done, ran.Status, ran.Result);
        DocumentProcessProgressDto? progress = null;
        for (var i = 0; i < 200 && progress?.IsFinished != true; i++)
        {
            await Task.Delay(50);
            progress = await LastRunAsync(staff);
        }
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, progress!.Phase, progress.Message);
        Assert.AreEqual(staffName, progress.RequestedBy);
        Assert.AreEqual(documentId, progress.ResourceId);
    }

    // Stage 6 (6.2, L6-L8): extract_knowledge of the assistant, with its concepts and its estimate in the card; accepted, the same run of
    // «Extract knowledge», that doesn't ask for the concepts again.
    [TestMethod]
    public async Task TheAssistant_StartsAnExtraction_WhenItsCardIsAccepted()
    {
        using var service = _factory.CreateServiceForRepository(0);
        var word = $"Zy{Guid.NewGuid():N}"[..14];
        var note = (await service.Notes.NewAsync()).Entity;
        note.Topic = $"About {word}";
        note.Description = $"The {word} was a computer with a rubber keyboard.";
        note.FolderId = (await service.Folders.GetHomeAsync()).Entity.FolderId;
        var saved = await service.Notes.SaveAsync(note);
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        // One script per client: the conversation, the one of the concepts and the one of the run.
        var clients = 0;
        _chatClients.Script = () => Interlocked.Increment(ref clients) switch
        {
            1 => [[new(ChatRole.Assistant, [new FunctionCallContent("c1", AiActionRules.ExtractKnowledge, new Dictionary<string, object?>
                    { ["request"] = $"Guide about the {word}", ["format"] = "study guide", ["words"] = 300, ["language"] = "English" })])],
                  [new(ChatRole.Assistant, "It waits in the card.")]],
            2 => [[new(ChatRole.Assistant, $"Concept: The computer\nSearch: a computer with a keyboard\nKeywords: {word}")]],
            _ => Enumerable.Range(0, 10).Select(_ => new List<ChatResponseUpdate> { new(ChatRole.Assistant, $"It had a rubber keyboard (#{saved.Entity.NoteNumber}).") }).ToList()
        };
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;

        var chat = await staff.PostAsJsonAsync("api/aiassistant/chat", new AiChatRequestDto { Prompt = "Write me a guide" });
        var chatBody = await chat.Content.ReadAsStringAsync();
        Assert.IsTrue(chat.IsSuccessStatusCode, chatBody);
        var turn = chatBody.Split('\n').Where(l => l.StartsWith("data:")).Select(l => JsonSerializer.Deserialize<AiChatStreamEventDto>(l[5..], _json)!)
            .Single(e => e.Type == AiChatStreamEventTypes.Completed).Turn;
        var action = turn.Actions.Single();
        Assert.AreEqual(EnumAiActionStatus.Proposed, action.Status, action.Result);
        StringAssert.Contains(AiActionRules.CardText(action), "Concepts: «The computer».");
        StringAssert.Contains(AiActionRules.CardText(action), "1 note to read of 1 found");

        var answer = await staff.PostAsJsonAsync("api/aiassistant/actions", turn.Actions);
        var body = await answer.Content.ReadAsStringAsync();
        Assert.IsTrue(answer.IsSuccessStatusCode, body);
        var ran = JsonSerializer.Deserialize<Result<List<AiActionDto>>>(body, _json)!.Entity.Single();
        Assert.AreEqual(EnumAiActionStatus.Done, ran.Status, ran.Result);
        DocumentProcessProgressDto? progress = null;
        for (var i = 0; i < 200 && progress?.IsFinished != true; i++)
        {
            await Task.Delay(50);
            progress = await LastRunAsync(staff);
        }
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, progress!.Phase, progress.Message);
        Assert.AreEqual(3, clients, "the concepts are not asked for again");
        var extraction = (await service.Notes.GetExtendedAsync(progress.NoteId!.Value)).Entity;
        Assert.AreEqual(KntConst.ExtractionTag, extraction.NoteTypeDto.Name);
        Assert.AreEqual(EnumExtractionFormat.StudyGuide, ExtractionDocument.ReadHeader(extraction.Description).ExtractionFormat);
    }

    // 2.1b: the translation, a run of the same queue, and the translations of the document («Continue»).
    [TestMethod]
    public async Task ADocument_IsTranslatedInANewNote_AndItsTranslationsAreListed()
    {
        var (noteId, documentId) = await AddDocumentAsync();
        _chatClients.Script = () => Enumerable.Range(0, 20).Select(_ => new List<ChatResponseUpdate> { new(ChatRole.Assistant, "El manual del QL. Explica cómo arrancarlo.") }).ToList();
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        var (guest, _) = await NewClientAsync(nameof(EnumRoles.Guest));
        using var __ = guest;
        var request = new DocumentProcessRequestDto { ResourceId = documentId, Kind = EnumDocumentProcessKind.Translate, Language = "Spanish" };

        var noLanguage = await staff.PostAsJsonAsync("api/summaries/documents/estimate", new DocumentProcessRequestDto { ResourceId = documentId, Kind = EnumDocumentProcessKind.Translate });
        var started = await staff.PostAsJsonAsync("api/summaries/documents", request);

        Assert.AreEqual(HttpStatusCode.BadRequest, noLanguage.StatusCode);
        Assert.IsTrue(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
        DocumentProcessProgressDto? progress = null;
        for (var i = 0; i < 200 && progress?.IsFinished != true; i++)
        {
            await Task.Delay(50);
            progress = await LastRunAsync(staff);
        }
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, progress!.Phase, progress.Message);
        Assert.AreEqual(EnumDocumentProcessKind.Translate, progress.Kind);

        var forbidden = await guest.GetAsync($"api/summaries/documents/{documentId}/translations");
        var translations = (await staff.GetFromJsonAsync<Result<List<DocumentTranslationDto>>>($"api/summaries/documents/{documentId}/translations", _json))!.Entity;

        Assert.AreEqual(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var translation = translations.Single();
        Assert.AreEqual(progress.NoteId, translation.NoteId);
        Assert.IsTrue(translation.Finished);
        Assert.AreEqual("Spanish", translation.Language);
        using var service = _factory.CreateServiceForRepository(0);
        var note = (await service.Notes.GetExtendedAsync(translation.NoteId)).Entity;
        Assert.AreEqual(KntConst.TranslationTag, note.NoteTypeDto.Name);
        Assert.AreEqual(noteId, note.TraceNotesTo.Single().ToId);
    }

    [TestMethod]
    public async Task AModelThisServerDoesntHave_IsSaid()
    {
        var (_, documentId) = await AddDocumentAsync();
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;

        var response = await staff.PostAsJsonAsync("api/summaries/documents",
            new DocumentProcessRequestDto { ResourceId = documentId, ProviderAlias = "Nobody's" });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "is not configured in this Server");
    }

    // T.3a (T29): the user's runs, the newest first; several of a user, each one followed and canceled by its job.
    [TestMethod]
    public async Task AUserQueuesSeveralSummaries_AndEachIsFollowedAndCanceledByItsJob()
    {
        var (_, documentId) = await AddDocumentAsync();
        _chatClients.Script = () => Enumerable.Range(0, 20).Select(_ => new List<ChatResponseUpdate> { new(ChatRole.Assistant, "The manual of the Sinclair QL.") }).ToList();
        var (staff, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var _ = staff;
        var (other, _) = await NewClientAsync(nameof(EnumRoles.Staff));
        using var __ = other;

        var english = await StartAsync(staff, new DocumentProcessRequestDto { ResourceId = documentId, Language = "English", Length = EnumSummaryLength.Short });
        var spanish = await StartAsync(staff, new DocumentProcessRequestDto { ResourceId = documentId, Language = "Spanish", Length = EnumSummaryLength.Short });

        Assert.AreNotEqual(english.JobId, spanish.JobId, "the same document in two languages: two runs");
        var cancel = await other.PostAsync($"api/summaries/documents/cancel/{english.JobId}", null);
        Assert.IsFalse((await cancel.Content.ReadFromJsonAsync<Result<bool>>(_json))!.Entity, "not theirs");
        Assert.AreEqual(0, (await RunsAsync(other)).Count, "each user sees their own");

        List<DocumentProcessProgressDto> runs = new();
        for (var i = 0; i < 200 && (runs.Count < 2 || runs.Any(r => !r.IsFinished)); i++)
        {
            await Task.Delay(50);
            runs = await RunsAsync(staff);
        }
        CollectionAssert.AreEqual(new[] { spanish.JobId, english.JobId }, runs.Select(r => r.JobId).ToArray(), "the newest first");
        Assert.IsTrue(runs.All(r => r.Phase == EnumDocumentProcessPhase.Completed), string.Join("; ", runs.Select(r => r.Message)));
        cancel = await staff.PostAsync($"api/summaries/documents/cancel/{english.JobId}", null);
        Assert.IsFalse((await cancel.Content.ReadFromJsonAsync<Result<bool>>(_json))!.Entity, "it ended");
    }

    private static async Task<DocumentProcessProgressDto> StartAsync(HttpClient client, DocumentProcessRequestDto request)
    {
        var response = await client.PostAsJsonAsync("api/summaries/documents", request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.IsTrue(response.IsSuccessStatusCode, body);
        return JsonSerializer.Deserialize<Result<DocumentProcessProgressDto>>(body, _json)!.Entity;
    }

    private static async Task<List<DocumentProcessProgressDto>> RunsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Result<List<DocumentProcessProgressDto>>>("api/summaries/documents/runs", _json))!.Entity ?? new();

    // The user's newest run (T29), or null.
    private static async Task<DocumentProcessProgressDto?> LastRunAsync(HttpClient client) => (await RunsAsync(client)).FirstOrDefault();

    private static async Task<(Guid NoteId, Guid DocumentId)> AddDocumentAsync()
    {
        using var service = _factory.CreateServiceForRepository(0);
        var note = (await service.Notes.HomeNotesAsync()).Entity.First();
        var saved = await service.Notes.SaveResourceAsync(new ResourceDto
        {
            NoteId = note.NoteId, Name = $"{Guid.NewGuid()}_manual.pdf", Description = "manual.pdf", FileType = "application/pdf",
            ContentArrayBytes = TestDocuments.Pdf("The manual of the QL. It explains how to start it.")
        });
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        return (note.NoteId, saved.Entity.ResourceId);
    }

    private static async Task<(HttpClient Client, string UserName)> NewClientAsync(string role)
    {
        var id = Guid.NewGuid();
        var userName = $"sum-{id:N}"[..24];
        using (var service = _factory.CreateServiceForRepository(0))
        {
            var res = await service.Users.CreateAsync(new UserRegisterDto
            {
                UserName = userName,
                EMail = $"{id:N}@knote.tests",
                FullName = $"Summary user {id:N}"[..24],
                RoleDefinition = role,
                Password = Password
            });
            Assert.IsTrue(res.IsValid, res.ErrorMessage);
        }

        var client = _factory.CreateClient();
        var token = await (await client.PostAsJsonAsync("api/users/login", new UserCredentialsDto { UserName = userName, Password = Password }))
            .Content.ReadFromJsonAsync<UserTokenDto>();
        Assert.IsTrue(token!.success, token.error);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("bearer", token.token);
        return (client, userName);
    }
}
