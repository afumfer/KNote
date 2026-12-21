using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using KNote.Ai.Resources;

namespace KNote.Ai.Jobs;

/// <summary>
/// The scheduled summaries (KNote Atlas, stage 3b, B17-B19): the job that goes through the schedules of the repository, in the Ai lane,
/// Maintenance, with a lease, periodic (every 15 minutes), in both apps, on by default (ScheduledSummaries). Each run takes the next due
/// one (TakeScheduledSummaryAsync: the previous week or month, a missed time made once with its last period, three attempts at most),
/// makes it with AiPeriodSummarizer as «Period summary» does (it does not yield halfway: canceled, the attempt does not count and it is
/// made in the next run), emails it to its addresses with the account of this installation (a failure or no account does not lose the
/// note: its error goes to the state of the schedule and to the row of the run, without retries) and returns MoreWork while more are due.
/// The model is the repository's recommended LLM and only that one (IKntJobServiceCondition: without it, or where it is not configured,
/// the job does not take its lease). What each host gives: its chat providers, how to build a client of one, its email account (null:
/// none, with the words that say so) and how to send an email.
/// </summary>
public sealed class ScheduledSummariesJob : IKntJob, IKntJobServiceCondition
{
    private readonly Func<IEnumerable<AiProviderRef>> _chatProviders;
    private readonly Func<AiProviderRef, IChatClient> _chatClients;
    private readonly Func<SmtpSettings> _emailAccount;
    private readonly IEmailSender _emailSender;
    private readonly string _noEmailAccount;
    private readonly Func<DateTime> _clock;

    public ScheduledSummariesJob(Func<IEnumerable<AiProviderRef>> chatProviders, Func<AiProviderRef, IChatClient> chatClients,
        Func<SmtpSettings> emailAccount, IEmailSender emailSender, string noEmailAccount, Func<DateTime> clock = null)
    {
        _chatProviders = chatProviders;
        _chatClients = chatClients;
        _emailAccount = emailAccount ?? (() => null);
        _emailSender = emailSender;
        _noEmailAccount = noEmailAccount ?? AiTexts.ScheduledSummariesJob_ThereIsNoEmailAccountIn;
        _clock = clock ?? (() => DateTime.Now);
    }

    public string Kind => ScheduledSummaries.JobKind;

    public KntJobTraits Traits => ScheduledSummaries.Traits;

    public JobSettingsDto DefaultSettings => ScheduledSummaries.Defaults;

    /// <summary>B18: the repository's recommended LLM, configured in this installation.</summary>
    public async Task<string> CannotRunAsync(IKntService service) =>
        (await AiJobModels.RecommendedLlmAsync(service, _chatProviders).ConfigureAwait(false)).Reason;

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        var service = context.Service;
        if (service == null)
            return KntJobOutcome.Failed(AiTexts.KnowledgeMaintenanceJob_TheRepositoryIsNoLongerOpen);
        if (await ScheduledSummaries.CannotMaintainAsync(service).ConfigureAwait(false) is string reason)
            return KntJobOutcome.NothingToDo(reason);
        var (provider, noModel) = await AiJobModels.RecommendedLlmAsync(service, _chatProviders).ConfigureAwait(false);
        if (provider == null)
            return KntJobOutcome.NothingToDo(noModel);

        var taken = await service.Summaries.TakeScheduledSummaryAsync(_clock()).ConfigureAwait(false);
        if (!taken.IsValid)
            return KntJobOutcome.Failed(taken.ErrorMessage);
        var run = taken.Entity;
        if (run == null)
            return KntJobOutcome.NothingToDo();

        var schedule = run.Schedule;
        var request = new DocumentProcessRequestDto
        {
            Kind = EnumDocumentProcessKind.PeriodSummary,
            Language = schedule.Language,
            Period = new PeriodSummaryRequestDto
            {
                Selection = new NoteSelectionRequestDto
                {
                    From = run.From, To = run.To, FolderId = schedule.FolderId, Keywords = schedule.Keywords, MeaningText = schedule.MeaningText
                },
                Subject = ScheduledSummaryRules.Subject(schedule, run.From, run.To),
                Words = schedule.Words,
                ConceptAttributeIds = schedule.ConceptAttributeIds ?? new()
            }
        };

