using Microsoft.Extensions.Logging;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.ExternalServices.Email;

/// <summary>
/// Development-only sender: writes the message to the log instead of sending it, so reset links can be
/// copied locally. Registered only in Development; a real provider replaces it later.
/// </summary>
public sealed class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        _logger.LogDebug("DEV EMAIL to {To}: {Subject}\n{Body}", toEmail, subject, htmlBody);
        return Task.CompletedTask;
    }
}

/// <summary>Safe default outside Development until a real provider is configured: sends nothing.</summary>
public sealed class NullEmailSender : IEmailSender
{
    private readonly ILogger<NullEmailSender> _logger;

    public NullEmailSender(ILogger<NullEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        _logger.LogWarning("No email provider configured; dropped email '{Subject}'", subject);
        return Task.CompletedTask;
    }
}
