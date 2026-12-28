using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.ExternalServices.Email;

public sealed class SmtpOptions
{
    public const string Section = "Email:Smtp";
    /// <summary>Empty means no real email is sent. For Gmail: smtp.gmail.com, port 587, and an App Password (not the account password).</summary>
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    /// <summary>Set via user-secrets or environment (Email__Smtp__Password); never committed.</summary>
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "TripMate AI";
    public int TimeoutSeconds { get; set; } = 20;
}

/// <summary>
/// Sends real email over SMTP. <see cref="SendAsync"/> logs and swallows a delivery problem: an invitation or reset request
/// must not fail (or reveal whether an address exists) just because the mail server is down.
/// <see cref="DeliverAsync"/> lets the failure escape, for the queue consumer, so Service Bus can retry the message.
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IOptions<SmtpOptions> _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        try
        {
            await DeliverAsync(toEmail, subject, htmlBody, ct);
        }
        catch (Exception ex) when (IsDeliveryFailure(ex))
        {
            // The exception text can include the server's reply; the recipient and password are never logged.
            _logger.LogError(ex, "Could not send email '{Subject}' through {Host}", subject, _options.Value.Host);
        }
    }

    /// <summary>Sends the email and throws when it cannot (SMTP error, malformed address, timeout).</summary>
    public async Task DeliverAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        var o = _options.Value;
        var from = string.IsNullOrWhiteSpace(o.FromAddress) ? o.Username : o.FromAddress;
        using var message = new MailMessage
        {
            From = new MailAddress(from, o.FromName),
            Subject = subject.ReplaceLineEndings(" ").Trim(), // no header injection through a trip or person name
            Body = htmlBody,
            IsBodyHtml = true,
        };
        message.To.Add(new MailAddress(toEmail));

        using var client = new SmtpClient(o.Host, o.Port)
        {
            EnableSsl = o.EnableSsl,
            Timeout = o.TimeoutSeconds * 1000,
            Credentials = string.IsNullOrEmpty(o.Username) ? null : new NetworkCredential(o.Username, o.Password),
        };
        await client.SendMailAsync(message, ct);
        _logger.LogInformation("Email '{Subject}' sent", message.Subject);
    }

    private static bool IsDeliveryFailure(Exception ex)
        => ex is SmtpException or FormatException or ArgumentException or InvalidOperationException or TaskCanceledException or IOException;
}