        Result<DocumentProcessProgressDto> summarized;
        try
        {
            summarized = await AiPeriodSummarizer.SummarizeAsync(service, _chatClients, provider, request, new Progress(context),
                service.Logger, context.Cancel).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (context.Cancel.IsCancellationRequested)
        {
            summarized = new Result<DocumentProcessProgressDto>(new DocumentProcessProgressDto { Phase = EnumDocumentProcessPhase.Canceled });
        }

        var progress = summarized.Entity;
        var state = ScheduledSummaryRules.Copy(run.State);
        state.RunDateTime = _clock();
        if (progress?.Phase == EnumDocumentProcessPhase.Canceled)
        {
            await SaveAsync(service, ScheduledSummaryRules.Canceled(run.State, run.RunNow)).ConfigureAwait(false);
            return KntJobOutcome.Canceled(string.Format(AiTexts.ScheduledSummariesJob_CanceledItIsMadeAgainIn, schedule.Name));
        }
        if (progress?.Phase != EnumDocumentProcessPhase.Completed || progress.NoteId == null)
        {
            state.Result = EnumScheduledSummaryResult.Failed;
            state.Error = !string.IsNullOrWhiteSpace(progress?.Message) ? progress.Message.Trim()
                : summarized.ListErrorMessage.FirstOrDefault() ?? AiTexts.ScheduledSummariesJob_TheSummaryCouldNotBeMade;
            await SaveAsync(service, state).ConfigureAwait(false);
            var attempts = state.Attempts >= ScheduledSummaryRules.MaxAttempts ? "" : string.Format(AiTexts.ScheduledSummariesJob_AttemptOf, state.Attempts, ScheduledSummaryRules.MaxAttempts);
            return KntJobOutcome.Failed($"{schedule.Name}: {state.Error}{attempts}");
        }

        state.Result = EnumScheduledSummaryResult.Done;
        state.NoteId = progress.NoteId;
        state.NoteNumber = progress.NoteNumber;
        state.Error = null;
        state.EmailedTo = 0;
        state.EmailError = null;
        var info = (await service.SystemValues.GetRepositoryInfoAsync().ConfigureAwait(false)).Entity;
        if (schedule.EmailAddresses?.Count > 0)
            (state.EmailedTo, state.EmailError) = await EmailAsync(service, run, progress.NoteId.Value, info).ConfigureAwait(false);

        var due = await SaveAsync(service, state).ConfigureAwait(false);
        var message = string.Format(AiTexts.ScheduledSummariesJob_Note, schedule.Name, NoteCitationLinker.NormalizeMark(info?.CitationMark), progress.NoteNumber)
            + (state.EmailedTo > 0 ? string.Format(AiTexts.ScheduledSummariesJob_EmailedTo, state.EmailedTo) : "")
            + (state.EmailError != null ? string.Format(AiTexts.ScheduledSummariesJob_NotEmailed, state.EmailError) : "");
        return new KntJobOutcome(due > 0 ? EnumJobRunResult.MoreWork : EnumJobRunResult.Done, message, 1,
            state.EmailError != null ? 1 : 0, Notes: new[] { progress.NoteId.Value });
    }

    // B19: the summary to the addresses of the schedule, with the account of this installation. How many it went to, or why it did not go.
    private async Task<(int Sent, string Error)> EmailAsync(IKntService service, ScheduledSummaryRunDto run, Guid noteId, RepositoryInfoDto info)
    {
        var account = _emailAccount();
        if (account == null || _emailSender == null)
            return (0, _noEmailAccount);
        try
        {
            var note = await service.Notes.GetAsync(noteId).ConfigureAwait(false);
            if (!note.IsValid || note.Entity == null)
                return (0, AiTexts.ScheduledSummariesJob_TheNoteOfTheSummaryCould + note.ErrorMessage);
            var description = note.Entity.Description ?? "";
            var html = note.Entity.GetContentTypeExt().ForDescription == "html" ? description : service.Notes.UtilMarkdownToHtml(description);
            var body = ScheduledSummaryRules.EmailHtml(run.Schedule.Name, info?.Name ?? service.RepositoryRef?.Name, run.From, run.To,
                note.Entity.NoteNumber, info?.CitationMark, html);
            _emailSender.Send(account, run.Schedule.EmailAddresses, note.Entity.Topic, body, isBodyHtml: true);
            return (run.Schedule.EmailAddresses.Count, null);
        }
        catch (Exception ex)
        {
            service.Logger?.LogError(ex, "The scheduled summary {schedule} could not be emailed.", run.Schedule.Name);
            return (0, (ex.GetBaseException().Message ?? ex.Message).Trim());
        }
    }

    // How the run ended, in the state of the schedule: how many are still due.
    private async Task<int> SaveAsync(IKntService service, ScheduledSummaryStateDto state)
    {
        var saved = await service.Summaries.SaveScheduledSummaryRunAsync(state, _clock()).ConfigureAwait(false);
        if (!saved.IsValid)
            service.Logger?.LogWarning("The result of a scheduled summary could not be kept: {error}", saved.ErrorMessage);
        return saved.IsValid ? saved.Entity : 0;
    }

    // The progress of the summary to the engine (the column «Progress» of the panel), in the same thread.
    private sealed class Progress : IProgress<DocumentProcessProgressDto>
    {
        private readonly KntJobContext _context;

        public Progress(KntJobContext context) => _context = context;

        public void Report(DocumentProcessProgressDto value)
        {
            if (value == null)
                return;
            var line = AtlasJobProgress.Of(value);
            _context.Report(line.Done, line.Total, line.Text);
        }
    }
}
