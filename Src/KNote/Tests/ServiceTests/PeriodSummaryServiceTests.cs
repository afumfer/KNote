using System.Runtime.CompilerServices;
using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The summary of a period with a repository and a fake model (KNote Atlas, stage 2, 2.5, D5, D11, D17, P1-P7): what it reads of each
/// note that goes in (not of the ones out), its doubtful notes asked to the AI first, the summary kept in a new note of «KNote Summary»
/// with the original of the AI attached and without touching the notes of the period, the estimate, nothing kept when it is canceled,
/// and a selection without notes that go in.
/// </summary>
[TestClass]
public class PeriodSummaryServiceTests
{
    private static readonly DateTime From = new(2020, 3, 9);
    private static readonly DateTime To = new(2020, 3, 15);
    private static readonly DateTime InPeriod = new(2020, 3, 10, 12, 0, 0);
    private static readonly AiProviderRef Provider = new() { Alias = "Fake", Provider = EnumAiProvider.OpenAI, Model = "fake-llm", ApiKey = "k" };

    private static string Words(int count) => string.Join(" ", Enumerable.Range(1, count).Select(i => $"word{i}"));

    private static DocumentProcessRequestDto Request(int words = 300) => new()
    {
        Kind = EnumDocumentProcessKind.PeriodSummary, Language = "English",
        Period = new PeriodSummaryRequestDto { Selection = new NoteSelectionRequestDto { From = From, To = To }, Words = words }
    };

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheAttributesChosen_AreReadOfEachNote_OnlyTheOnesThatExistAndGroup(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        async Task<Guid> AttributeAsync(string name, EnumKAttributeDataType type, int order)
        {
            var saved = await fixture.Service.Repository.KAttributes.AddAsync(new KAttributeDto { KAttributeId = Guid.NewGuid(), Name = name, KAttributeDataType = type, Order = order });
            Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
            return saved.Entity.KAttributeId;
        }
        var status = await AttributeAsync("Status", EnumKAttributeDataType.TabulatedValue, 1);
        var billable = await AttributeAsync("Billable", EnumKAttributeDataType.Bool, 2);
        var due = await AttributeAsync("Due date", EnumKAttributeDataType.DateTime, 3);
        var noteId = Guid.NewGuid();
        Assert.IsTrue((await fixture.Service.Repository.Notes.AddAsync(new NoteDto
        {
            NoteId = noteId, Topic = "Server purchase", Description = $"We chose the Dell R750. {Words(50)}", FolderId = fixture.HomeId,
            CreationDateTime = InPeriod.AddDays(-1), ModificationDateTime = InPeriod,
            KAttributesDto = new[] { (status, "In progress"), (billable, "True"), (due, "2020-03-20") }
                .Select(a => new NoteKAttributeDto { NoteKAttributeId = Guid.NewGuid(), NoteId = noteId, KAttributeId = a.Item1, Value = a.Item2 }).ToList()
        })).IsValid);
        var period = Request().Period;
        period.ConceptAttributeIds = new List<Guid> { billable, status, due, Guid.NewGuid() };

        var prepared = await fixture.Service.Summaries.PreparePeriodAsync(period);

        Assert.IsTrue(prepared.IsValid, prepared.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "Status", "Billable" }, prepared.Entity.ConceptAttributes, "in their order, without a date or one that is gone");
        Assert.AreEqual("Status=In progress, Billable=Yes", string.Join(", ", prepared.Entity.Notes.Single().Attributes.Select(a => $"{a.Key}={a.Value}")));
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ThePeriod_IsPrepared_WithWhatIsReadOfEachNoteThatGoesIn(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var work = await AddFolderAsync(fixture, "Work");
        var decision = await AddNoteAsync(fixture, "Server purchase", $"We chose the Dell R750. {Words(50)}", work);
        var tiny = await AddNoteAsync(fixture, "x", "y", fixture.HomeId, sameDay: true);
        await AddTaskAsync(fixture, decision, "Buy it", start: new DateTime(2020, 3, 11));
        await AddTaskAsync(fixture, decision, "Old one", start: new DateTime(2019, 1, 1));
        Assert.IsTrue((await fixture.Service.Repository.Notes.AddResourceAsync(new ResourceDto
        {
            ResourceId = Guid.NewGuid(), NoteId = decision, Name = $"{Guid.NewGuid()}_offer.pdf", Container = "R", Description = "The offer of Dell.",
            FileType = "application/pdf"
        })).IsValid);

        var prepared = await fixture.Service.Summaries.PreparePeriodAsync(Request().Period);

        Assert.IsTrue(prepared.IsValid, prepared.ErrorMessage);
        var note = prepared.Entity.Notes.Single();
        Assert.AreEqual(decision, note.NoteId);
        Assert.IsFalse(prepared.Entity.Notes.Any(n => n.NoteId == tiny), "out: not read");
        StringAssert.EndsWith(note.FolderPath, "Work");
        StringAssert.StartsWith(note.Text, "We chose the Dell R750.");
        StringAssert.Contains(note.Tasks.Single(), "Buy it");
        StringAssert.EndsWith(note.Resources.Single(), "offer.pdf: The offer of Dell.");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheSummary_IsKeptInANewNote_AfterAskingAboutTheDoubtfulNotes(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        await SignInAsync(fixture);
        // The original of the AI is a resource: a folder of resources of the test's own.
        var root = Path.Combine(Path.GetTempPath(), $"knote-period-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        fixture.Service.Repository.RepositoryRef.ResourcesContainer = "KntResources";
        fixture.Service.Repository.RepositoryRef.ResourcesContainerRootPath = root;
        fixture.Service.Repository.RepositoryRef.ResourcesContainerRootUrl = "http://intranet/KNote";
        var decision = await AddNoteAsync(fixture, "Server purchase", $"We chose the Dell R750. {Words(150)}", fixture.HomeId);
        var doubtful = await AddNoteAsync(fixture, "Call", "Call the supplier about the delivery date.", fixture.HomeId);
        var decisionNumber = (await fixture.Service.Notes.GetAsync(decision)).Entity.NoteNumber;
        var doubtfulNumber = (await fixture.Service.Notes.GetAsync(doubtful)).Entity.NoteNumber;
        var before = (await fixture.Service.Notes.GetAsync(decision)).Entity.ModificationDateTime;
        var beforeDoubtful = (await fixture.Service.Notes.GetAsync(doubtful)).Entity.ModificationDateTime;
        var model = new FakeModel(request =>
            request.Contains("<note number=") ? $"#{doubtfulNumber} | In | about the delivery"
            : request.Contains("Write the part of the summary") ? $"The server was chosen (#{decisionNumber}), as #99999 said."
            : request.Contains("executive summary") ? $"Essential: the delivery (#{doubtfulNumber}) and the server (#{decisionNumber})."
            : request.Contains("still open") ? "Nothing is open."
            : $"- Chosen #{decisionNumber}");
        var phases = new List<EnumDocumentProcessPhase>();

        var estimate = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Request());
        var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Request(),
            new SyncProgress<DocumentProcessProgressDto>(p => phases.Add(p.Phase)));

        Assert.IsTrue(estimate.IsValid, estimate.ErrorMessage);
        Assert.AreEqual((2, 1), (estimate.Entity.Notes, estimate.Entity.DoubtfulToClassify));
        Assert.AreEqual(1, estimate.Entity.Sections, "both in Home");
        Assert.AreEqual(5, estimate.Entity.Calls, "a classification, a batch, the part, the executive summary and what is open");
        Assert.IsTrue(result.IsValid, result.ErrorMessage);
        Assert.AreEqual(EnumDocumentProcessPhase.Completed, result.Entity.Phase);
        CollectionAssert.IsSubsetOf(new[] { EnumDocumentProcessPhase.Classifying, EnumDocumentProcessPhase.Reading, EnumDocumentProcessPhase.Writing }, phases);

        var summary = (await fixture.Service.Notes.GetExtendedAsync(result.Entity.NoteId!.Value)).Entity;
        Assert.AreEqual(KntConst.SummaryTag, summary.NoteTypeDto.Name);
        Assert.AreEqual(KntConst.SummaryFolderName, (await fixture.Service.Folders.GetAsync(summary.FolderId)).Entity.Name);
        Assert.AreEqual("KNote summary: 09/03/2020 - 15/03/2020", summary.Topic);
        StringAssert.Contains(summary.Description, "2 notes read");
        StringAssert.Contains(summary.Description, "> 5 calls to the model, ");
        StringAssert.Contains(summary.Description, "1 citation not recognized: #⁠99999");
        StringAssert.Contains(summary.Description, $"## Executive summary\r\n\r\nEssential: the delivery (#{doubtfulNumber}) and the server (#{decisionNumber}).");
        StringAssert.Contains(summary.Description, $"## What happened\r\n\r\n### Home\r\n\r\nThe server was chosen (#{decisionNumber}), as #⁠99999 said.");
        StringAssert.Contains(summary.Description, "## Open and at risk\r\n\r\nNothing is open.");
        StringAssert.Contains(summary.Description, $"| #{decisionNumber} | Server purchase |");
        Assert.DoesNotContain("\n", summary.Description.Replace("\r\n", ""), "the lines end with CR LF");
        StringAssert.EndsWith(summary.Resources.Single().NameOut, "(original).md");
        var original = System.Text.Encoding.UTF8.GetString((await fixture.Service.Notes.GetResourceAsync(summary.Resources.Single().ResourceId)).Entity.ContentArrayBytes);
        StringAssert.Contains(original, "\r\n\r\n");
        Assert.DoesNotContain("\n", original.Replace("\r\n", ""), "the original too");

        // A relation with each note, in the order they are cited (D17).
        var relations = summary.TraceNotesTo.OrderBy(r => r.Order).ToList();
        CollectionAssert.AreEqual(new[] { doubtful, decision }, relations.Select(r => r.ToId).ToList());
        CollectionAssert.AreEqual(new[] { 1, 2 }, relations.Select(r => r.Order).ToList());
        Assert.AreEqual(KntConst.DerivedFromTraceNoteType, (await fixture.Service.TraceNoteTypes.GetAsync(relations[0].TraceNoteTypeId!.Value)).Entity.Name);
        Assert.AreEqual(1.0, relations.Single(r => r.ToId == decision).Weight, "its score: 150 words");
        var source = (await fixture.Service.Notes.GetExtendedAsync(decision)).Entity;
        Assert.AreEqual(summary.NoteId, source.TraceNotesFrom.Single().FromId, "seen from the note it comes from");
        Assert.AreEqual(before, (await fixture.Service.Notes.GetAsync(decision)).Entity.ModificationDateTime, "the notes of the period don't change");
        Assert.AreEqual(beforeDoubtful, (await fixture.Service.Notes.GetAsync(doubtful)).Entity.ModificationDateTime);
        var state = (await fixture.Service.Summaries.GetStateAsync()).Entity;
        Assert.IsTrue(state.PeriodSecondsPer1000Characters.ContainsKey("fake-llm"));
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    [TestMethod]
    public async Task Canceled_NothingIsKept()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await SignInAsync(fixture);
        await AddNoteAsync(fixture, "Server purchase", Words(60), fixture.HomeId);
        using var cancellation = new CancellationTokenSource();
        var model = new FakeModel(_ =>
        {
            cancellation.Cancel();
            return "- notes";
        });

        var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => model, Provider, Request(), cancellationToken: cancellation.Token);

