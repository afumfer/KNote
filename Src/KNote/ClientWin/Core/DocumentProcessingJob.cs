using KNote.Ai;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Core;

/// <summary>
/// The extended summaries, the translations (2.1b) and the period summaries (2.5) of ClientWin (KNote Atlas, stage 2, CU-43, D18): several,
/// one after another (T.3a, T24), each a job of the Ai lane of the app's engine (one job at a time in the lane: with another one running, it
/// waits in the queue). At most DocumentProcessRules.MaxPerUser queued or running; asking again for exactly the same (the whole request and
/// the model, T27) gives the run there is. Like ResourceProcessingJob, it belongs to the Store, not to the window that starts a run; each
/// window follows its own (Find, FindPeriod, T30) and the last DocumentProcessRules.KeepFinished finished ones are kept. The progress of each
/// run is published on Store.Events (DocumentProcessingProgressChanged, on the UI thread, a few times a second at most; also when its place
/// in the queue changes). Each runs in the thread pool with the repository's service (the app's user and role). Canceled when the app
/// closes: nothing of a summary is kept (what was translated, is). When a run keeps a note in a repository with a semantic index, it
/// starts the update of the index.
/// </summary>
public class DocumentProcessingJob
{
    private static readonly TimeSpan PublishInterval = TimeSpan.FromMilliseconds(250);

    private readonly DomainEventBus _events;
    private readonly SemanticIndexJob _semanticIndex;
    private readonly DesktopJobs _jobs;
    private readonly object _lock = new();
    // The runs, the newest first.
    private readonly List<DocumentProcessRun> _runs = new();
    private SynchronizationContext _uiContext;

    public DocumentProcessingJob(DomainEventBus events, SemanticIndexJob semanticIndex, DesktopJobs jobs)
    {
        _events = events;
        _semanticIndex = semanticIndex;
        _jobs = jobs;
        // Another job of the Ai lane that starts or ends moves the places of the queued runs (on the UI thread).
        _events.Subscribe<JobChanged>(OnJobChanged);
    }

    /// <summary>The runs, the newest first (the queued and running ones and the last finished ones).</summary>
    public IReadOnlyList<DocumentProcessRun> Runs
    {
        get { lock (_lock) return _runs.ToList(); }
    }

    /// <summary>Some run is queued or running.</summary>
    public bool IsRunning => Runs.Any(r => r.IsRunning);

    /// <summary>The progress of the newest run (also when it has ended), or null without any.</summary>
    public DocumentProcessProgressDto Progress => Runs.FirstOrDefault()?.Progress;

    // The runs of the main window's status bar: the one running (or the first one waiting) and how many more wait; null without any.
    public string StatusBarText
    {
        get
        {
            var live = Runs.Where(r => r.IsRunning).Reverse().ToList();
            if (live.Count == 0)
                return null;
            var shown = live.FirstOrDefault(r => r.Progress?.Phase != EnumDocumentProcessPhase.Queued) ?? live[0];
            var text = StatusBarTextOf(shown.Progress);
            return live.Count > 1 ? string.Format(WinTexts.DocumentProcessingJob_Queued, text, live.Count - 1) : text;
        }
    }

    // The tasks of the runs (for the tests): all of them end.
    internal Task Completion
    {
        get { lock (_lock) return Task.WhenAll(_runs.Select(r => r.Completion)); }
    }

    // The run itself (the tests give their own; by default, AiDocumentProcessor with a client of the provider).
    internal Func<IKntService, AiProviderRef, DocumentProcessRequestDto, IProgress<DocumentProcessProgressDto>, CancellationToken,
        Task<Result<DocumentProcessProgressDto>>> Runner { get; set; } = (service, provider, request, progress, cancellationToken) =>
            AiDocumentProcessor.ProcessAsync(service, p => AiChatClientFactory.Create(p), provider, request, progress, service.Logger, cancellationToken);

    /// <summary>
    /// The run a window of a document follows (T30): the one of this document and kind of the repository queued or running or, without
    /// any, the newest finished one; null if there is none.
    /// </summary>
    public DocumentProcessRun Find(IKntService service, Guid resourceId, EnumDocumentProcessKind kind) =>
        Follow(r => r.IsOf(service) && r.Request.Kind == kind && kind != EnumDocumentProcessKind.PeriodSummary && r.Request.ResourceId == resourceId);

