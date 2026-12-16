using System.Runtime.CompilerServices;
using KNote.Ai.Jobs;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Tests.Helpers;
using Microsoft.Extensions.AI;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The scheduled summaries (KNote Atlas, stage 3b, 3b.4, B16-B20): their commands (validated, a new one starting at its next time, noted
/// with their values, «Run now» and its notice, the commands of the job only with its lease here) and ScheduledSummariesJob in the engine
/// with a fake model and a fake email: one summary in each run while more are due, the note kept when the email fails or there is no
/// account, three attempts for a period that fails, only the repository's recommended LLM, and one installation making them (its lease).
/// The clock of the job is a week ahead of the real one: the schedules are saved now and their next time has already come.
/// </summary>
[TestClass]
public class ScheduledSummariesJobTests
{
    private static readonly AiProviderRef Provider = new() { Alias = "Fake", Provider = EnumAiProvider.OpenAI, Model = "fake-llm", ApiKey = "k" };
    private static readonly SmtpSettings Account = new() { Host = "smtp.example.com", Port = 25, FromAddress = "knote@example.com" };
    private static readonly Guid RepositoryId = Guid.NewGuid();

    private SemanticIndexFixture fixture = null!;
    private KntService service = null!;
    private string rootPath = null!;
    private readonly List<KntJobEngine> engines = new();
    private readonly List<KntService> others = new();
    // A week and a day ahead: every schedule saved now (weekly, or monthly on today's day) has its time behind.
    private DateTime now;

    [TestInitialize]
    public async Task TestInitialize()
    {
        fixture = await SemanticIndexFixture.CreateAsync();
        service = fixture.Service;
        rootPath = Path.Combine(Path.GetTempPath(), $"knote-scheduled-{Guid.NewGuid():N}");
        Directory.CreateDirectory(rootPath);
        Resources(service);
        now = DateTime.Now.AddDays(8);
    }

    [TestCleanup]
    public async Task TestCleanup()
    {
        foreach (var engine in engines)
            await engine.StopAsync();
        foreach (var other in others)
            other.Dispose();
        fixture?.Dispose();
        if (rootPath != null && Directory.Exists(rootPath))
            try { Directory.Delete(rootPath, true); } catch (IOException) { }
    }

    #region The commands

    [TestMethod]
    public async Task Saved_TheyAreValidated_WithIdAndStart_AndNotedWithTheirValues()
    {
        var wrong = await service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto { Schedules = { Schedule("A", "not an address") } });
        Assert.IsFalse(wrong.IsValid);
        StringAssert.Contains(wrong.ErrorMessage, "not valid email address");

        var before = DateTime.Now;
        var saved = await service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto { Schedules = { Schedule("Team week", "ana@example.com") } });
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        var schedule = saved.Entity.Schedules.Single();
        Assert.AreNotEqual(Guid.Empty, schedule.ScheduleId);
        Assert.IsTrue(schedule.Since >= before.AddSeconds(-1), "it starts at its next time");

        // Its name changed: the same start. Its time changed: a new start.
        var since = schedule.Since;
        schedule.Name = "Team";
        var renamed = (await service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto { Schedules = { schedule } })).Entity.Schedules.Single();
        Assert.AreEqual(since, renamed.Since);
        renamed.TimeOfDayMinutes = 7 * 60;
        Assert.IsTrue((await service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto { Schedules = { renamed } })).IsValid);

        var row = (await service.Repository.History.GetEntityHistoryAsync(HistoryEntities.SystemValue,
            HistoryRules.SettingId(KntConst.AiScope, KntConst.AiScheduledSummariesKey))).Entity.First();
        Assert.AreEqual(KntHistory.ScheduledSummariesTitle, row.EntityTitle);
        StringAssert.Contains(row.RegistryMessage, "ana@example.com");
        StringAssert.Contains(row.RegistryMessage, "Weekly, ");

        var info = (await service.Summaries.GetScheduledSummariesAsync()).Entity;
        Assert.AreEqual(("Team", 7 * 60), (info.Schedules.Single().Name, info.Schedules.Single().TimeOfDayMinutes));
        Assert.IsNull(info.LlmModel, "no recommended LLM yet");
    }

    [TestMethod]
    public async Task Read_WithThePathOfItsFolder_ItsStateAndTheModel()
    {
        await SetLlmAsync();
        var work = await service.Folders.SaveAsync(new FolderDto { Name = "Work", ParentId = fixture.HomeId });
        var schedule = Schedule("Work week");
        schedule.FolderId = work.Entity.FolderId;
        await SaveAsync(schedule);

        var info = (await service.Summaries.GetScheduledSummariesAsync()).Entity;

        StringAssert.EndsWith(info.Schedules.Single().FolderPath, "Work");
        Assert.AreEqual("fake-llm", info.LlmModel);

        schedule.FolderId = Guid.NewGuid();
        var gone = await service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto { Schedules = { info.Schedules.Single(), } });
        Assert.IsTrue(gone.IsValid, "the same folder");
        info.Schedules.Single().FolderId = Guid.NewGuid();
        StringAssert.Contains((await service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto { Schedules = info.Schedules })).ErrorMessage,
            "its folder no longer exists");
    }

    [TestMethod]
    public async Task RunNow_MarksIt_AndSaysWhenItIsNotMadeAtOnceHere()
    {
        var schedule = await SaveAsync(Schedule("Team week"));

        var notice = await service.Summaries.RunScheduledSummaryNowAsync(schedule.ScheduleId);

        Assert.IsTrue(notice.IsValid, notice.ErrorMessage);
        StringAssert.StartsWith(notice.Entity, JobTexts.NoRecommendedLlm);
        Assert.IsTrue((await service.Summaries.GetScheduledSummariesAsync()).Entity.States.Single().RunNowRequested);

        await SetLlmAsync();
        Assert.IsNull((await service.Summaries.RunScheduledSummaryNowAsync(schedule.ScheduleId)).Entity, "made here, at once");
        await TurnOffAsync();
        StringAssert.Contains((await service.Summaries.RunScheduledSummaryNowAsync(schedule.ScheduleId)).Entity, "is turned off");
        Assert.IsFalse((await service.Summaries.RunScheduledSummaryNowAsync(Guid.NewGuid())).IsValid, "a schedule that does not exist");

        // Deleted, its state goes too.
        Assert.IsTrue((await service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto())).IsValid);
        Assert.DoesNotContain(schedule.ScheduleId.ToString(), await StoredStateAsync() ?? "");
    }

    [TestMethod]
    public async Task TheCommandsOfTheJob_OnlyWithItsLeaseHere()
    {
        await SaveAsync(Schedule("Team week"));

        Assert.AreEqual(JobTexts.NotHeldHere, (await service.Summaries.TakeScheduledSummaryAsync(now)).ErrorMessage);
        Assert.AreEqual(JobTexts.NotHeldHere, (await service.Summaries.SaveScheduledSummaryRunAsync(
            new ScheduledSummaryStateDto { ScheduleId = Guid.NewGuid() }, now)).ErrorMessage);
        await TurnOffAsync();
        Assert.AreEqual(JobTexts.TurnedOff, (await service.Summaries.TakeScheduledSummaryAsync(now)).ErrorMessage);
    }

    #endregion

    #region The job

    [TestMethod]
    public void TheJob_IsOfTheAiLane_Maintenance_WithLease_Periodic_InBothApps_OnByDefault_Every15Minutes()
    {
        var job = new ScheduledSummariesJob(() => [], _ => new FakeModel(_ => ""), () => null, null, null);

        Assert.AreEqual((JobKinds.ScheduledSummaries, "Scheduled summaries"), (job.Kind, JobTexts.KindName(job.Kind)));
        Assert.AreEqual((EnumJobScope.Repository, EnumJobLane.Ai, EnumJobPriority.Maintenance, true, true, EnumJobHosts.Both),
            (job.Traits.Scope, job.Traits.Lane, job.Traits.Priority, job.Traits.NeedsLease, job.Traits.Periodic, job.Traits.RunsOn));
        Assert.AreEqual((true, 15), (job.DefaultSettings.Enabled, job.DefaultSettings.Schedule.EveryMinutes));
        Assert.IsNull(job.DefaultSettings.Schedule.GetErrorMessage());
    }

    [TestMethod]
    public async Task WithoutSchedules_ItDoesNothing_AndWritesNothing()
    {
        await SetLlmAsync();
        var (engine, model, _) = await ReadyAsync(Installation());

        var run = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ScheduledSummaries)).Within();

        Assert.AreEqual((EnumJobRunResult.NothingToDo, null), (run.Result, run.Message));
        Assert.AreEqual(0, model.Calls);
        Assert.IsNull(await StoredStateAsync());
    }

    [TestMethod]
    public async Task WithoutTheRecommendedLlm_ItWaits_AndDoesNotTakeItsLease()
    {
        await SaveAsync(Schedule("Team week"));
        var (engine, model, _) = Installation();

        await engine.TickAsync();

        var slot = engine.Snapshot().Single();
        Assert.AreEqual((EnumJobState.Waiting, JobTexts.NoRecommendedLlm), (slot.State, slot.Reason));
        Assert.AreEqual(0, model.Calls);
    }

    [TestMethod]
    public async Task TheDueOnes_OneInEachRun_KeptInNotes_AndEmailed()
    {
        await SetLlmAsync();
        await AddNoteInPeriodAsync("Server purchase", $"We chose the Dell R750. {Words(150)}");
        var week = await SaveAsync(Schedule("Team week", "ana@example.com", "luis@example.com"));
        var month = await SaveAsync(Schedule("Quiet"));
        var (engine, _, email) = Installation();
        var runs = Runs(engine);

        await engine.TickAsync();
        await JobTestWaits.Until(() => engine.Snapshot().Single().State == EnumJobState.Scheduled, "the runs end");

        lock (runs)
        {
            Assert.AreEqual(2, runs.Count, string.Join(" | ", runs));
            Assert.AreEqual(EnumJobRunResult.MoreWork, runs[0].Item1, "one more is due");
            Assert.AreEqual(EnumJobRunResult.Done, runs[1].Item1);
            StringAssert.Contains(runs[0].Item2, "Team week: note #");
            StringAssert.EndsWith(runs[0].Item2, ", emailed to 2");
        }
        var states = (await service.Summaries.GetScheduledSummariesAsync()).Entity.States;
        var state = states.Single(s => s.ScheduleId == week.ScheduleId);
        Assert.AreEqual((EnumScheduledSummaryResult.Done, 1, 2, null), (state.Result, state.Attempts, state.EmailedTo, state.EmailError));
        var (from, to) = ScheduledSummaryRules.Period(EnumScheduleFrequency.Weekly, ScheduledSummaryRules.OccurrenceAtOrBefore(week, now));
        Assert.AreEqual((from, to), (state.PeriodFrom, state.PeriodTo));
        var note = (await service.Notes.GetAsync(state.NoteId!.Value)).Entity;
        Assert.AreEqual($"Team week: {from:dd/MM/yyyy} - {to:dd/MM/yyyy}", note.Topic);
        Assert.AreEqual(EnumScheduledSummaryResult.Done, states.Single(s => s.ScheduleId == month.ScheduleId).Result);

        var sent = email.Sent.ToList();
        CollectionAssert.AreEqual(new[] { "ana@example.com", "luis@example.com" }, sent.Select(s => s.To).ToList(), "the one without addresses is not emailed");
        Assert.AreEqual(note.Topic, sent[0].Subject);
        StringAssert.Contains(sent[0].Body, $"note <b>#{note.NoteNumber}</b>");
        StringAssert.Contains(sent[0].Body, "<h2");

        // Done: nothing more until its next time.
        var again = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ScheduledSummaries)).Within();
        Assert.AreEqual(EnumJobRunResult.NothingToDo, again.Result);
    }

    [TestMethod]
    public async Task TheEmailThatFails_OrNoAccount_DoesNotLoseTheNote()
    {
        await SetLlmAsync();
        var (engine, _, email) = await ReadyAsync(Installation());
        await AddNoteInPeriodAsync("Server purchase", $"We chose the Dell R750. {Words(150)}");
        await SaveAsync(Schedule("Team week", "down@example.com"));
        email.FailTo = "down@example.com";

        var run = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ScheduledSummaries)).Within();

        Assert.AreEqual((EnumJobRunResult.Done, 1), (run.Result, run.Failures), run.Message);
        StringAssert.Contains(run.Message, "not emailed: The SMTP server is not available.");
        var state = (await service.Summaries.GetScheduledSummariesAsync()).Entity.States.Single();
        Assert.AreEqual((EnumScheduledSummaryResult.Done, 0, "The SMTP server is not available."), (state.Result, state.EmailedTo, state.EmailError));
        Assert.IsNotNull(state.NoteId);

    }

    [TestMethod]
    public async Task WithoutAnEmailAccount_TheNoteIsKept_WithItsWords()
    {
        await SetLlmAsync();
        var (engine, _, email) = await ReadyAsync(Installation(account: false));
        await AddNoteInPeriodAsync("Server purchase", $"We chose the Dell R750. {Words(150)}");
        await SaveAsync(Schedule("Team week", "ana@example.com"));

        var run = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ScheduledSummaries)).Within();

        Assert.AreEqual((EnumJobRunResult.Done, 1), (run.Result, run.Failures), run.Message);
        var state = (await service.Summaries.GetScheduledSummariesAsync()).Entity.States.Single();
        Assert.AreEqual(("No account here", 0), (state.EmailError, email.Sent.Count));
        Assert.IsNotNull(state.NoteId);
    }

    [TestMethod]
    public async Task APeriodThatFails_IsTriedThreeTimes_ThenItWaits()
    {
        await SetLlmAsync();
        var (engine, _, _) = await ReadyAsync(Installation(model: new FakeModel(_ => throw new InvalidOperationException("The model is down."))));
        await AddNoteInPeriodAsync("Server purchase", $"We chose the Dell R750. {Words(150)}");
        await SaveAsync(Schedule("Team week"));

        for (var attempt = 1; attempt <= ScheduledSummaryRules.MaxAttempts; attempt++)
        {
            var run = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ScheduledSummaries)).Within();
            Assert.AreEqual(EnumJobRunResult.Failed, run.Result, run.Message);
            var state = (await service.Summaries.GetScheduledSummariesAsync()).Entity.States.Single();
            Assert.AreEqual((EnumScheduledSummaryResult.Failed, attempt), (state.Result, state.Attempts));
        }
        var waits = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ScheduledSummaries)).Within();
        Assert.AreEqual(EnumJobRunResult.NothingToDo, waits.Result, "until the next period or «Run now»");
    }

    [TestMethod]
    public async Task Canceled_TheAttemptDoesNotCount_AndItIsMadeInTheNextRun()
    {
        await SetLlmAsync();
        KntJobEngine? running = null;
        var jobId = Guid.Empty;
        var canceled = false;
        var (engine, _, _) = await ReadyAsync(Installation(model: new FakeModel(request =>
        {
            if (!canceled)
            {
                canceled = true;
                running!.Cancel(jobId);
            }
            return AnswerOf(request);
        })));
        running = engine;
        await AddNoteInPeriodAsync("Server purchase", $"We chose the Dell R750. {Words(150)}");
        await SaveAsync(Schedule("Team week"));

        jobId = engine.RunNow(RepositoryId, JobKinds.ScheduledSummaries);
        var run = await engine.CompletionAsync(jobId).Within();

        Assert.AreEqual(EnumJobRunResult.Canceled, run.Result, run.Message);
        var state = (await service.Summaries.GetScheduledSummariesAsync()).Entity.States.Single();
        Assert.AreEqual((EnumScheduledSummaryResult.None, 0, null), (state.Result, state.Attempts, state.NoteId));
        run = await engine.CompletionAsync(engine.RunNow(RepositoryId, JobKinds.ScheduledSummaries)).Within();
        Assert.AreEqual(EnumJobRunResult.Done, run.Result, run.Message);
        Assert.AreEqual(1, (await service.Summaries.GetScheduledSummariesAsync()).Entity.States.Single().Attempts);
    }

    [TestMethod]
    public async Task OnlyOneInstallation_MakesThem_TheOneWithItsLease()
    {
        await SetLlmAsync();
        var (laptop, _, _) = await ReadyAsync(Installation("laptop"));
        await AddNoteInPeriodAsync("Server purchase", $"We chose the Dell R750. {Words(150)}");
        await SaveAsync(Schedule("Team week"));
        var second = new KntService(fixture.Db.CreateRepository("Dapper"), activateMessageBroker: false) { EmbeddingGenerators = fixture.Models };
        others.Add(second);
        Resources(second);
        var (server, serverModel, _) = Installation("server", target: second);

        await laptop.CompletionAsync(laptop.RunNow(RepositoryId, JobKinds.ScheduledSummaries)).Within();
        await server.TickAsync();

        var slot = server.Snapshot().Single();
        Assert.AreEqual(EnumJobState.Waiting, slot.State);
        StringAssert.StartsWith(slot.Reason, "Another computer keeps this job (PC-laptop");
        Assert.AreEqual(0, serverModel.Calls);
        Assert.AreEqual(EnumScheduledSummaryResult.Done, (await service.Summaries.GetScheduledSummariesAsync()).Entity.States.Single().Result);

        // «Run now» asked where the lease is not: the notice says who makes it.
        second.JobHost = new TestJobHost("server");
        var notice = await second.Summaries.RunScheduledSummaryNowAsync((await service.Summaries.GetScheduledSummariesAsync()).Entity.Schedules.Single().ScheduleId);
        StringAssert.StartsWith(notice.Entity, "It is made by another computer: PC-laptop");
    }

    #endregion

    #region Helpers

    private (KntJobEngine Engine, FakeModel Model, FakeEmailSender Email) Installation(string installationId = "laptop", FakeModel? model = null,
        bool account = true, KntService? target = null)
    {
        target ??= service;
        model ??= Answers();
        var email = new FakeEmailSender();
        var host = new TestJobHost(installationId);
        host.Add(RepositoryId, target);
        target.JobHost = host;
        var engine = new KntJobEngine(host);
        var chatModel = model;
        engine.Register(new ScheduledSummariesJob(() => [Provider], _ => chatModel, () => account ? Account : null, email, "No account here",
            () => now));
        engines.Add(engine);
        return (engine, model, email);
    }

    // The installation takes the lease of the job before anything is due (a run without schedules does nothing): «Run now» then runs here.
    private static async Task<(KntJobEngine Engine, FakeModel Model, FakeEmailSender Email)> ReadyAsync(
        (KntJobEngine Engine, FakeModel Model, FakeEmailSender Email) installation)
    {
        await installation.Engine.TickAsync();
        await JobTestWaits.Until(() => installation.Engine.Snapshot().Single().State == EnumJobState.Scheduled, "its first run ends");
        return installation;
    }

    // The answers of the model to the calls of a period summary.
    private static FakeModel Answers() => new(AnswerOf);

    private static string AnswerOf(string request) =>
        request.Contains("<note number=") ? ""
        : request.Contains("Write the part of the summary") ? "The server was chosen."
        : request.Contains("executive summary") ? "Essential: the server."
        : request.Contains("still open") ? "Nothing is open."
        : "- Chosen";

    // The result and message of each run, in order (MoreWork: Ready again; the last one, Scheduled, once for each end).
    private static List<(EnumJobRunResult, string)> Runs(KntJobEngine engine)
    {
        var runs = new List<(EnumJobRunResult, string)>();
        var ends = new HashSet<DateTime?>();
        engine.Changed += snapshot =>
        {
            if (snapshot.Kind != JobKinds.ScheduledSummaries || snapshot.Result is not EnumJobRunResult result)
                return;
            lock (runs)
                if (snapshot.State == EnumJobState.Ready || snapshot.State == EnumJobState.Scheduled && ends.Add(snapshot.Ended))
                    runs.Add((result, snapshot.Message));
        };
        return runs;
    }

    // A weekly schedule on today's day of the week at 00:00, so that a week ahead its last time has come.
    private ScheduledSummaryDto Schedule(string name, params string[] addresses) => new()
    {
        Name = name, Frequency = EnumScheduleFrequency.Weekly, DayOfWeek = DateTime.Now.DayOfWeek, TimeOfDayMinutes = 0, Words = 300,
        Language = "English", EmailAddresses = addresses.ToList()
    };

    private async Task<ScheduledSummaryDto> SaveAsync(ScheduledSummaryDto schedule)
    {
        var list = (await service.Summaries.GetScheduledSummariesAsync()).Entity.Schedules;
        list.Add(schedule);
        var saved = await service.Summaries.SaveScheduledSummariesAsync(new ScheduledSummariesDto { Schedules = list });
        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        return saved.Entity.Schedules.Single(s => s.Name == schedule.Name);
    }

    // A note of the period the schedules summarize a week ahead: the one of their last time, not the one of now (tested on a Sunday, now is a
    // Monday, already in the next week, and the note was out of the period).
    private async Task AddNoteInPeriodAsync(string topic, string description)
    {
        var (from, _) = ScheduledSummaryRules.Period(EnumScheduleFrequency.Weekly, ScheduledSummaryRules.OccurrenceAtOrBefore(Schedule("Any"), now));
        var note = await service.Repository.Notes.AddAsync(new NoteDto
        {
            NoteId = Guid.NewGuid(), Topic = topic, Description = description, FolderId = fixture.HomeId,
            CreationDateTime = from, ModificationDateTime = from.AddDays(1).AddHours(12)
        });
        Assert.IsTrue(note.IsValid, note.ErrorMessage);
    }

    private async Task SetLlmAsync()
    {
        var res = await service.SystemValues.SaveRepositoryAiModelsAsync(new RepositoryAiModelsDto
        {
            EmbeddingModel = SemanticIndexFixture.Model, LlmModel = "fake-llm"
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
    }

    private async Task TurnOffAsync()
    {
        var res = await service.Jobs.SaveSettingsAsync(new JobsSettingsDto
        {
            Jobs = { new JobSettingsDto { Kind = JobKinds.ScheduledSummaries, Enabled = false, Schedule = new JobScheduleDto { EveryMinutes = 15 } } }
        });
        Assert.IsTrue(res.IsValid, res.ErrorMessage);
    }

    private async Task<string?> StoredStateAsync() =>
        (await service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiScheduledSummariesStateKey)).Entity?.Value;

    private void Resources(KntService target)
    {
        target.Repository.RepositoryRef.ResourcesContainer = "KntResources";
        target.Repository.RepositoryRef.ResourcesContainerRootPath = rootPath;
        target.Repository.RepositoryRef.ResourcesContainerRootUrl = "http://intranet/KNote";
    }

    private static string Words(int count) => string.Join(" ", Enumerable.Range(1, count).Select(i => $"word{i}"));

    // Answers by what it is asked (the last user message).
    private sealed class FakeModel(Func<string, string> answer) : IChatClient
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The summaries stream.");

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            var request = messages.Last(m => m.Role == ChatRole.User).Text;
            await Task.Yield();
            var text = answer(request);
            cancellationToken.ThrowIfCancellationRequested();
            yield return new ChatResponseUpdate(ChatRole.Assistant, text);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    #endregion
}
