using System;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace KNote.Server.Helpers;

/// <summary>
/// The "Alarms" configuration section: how often the web app checks the user's Application info alarms, and the
/// job that sends the Email alarms (off by default: ClientWin may be sending them, see EmailAlarmsJob).
/// </summary>
public class AlarmsConfig
{
    public int AppInfoCheckSeconds { get; set; } = 60;

    public EmailAlarmsConfig Email { get; set; } = new();

    // Between 15 seconds and an hour, whatever is configured.
    public int CheckSeconds => Math.Clamp(AppInfoCheckSeconds, 15, 3600);
}

public class EmailAlarmsConfig
{
    public bool Enabled { get; set; }

    public int IntervalSeconds { get; set; } = 60;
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
/// Sends the Email alarms of every user of each repository of the Server, without a browser open: a periodic job of the light lane of the
/// Server's engine (KNote's background jobs, T.2a; before, EmailAlarmsService), every Alarms:Email:IntervalSeconds in whole minutes (T13:
/// 1 at least). Each due one, consumed (Notes.ConsumeAllUsersDueAlarmsAsync: sent once, also with ClientWin sending them), is sent to its
/// user's email through the Server's SMTP account (the "Email" section) with the same email as ClientWin (KntAlarmEmail). An email that
/// fails is logged and the others go on. When the SMTP server fails, the alarm is put back as it was, to be sent the next time; a user
/// without an email is a permanent failure, written in the alarm's comment (as ClientWin does). It runs without a user (the Server's
/// services don't enforce authorization). Off unless Alarms:Email:Enabled, read each time (KNote Local turns it on and off), and without
/// the "Email" section it consumes nothing: the job waits with its reason.
/// </summary>
public class EmailAlarmsJob : IKntJob, IKntJobCondition
{
    private readonly KntRepositories _repositories;
    private readonly IEmailSender _sender;
    private readonly IOptions<EmailConfig> _email;
    private readonly IOptions<AlarmsConfig> _config;
    private readonly ILogger<EmailAlarmsJob> _logger;

    public EmailAlarmsJob(KntRepositories repositories, IEmailSender sender, IOptions<EmailConfig> email,
        IOptions<AlarmsConfig> config, ILogger<EmailAlarmsJob> logger)
    {
        _repositories = repositories;
        _sender = sender;
        _email = email;
        _config = config;
        _logger = logger;
    }

    public string Kind => JobKinds.EmailAlarms;

    public KntJobTraits Traits { get; } = new(EnumJobScope.Repository, EnumJobLane.Light, EnumJobPriority.Maintenance,
        NeedsLease: false, Periodic: true, RunsOn: EnumJobHosts.Server);

    // Its interval, in whole minutes (the engine looks every 30 s).
    public JobSettingsDto DefaultSettings => new()
    {
        Schedule = new JobScheduleDto { EveryMinutes = Math.Max(1, (int)Math.Round(Math.Clamp(_config.Value.Email.IntervalSeconds, 15, 3600) / 60.0)) }
    };

    public string CannotRun(Guid? repositoryId)
    {
        if (!_config.Value.Email.Enabled)
            return "Off in this Server (Alarms:Email:Enabled)";
        var email = _email.Value;
        return string.IsNullOrWhiteSpace(email.Host) || string.IsNullOrWhiteSpace(email.FromAddress)
            ? "The \"Email\" section of this Server (Host, FromAddress) is not configured"
            : null;
    }

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        if (CannotRun(context.RepositoryId) is string reason)
            return KntJobOutcome.NothingToDo(reason);
        var (sent, failed) = await SendDueAlarmsAsync(context.Service, SmtpSettings.FromConfig(_email.Value));
        return sent == 0 && failed == 0 ? KntJobOutcome.NothingToDo()
            : new KntJobOutcome(failed > 0 && sent == 0 ? EnumJobRunResult.Failed : EnumJobRunResult.Done,
                $"{sent} sent{(failed > 0 ? $", {failed} not sent" : "")}", sent, failed);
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

    // The due Email alarms of the repository of the service: how many were sent and how many could not be.
    private async Task<(int Sent, int Failed)> SendDueAlarmsAsync(IKntService service, SmtpSettings settings)
    {
        var due = await service.Notes.ConsumeAllUsersDueAlarmsAsync(EnumNotificationType.Email);
        if (!due.IsValid)
            throw new InvalidOperationException($"The Email alarms could not be read: {due.ErrorMessage}");

        var (sent, failed) = (0, 0);
        foreach (var message in due.Entity)
        {
            try
            {
                if (await SendAsync(service, message, settings))
                    sent++;
                else
                    failed++;
            }
            catch (Exception ex)
            {
                failed++;
                _logger.LogError(ex, "The Email alarm {message} could not be sent.", message.KMessageId);
            }
        }
        return (sent, failed);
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