    /// <summary>The run the section «Period summary» of the repository follows (T30), as Find.</summary>
    public DocumentProcessRun FindPeriod(IKntService service) =>
        Follow(r => r.IsOf(service) && r.Request.Kind == EnumDocumentProcessKind.PeriodSummary);

    /// <summary>The run the section «Extract knowledge» of the repository follows (5.2), as Find.</summary>
    public DocumentProcessRun FindExtraction(IKntService service) =>
        Follow(r => r.IsOf(service) && r.Request.Kind == EnumDocumentProcessKind.Extraction);

    /// <summary>The run the section «Knowledge base» of the repository follows (5.4a): a card written, as Find.</summary>
    public DocumentProcessRun FindCard(IKntService service) =>
        Follow(r => r.IsOf(service) && r.Request.Kind == EnumDocumentProcessKind.KnowledgeCard);

    /// <summary>
    /// Queues the summary or the translation of a document, or a period summary, of the repository of the service with this model: the run
    /// there is if exactly the same one is queued or running; an error with DocumentProcessRules.MaxPerUser queued or running (T24).
    /// hasSemanticIndex: whether to update the index when it ends. On the UI thread (its progress is published there).
    /// </summary>
    public Result<DocumentProcessRun> Start(IKntService service, string repositoryName, AiProviderRef provider, DocumentProcessRequestDto request,
        bool hasSemanticIndex)
    {
        var key = $"{provider?.Alias}|{provider?.Model}|{DocumentProcessRules.RunKey(request)}";
        DocumentProcessRun run;
        lock (_lock)
        {
            var same = _runs.FirstOrDefault(r => r.IsRunning && r.IsOf(service) && r.Key == key);
            if (same != null)
                return new Result<DocumentProcessRun>(same);
            if (!DocumentProcessRules.CanQueue(_runs.Count(r => r.IsRunning)))
            {
                var tooMany = new Result<DocumentProcessRun>();
                tooMany.AddErrorMessage(SummaryTexts.TooMany);
                return tooMany;
            }

            run = new DocumentProcessRun(this, service, repositoryName, request, key, new DocumentProcessProgressDto
            {
                Kind = request.Kind, RepositoryName = repositoryName, ResourceId = request.ResourceId, Model = provider?.Model,
                // An extraction (stage 5) is named by its request, cut, while it waits.
                FileName = request.Kind == EnumDocumentProcessKind.Extraction ? ExtractionDocument.Topic(request.Extraction?.Request) : null,
                Phase = _jobs.AiLaneBusy ? EnumDocumentProcessPhase.Queued : EnumDocumentProcessPhase.Preparing
            });
            _runs.Insert(0, run);
            ForgetOldRuns();
        }
        _uiContext = SynchronizationContext.Current;

        // A job of the Ai lane of the app's engine (T.2a): off the UI thread, and in the panel; one per run (its key is the owner).
        var cancellation = run.Cancellation;
        var (jobId, completion) = _jobs.RunOwn(JobKinds.DocumentProcess, service, key, cancellation,
            toEngine => { run.ToEngine = toEngine; return RunAsync(run, provider, hasSemanticIndex); },
            notRun: () =>
            {
                run.SetProgress(p => p.Phase = EnumDocumentProcessPhase.Canceled);
                run.IsRunning = false;
                cancellation.Dispose();
                Publish(run, force: true);
            });
        run.JobId = jobId;
        run.Completion = completion;
        Publish(run, force: true);
        return new Result<DocumentProcessRun>(run);
    }

    /// <summary>Cancels one run (only this one: the others go on).</summary>
    public void Cancel(DocumentProcessRun run) => run?.Cancel();

    /// <summary>The app closes: every run queued or running is canceled.</summary>
    public void CancelAll()
    {
        foreach (var run in Runs.Where(r => r.IsRunning))
            run.Cancel();
    }

    internal int QueuePositionOf(DocumentProcessRun run) => _jobs.QueuePositionOf(run.JobId);

    internal void CancelJob(DocumentProcessRun run)
    {
        if (run.JobId != Guid.Empty)
            _jobs.Engine.Cancel(run.JobId);
    }