        Assert.AreEqual(EnumDocumentProcessPhase.Canceled, result.Entity.Phase);
        Assert.IsFalse((await fixture.Service.NoteTypes.GetAllAsync()).Entity.Any(t => t.Name == KntConst.SummaryTag), "no summary saved");
    }

    [TestMethod]
    public async Task WithoutNotesThatGoIn_ItSaysSo()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        await SignInAsync(fixture);
        await AddNoteAsync(fixture, "x", "y", fixture.HomeId, sameDay: true);

        var estimate = await AiDocumentProcessor.EstimateAsync(fixture.Service, Provider, Request());
        var result = await AiDocumentProcessor.ProcessAsync(fixture.Service, _ => new FakeModel(_ => "x"), Provider, Request());

        StringAssert.Contains(estimate.ErrorMessage, "No note of the selection goes into the summary");
        Assert.AreEqual(EnumDocumentProcessPhase.Failed, result.Entity.Phase);
        StringAssert.Contains(result.Entity.Message, "No note of the selection");
    }

    // KNote Atlas 3a.3 (A10, A11): with the history, a note changed in the period and again later goes in and is read as it was at its end,
    // with what changed in it; one whose version at the end is not known exactly is read as it is now and said; one changed in the period
    // and deleted later is left out and counted (only without filters); the relevance is decided with the note as it is now.
    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task WithTheHistory_TheNotesChangedLater_AreReadAsTheyWereAtTheEnd(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var work = await AddFolderAsync(fixture, "Work");
        var archive = await AddFolderAsync(fixture, "Archive");
        var notes = fixture.Service.Repository.Notes;
        var end = To.AddDays(1);
        var later = new DateTime(2020, 4, 1, 9, 0, 0);

        // Changed in the period (its text) and later (topic, text and folder): now it is in «Archive», modified on 2020-04-01.
        var retouched = new NoteDto
        {
            NoteId = Guid.NewGuid(), Topic = "Server purchase (bought)", Description = $"We bought it in April. {Words(50)}", FolderId = archive,
            CreationDateTime = new DateTime(2020, 3, 1), ModificationDateTime = later
        };
        Assert.IsTrue((await notes.AddAsync(retouched)).IsValid);
        var atEnd = new NoteVersionDto { Topic = "Server purchase", ContentType = "markdown", FolderId = work, Description = $"We chose the Dell R750. {Words(50)}" };
        await NoteRowAsync(fixture, retouched, InPeriod, InPeriod.AddMinutes(20), EnumHistoryFields.Description, "Changes in «Plan» (+3 lines)", "{\"topic\":\"Before\"}");
        await NoteRowAsync(fixture, retouched, later, later, EnumHistoryFields.Topic | EnumHistoryFields.Description | EnumHistoryFields.Folder, "Moved", atEnd.ToJson());

        // Changed in the period and later without a copy (the retention emptied it): read as it is now, not exact.
        var emptied = new NoteDto
        {
            NoteId = Guid.NewGuid(), Topic = "Network plan", Description = $"The new switches. {Words(50)}", FolderId = work,
            CreationDateTime = new DateTime(2020, 3, 1), ModificationDateTime = later
        };
        Assert.IsTrue((await notes.AddAsync(emptied)).IsValid);
        await NoteRowAsync(fixture, emptied, InPeriod, InPeriod, EnumHistoryFields.Description, "Text changed", "{}");
        await NoteRowAsync(fixture, emptied, later, later, EnumHistoryFields.Description, "Text changed", null);

        // Changed in the period and deleted later.
        var deleted = new NoteDto
        {
            NoteId = Guid.NewGuid(), Topic = "Gone", Description = Words(60), FolderId = work, CreationDateTime = new DateTime(2020, 3, 1), ModificationDateTime = later
        };
        Assert.IsTrue((await notes.AddAsync(deleted)).IsValid);
        await NoteRowAsync(fixture, deleted, InPeriod, InPeriod, EnumHistoryFields.Description, "Text changed", "{}");
        Assert.IsTrue((await notes.DeleteAsync(deleted.NoteId)).IsValid);

        var prepared = await fixture.Service.Summaries.PreparePeriodAsync(Request().Period);

        Assert.IsTrue(prepared.IsValid, prepared.ErrorMessage);
        var selection = prepared.Entity.Selection;
        Assert.AreEqual(1, selection.NoLongerExist);
        Assert.IsNotNull(selection.HistoryStart, "SYSTEM/HISTORY_START");
        var chosen = selection.Notes.Single(n => n.NoteId == retouched.NoteId);
        Assert.AreEqual(("Server purchase (bought)", EnumSelectionDecision.In), (chosen.Topic, chosen.Decision), "A11: the relevance, with the note now");

        var read = prepared.Entity.Notes.Single(n => n.NoteId == retouched.NoteId);
        Assert.AreEqual(("Server purchase", true, false), (read.Topic, read.ReadAsAtEnd, read.VersionNotExact));
        StringAssert.StartsWith(read.Text, "We chose the Dell R750.");
        StringAssert.EndsWith(read.FolderPath, "Work", "the folder it was in");
        Assert.AreEqual(InPeriod.AddMinutes(20), read.ModificationDateTime, "its last change in the period");
        CollectionAssert.AreEqual(new[] { "2020-03-10: Changes in «Plan» (+3 lines)" }, read.Changes);
        StringAssert.Contains(PeriodSummaryRules.PieceText(read), "Changes in the period:\n- 2020-03-10: Changes in «Plan» (+3 lines)");

        var now = prepared.Entity.Notes.Single(n => n.NoteId == emptied.NoteId);
        Assert.AreEqual((true, true), (now.ReadAsAtEnd, now.VersionNotExact));
        StringAssert.StartsWith(now.Text, "The new switches.");
        Assert.IsFalse(prepared.Entity.Notes.Any(n => n.NoteId == deleted.NoteId));

        var filtered = await fixture.Service.Summaries.PrepareSelectionAsync(new NoteSelectionRequestDto { From = From, To = To, FolderId = archive });
        Assert.IsTrue(filtered.IsValid, filtered.ErrorMessage);
        Assert.AreEqual((retouched.NoteId, 0), (filtered.Entity.Notes.Single().NoteId, filtered.Entity.NoLongerExist),
            "filtered by its folder now; the ones that no longer exist are not counted with filters");
        Assert.IsFalse((await fixture.Service.Summaries.PrepareSelectionAsync(new NoteSelectionRequestDto { From = end, To = end.AddDays(5) }))
            .Entity.Notes.Any(n => n.NoteId == emptied.NoteId), "not changed in that period");
    }

    // A row of the history of a note, written with it (as KntHistory does), with how it was before (null: without a copy).
    private static async Task NoteRowAsync(SemanticIndexFixture fixture, NoteDto note, DateTime start, DateTime last, EnumHistoryFields fields,
        string message, string previousContent)
    {
        var row = new KLogDto
        {
            KLogId = Guid.NewGuid(), EntityName = HistoryEntities.Note, EntityId = note.NoteId, RegistryDateTime = start, LastDateTime = last,
            ActionType = nameof(EnumHistoryAction.Updated), UserName = "armando", Origin = nameof(EnumHistoryOrigin.Desktop), Fields = fields,
            ChangeDetails = "{}", RegistryMessage = message, EntityTitle = note.Topic
        };
        var saved = await fixture.Service.Repository.Notes.UpdateAsync(note, keepModificationDate: true,
            history: new KLogWriteDto { Row = row, PreviousContent = previousContent });
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
    }

    private static async Task SignInAsync(SemanticIndexFixture fixture) =>
        fixture.Service.UserIdentityName = (await fixture.Service.Users.GetAsync(fixture.UserId)).Entity.UserName;

    private static async Task<Guid> AddFolderAsync(SemanticIndexFixture fixture, string name)
    {
        var saved = await fixture.Service.Folders.SaveAsync(new FolderDto { Name = name, ParentId = fixture.HomeId });
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        return saved.Entity.FolderId;
    }

    // A note of the period; not left the same day unless said (a very short one left the same day is out).
    private static async Task<Guid> AddNoteAsync(SemanticIndexFixture fixture, string topic, string description, Guid folderId, bool sameDay = false)
    {
        var note = await fixture.Service.Repository.Notes.AddAsync(new NoteDto
        {
            NoteId = Guid.NewGuid(), Topic = topic, Description = description, FolderId = folderId,
            CreationDateTime = sameDay ? InPeriod : InPeriod.AddDays(-1), ModificationDateTime = InPeriod
        });
        Assert.IsTrue(note.IsValid, note.ErrorMessage);
        return note.Entity.NoteId;
    }

    private static async Task AddTaskAsync(SemanticIndexFixture fixture, Guid noteId, string description, DateTime start)
    {
        var task = await fixture.Service.Repository.Notes.AddNoteTaskAsync(new NoteTaskDto
        {
            NoteTaskId = Guid.NewGuid(), NoteId = noteId, UserId = fixture.UserId, Description = description, Tags = "", Priority = 1, StartDate = start
        });
        Assert.IsTrue(task.IsValid, task.ErrorMessage);
    }

    private sealed class SyncProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    // Answers by what it is asked (the last user message).
    private sealed class FakeModel(Func<string, string> answer) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The summaries stream.");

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
