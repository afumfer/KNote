using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Server.Local;
using KNote.Service.Core;
using KNote.Service.Jobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace KNote.Server.Helpers;

/// <summary>
/// The "Alarms" configuration section: how often the web app checks the user's Application info alarms. The Email alarms are a job of
/// each repository (EmailAlarmsJob), turned on and scheduled in its settings (Background jobs › Scheduled › Settings), not here (T40).
/// </summary>
public class AlarmsConfig
{
    public int AppInfoCheckSeconds { get; set; } = 60;

    // Between 15 seconds and an hour, whatever is configured.
    public int CheckSeconds => Math.Clamp(AppInfoCheckSeconds, 15, 3600);
}

public static class KntAlarms
{
    public static IServiceCollection KntAddAlarms(this IServiceCollection services, IConfiguration configuration)
    {
        // Bound when used (the in-process tests can override it).
        services.Configure<AlarmsConfig>(configuration.GetSection("Alarms"));
        // A job of the Server's engine (KntJobsService registers it).
        services.AddSingleton<EmailAlarmsJob>();
        return services;
    }
}

/// <summary>
/// Sends the Email alarms of every user of a repository, without a browser open: a periodic job of the light lane of the Server's engine
/// (KNote's background jobs, T.2a; before, EmailAlarmsService). **Turned on and scheduled in the repository** (T40): off by default (every
/// minute when on), an Admin turns it on in Background jobs › Scheduled › Settings; before, Alarms:Email:Enabled and IntervalSeconds of the
/// Server, no longer read. With a lease: one Server sends the ones of a repository (two Servers on the same database would send them from
/// two accounts). Each due one, consumed (Notes.ConsumeAllUsersDueAlarmsAsync: sent once, also with ClientWin sending them), is sent to
/// its user's email through the Server's SMTP account (the "Email" section) with the same email as ClientWin (KntAlarmEmail). An email that
/// fails is logged and the others go on. When the SMTP server fails, the alarm is put back as it was, to be sent the next time; a user
/// without an email is a permanent failure, written in the alarm's comment (as ClientWin does). It runs without a user (the Server's
/// services don't enforce authorization). Without the Server's email account it consumes nothing: the job waits with its reason (and leaves
/// its lease to a Server that has one).
/// </summary>
public class EmailAlarmsJob : IKntJob, IKntJobCondition
{
    private readonly KntRepositories _repositories;
    private readonly IEmailSender _sender;
    private readonly IOptions<EmailConfig> _email;
    private readonly ILogger<EmailAlarmsJob> _logger;
    private readonly bool _local;

    public EmailAlarmsJob(KntRepositories repositories, IEmailSender sender, IOptions<EmailConfig> email, IConfiguration configuration,
        IServiceProvider services, ILogger<EmailAlarmsJob> logger)
    {
        _repositories = repositories;
        _sender = sender;
        _email = email;
        _logger = logger;
        _local = services.GetService<KntLocalData>() != null;

        // LEGACY(email-alarms-config): the Server's switch and interval of the Email alarms, before they were of each repository (T40).
        if (configuration["Alarms:Email:Enabled"] != null || configuration["Alarms:Email:IntervalSeconds"] != null)
            _logger.LogWarning("Alarms:Email:Enabled and Alarms:Email:IntervalSeconds are no longer used: the Email alarms are turned on and " +
                "scheduled in each repository, in Background jobs › Scheduled › Settings (Admin).");
    }

    public string Kind => JobKinds.EmailAlarms;

    public KntJobTraits Traits { get; } = new(EnumJobScope.Repository, EnumJobLane.Light, EnumJobPriority.Maintenance,
        NeedsLease: true, Periodic: true, RunsOn: EnumJobHosts.Server);

    // Off until an Admin turns them on in the repository: nobody starts sending emails by updating KNote.
    public JobSettingsDto DefaultSettings => new() { Enabled = false, Schedule = new JobScheduleDto { EveryMinutes = 1 } };