    private DocumentProcessRun Follow(Func<DocumentProcessRun, bool> mine)
    {
        var runs = Runs.Where(mine).ToList();
        return runs.FirstOrDefault(r => r.IsRunning) ?? runs.FirstOrDefault();
    }

    // Under the lock: the finished runs beyond KeepFinished (the oldest) are forgotten.
    private void ForgetOldRuns()
    {
        var finished = _runs.Where(r => !r.IsRunning).Skip(DocumentProcessRules.KeepFinished).ToList();
        foreach (var run in finished)
            _runs.Remove(run);
    }

    private async Task<KntJobOutcome> RunAsync(DocumentProcessRun run, AiProviderRef provider, bool hasSemanticIndex)
    {
        var request = run.Request;
        // Its turn in the Ai lane: no longer queued.
        run.SetProgress(p =>
        {
            if (p.Phase == EnumDocumentProcessPhase.Queued)
                p.Phase = EnumDocumentProcessPhase.Preparing;
        });
        Publish(run, force: true);
        run.ToEngine?.Invoke(AtlasJobProgress.Of(run.Progress));

        DocumentProcessProgressDto final;
        // What it writes is KNote's work for the user, for the history (H11): the service is the app's, shared with the editors.
        using var origin = KntHistoryOrigin.Begin(EnumHistoryOrigin.KNote);
        try
        {
            var result = await Runner(run.Service, provider, request, new Reporter(this, run), run.Cancellation.Token);
            final = result.Entity ?? new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Failed, Message = result.ErrorMessage };
            if (!result.IsValid && final.Phase != EnumDocumentProcessPhase.Failed)
            {
                final.Phase = EnumDocumentProcessPhase.Failed;
                final.Message = result.ErrorMessage;
            }
        }
        catch (Exception ex)
        {
            final = new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Failed, Message = ex.InnerException?.Message ?? ex.Message };
        }

        final.Kind = request.Kind;
        final.RepositoryName = run.RepositoryName;
        final.ResourceId = request.ResourceId;
        run.SetProgress(final);
        run.IsRunning = false;
        run.Cancellation.Dispose();

        // The new note (also what was translated of a translation canceled), for the search by meaning (on the UI thread, as a click).
        if (final.NoteId != null && hasSemanticIndex)
            Post(() => _semanticIndex.Start(run.Service, run.RepositoryName, rebuild: false, cause: AtlasJobProgress.AfterNote(final.NoteNumber)));
        Publish(run, force: true);
        return KntAtlasOutcomes.Of(final);
    }

    private void Report(DocumentProcessRun run, DocumentProcessProgressDto progress)
    {
        progress.RepositoryName = run.RepositoryName;
        run.SetProgress(progress);
        Publish(run, force: false);
        run.ToEngine?.Invoke(AtlasJobProgress.Of(progress));
    }

    private void Publish(DocumentProcessRun run, bool force)
    {
        if (!force && DateTime.UtcNow - run.LastPublished < PublishInterval)
            return;
        run.LastPublished = DateTime.UtcNow;

        Post(() => _events.Publish(new DocumentProcessingProgressChanged(this, run)));
    }

    private void OnJobChanged(JobChanged change)
    {
        if (change.Job.Lane != EnumJobLane.Ai)
            return;
        foreach (var run in Runs.Where(r => r.IsRunning && r.Progress?.Phase == EnumDocumentProcessPhase.Queued))
            _events.Publish(new DocumentProcessingProgressChanged(this, run));
    }

    private void Post(Action action)
    {
        if (_uiContext != null)
            _uiContext.Post(_ => action(), null);
        else
            action();
    }

    private static string StatusBarTextOf(DocumentProcessProgressDto progress)
    {
        if (progress == null)
            return null;
        if (progress.Phase == EnumDocumentProcessPhase.Translating)
            return progress.Page is int page
                ? string.Format(WinTexts.DocumentProcessingJob_TranslatingPage, progress.FileName, page, progress.PagesCount)
                : string.Format(WinTexts.DocumentProcessingJob_Translating, progress.FileName, progress.CallsDone, progress.CallsTotal);
        var what = progress.Kind switch
        {
            EnumDocumentProcessKind.Translate => WinTexts.DocumentProcessingJob_Translation,
            EnumDocumentProcessKind.PeriodSummary => WinTexts.RepositoryPeriodSummaryForm_Text,
            EnumDocumentProcessKind.Extraction => WinTexts.DocumentProcessingJob_Extraction,
            EnumDocumentProcessKind.KnowledgeCard => WinTexts.DocumentProcessingJob_KnowledgeCard,
            _ => WinTexts.LongDocumentSummaryForm_Text
        };
        // An extraction (stage 5): its request, cut, between quotes.
        var of = progress.Kind is EnumDocumentProcessKind.Extraction or EnumDocumentProcessKind.KnowledgeCard
            ? (string.IsNullOrWhiteSpace(progress.FileName) ? what : $"{what} «{progress.FileName}»")
            : string.Format(WinTexts.DocumentProcessingJob_WhatOf, what, progress.FileName ?? WinTexts.DocumentProcessingJob_ADocument);
        return progress.Phase is EnumDocumentProcessPhase.Reading or EnumDocumentProcessPhase.Joining or EnumDocumentProcessPhase.Writing
            ? $"{of}: {progress.CallsDone}/{progress.CallsTotal}"
            : $"{of}: {(progress.Phase == EnumDocumentProcessPhase.FindingSources ? "finding the notes" : progress.Phase.ToString().ToLowerInvariant())}";
    }

    private sealed class Reporter : IProgress<DocumentProcessProgressDto>
    {
        private readonly DocumentProcessingJob _job;
        private readonly DocumentProcessRun _run;
        public Reporter(DocumentProcessingJob job, DocumentProcessRun run) => (_job, _run) = (job, run);
        public void Report(DocumentProcessProgressDto value) => _job.Report(_run, value);
    }
}

