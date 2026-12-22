using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Functions;

/// <summary>Every day at 06:00 (see the ReminderSchedule setting) emails people who have not yet answered a trip invitation.</summary>
public sealed class InvitationReminderFunction
{
    private readonly IInvitationReminderService _reminders;
    private readonly IConfiguration _config;
    private readonly ILogger<InvitationReminderFunction> _logger;

    public InvitationReminderFunction(IInvitationReminderService reminders, IConfiguration config, ILogger<InvitationReminderFunction> logger)
    {
        _reminders = reminders;
        _config = config;
        _logger = logger;
    }

    /// <remarks>
    /// NCRONTAB is "second minute hour day month day-of-week". The schedule is read from the ReminderSchedule app setting
    /// so it can change without a redeploy; the default below is 06:00 in the Function App's time zone (WEBSITE_TIME_ZONE).
    /// RunOnStartup stays false, so a restart or a deploy never sends an extra round of emails.
    /// </remarks>
    [Function("InvitationReminder")]
    public async Task Run([TimerTrigger("%ReminderSchedule%", RunOnStartup = false)] TimerInfo timer, CancellationToken ct)
    {
        _logger.LogInformation("Invitation reminder run started. Past due: {PastDue}", timer.IsPastDue);
        var frontend = _config["Frontend:BaseUrl"] ?? "http://localhost:5173";
        var sent = await _reminders.SendRemindersAsync(frontend, ct);
        _logger.LogInformation("Invitation reminder run finished. Emails sent: {Sent}", sent);
    }
}