    public string CannotRun(Guid? repositoryId)
    {
        var email = _email.Value;
        if (!string.IsNullOrWhiteSpace(email.Host) && !string.IsNullOrWhiteSpace(email.FromAddress))
            return null;
        return _local ? "The email account of this computer is not configured (This computer › Email)"
            : "The email account of this Server is not configured (the \"Email\" section: Host, FromAddress)";
    }

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        // «Run now» of a job turned off in the repository does not send them either.
        if (context.Settings is { Enabled: false })
            return KntJobOutcome.NothingToDo(JobTexts.TurnedOff);
        if (CannotRun(context.RepositoryId) is string reason)
            return KntJobOutcome.NothingToDo(reason);
        var (sent, failed, notes) = await SendDueAlarmsAsync(context.Service, SmtpSettings.FromConfig(_email.Value));
        return sent == 0 && failed == 0 ? KntJobOutcome.NothingToDo()
            : new KntJobOutcome(failed > 0 && sent == 0 ? EnumJobRunResult.Failed : EnumJobRunResult.Done,
                $"{sent} sent{(failed > 0 ? $", {failed} not sent" : "")}", sent, failed, Notes: notes);
    }

    /// <summary>One round of every repository (for the tests): the due Email alarms. The number of emails sent.</summary>
    public async Task<int> SendDueAlarmsAsync(CancellationToken cancellationToken = default)
    {
        var email = _email.Value;
        if (string.IsNullOrWhiteSpace(email.Host) || string.IsNullOrWhiteSpace(email.FromAddress))
        {
            // Nothing is consumed: the alarms wait until the account is configured.
            _logger.LogWarning("The Email alarms are not sent: the \"Email\" section (Host, FromAddress) is not configured.");
            return 0;
        }

        var settings = SmtpSettings.FromConfig(email);
        var sent = 0;
        foreach (var repository in _repositories.All)
        {
            if (cancellationToken.IsCancellationRequested)
                break;
            try
            {
                using var service = _repositories.CreateService(repository, null, null);
                service.Logger = _logger;
                sent += (await SendDueAlarmsAsync(service, settings)).Sent;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The Email alarms of the repository {repository} could not be checked.", repository.RepositoryId);
            }
        }
        return sent;
    }

    // The due Email alarms of the repository of the service: how many were sent and how many could not be, and the notes of the sent
    // ones (the row of the job in the history, T46).
    private async Task<(int Sent, int Failed, List<Guid> Notes)> SendDueAlarmsAsync(IKntService service, SmtpSettings settings)
    {
        var due = await service.Notes.ConsumeAllUsersDueAlarmsAsync(EnumNotificationType.Email);
        if (!due.IsValid)
            throw new InvalidOperationException($"The Email alarms could not be read: {due.ErrorMessage}");

        var (sent, failed) = (0, 0);
        var notes = new List<Guid>();
        foreach (var message in due.Entity)
        {
            try
            {
                if (await SendAsync(service, message, settings))
                {
                    sent++;
                    if (message.NoteId is Guid noteId)
                        notes.Add(noteId);
                }
                else
                    failed++;
            }
            catch (Exception ex)
            {
                failed++;
                _logger.LogError(ex, "The Email alarm {message} could not be sent.", message.KMessageId);
            }
        }
        return (sent, failed, notes);
    }

    private async Task<bool> SendAsync(IKntService service, KMessageDto message, SmtpSettings settings)
    {
        var note = (await service.Notes.GetAsync(message.NoteId ?? Guid.Empty)).Entity;
        var recipient = message.UserId == null ? null : (await service.Users.GetAsync(message.UserId.Value)).Entity;
        if (note == null)
            return false;
        if (string.IsNullOrWhiteSpace(recipient?.EMail))
        {
            await WriteFailureAsync(service, message, "The assigned user has no valid email address.");
            return false;
        }

        var (subject, body) = KntAlarmEmail.Compose(note, message);
        try
        {
            await Task.Run(() => _sender.Send(settings, recipient.EMail, subject, body));
            return true;
        }
        catch (Exception ex)
        {
            // The SMTP server failed: the alarm as it was when due, to be sent the next time.
            _logger.LogWarning(ex, "The Email alarm {message} could not be sent: it will be sent again.", message.KMessageId);
            message.SetIsDirty(true);
            using (KntHistory.NotNoted()) // KNote's own upkeep, not a change of a person's (history)
                await service.Notes.SaveMessageAsync(message);
            return false;
        }
    }

    // In the alarm as it is now (already consumed), so it isn't put back.
    private async Task WriteFailureAsync(IKntService service, KMessageDto message, string reason)
    {
        _logger.LogWarning("The Email alarm {message} could not be sent: {reason}", message.KMessageId, reason);
        var current = (await service.Notes.GetMessageAsync(message.KMessageId)).Entity;
        if (current == null)
            return;
        current.Comment = KntAlarmEmail.FailedComment(current, reason);
        current.SetIsDirty(true);
        using (KntHistory.NotNoted()) // KNote's own upkeep, not a change of a person's (history)
            await service.Notes.SaveMessageAsync(current);
    }
}