/// <summary>
/// One extended summary, translation or period summary of Store.DocumentProcessing (T.3a, T24): its repository, what was asked for, its
/// progress (with its place in the queue while it waits) and its cancellation. The window that started it, or one opened later for the
/// same document, follows it.
/// </summary>
public sealed class DocumentProcessRun
{
    private readonly DocumentProcessingJob _owner;
    private readonly object _lock = new();
    private DocumentProcessProgressDto _progress;

    internal DocumentProcessRun(DocumentProcessingJob owner, IKntService service, string repositoryName, DocumentProcessRequestDto request,
        string key, DocumentProcessProgressDto progress)
    {
        _owner = owner;
        Service = service;
        RepositoryName = repositoryName;
        Request = request;
        Key = key;
        _progress = progress;
    }

    public IKntService Service { get; }

    public string RepositoryName { get; }

    public DocumentProcessRequestDto Request { get; }

    /// <summary>The job in the app's engine.</summary>
    public Guid JobId { get; internal set; }

    /// <summary>Queued or running.</summary>
    public bool IsRunning { get; internal set; } = true;

    /// <summary>A copy of its last progress; queued, with its place in the queue of the Ai lane.</summary>
    public DocumentProcessProgressDto Progress
    {
        get
        {
            DocumentProcessProgressDto copy;
            lock (_lock)
                copy = _progress?.Copy();
            if (copy == null)
                return null;
            copy.JobId = JobId;
            if (copy.Phase == EnumDocumentProcessPhase.Queued)
                copy.QueuePosition = _owner.QueuePositionOf(this);
            return copy;
        }
    }

    public bool IsOf(IKntService service) => Service != null && service != null && Service.IdServiceRef == service.IdServiceRef;

    /// <summary>Queued, it leaves the queue (it never runs); running, it is asked to stop.</summary>
    public void Cancel()
    {
        _owner.CancelJob(this);
        try
        {
            Cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    internal string Key { get; }

    internal CancellationTokenSource Cancellation { get; } = new();

    internal Task Completion { get; set; } = Task.CompletedTask;

    internal Action<AtlasJobProgress.Line> ToEngine { get; set; }

    internal DateTime LastPublished { get; set; }

    internal void SetProgress(DocumentProcessProgressDto progress)
    {
        lock (_lock)
            _progress = progress;
    }

    internal void SetProgress(Action<DocumentProcessProgressDto> change)
    {
        lock (_lock)
            change(_progress);
    }
}
