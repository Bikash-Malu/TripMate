using Azure;
using Azure.Communication.Email;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.ExternalServices.Email;

public sealed class AcsEmailOptions
{
    public const string Section = "Email:Acs";
    /// <summary>The Communication Services endpoint, e.g. https://tripmate-comms-3052003.india.communication.azure.com. Empty means this sender is off.</summary>
    public string Endpoint { get; set; } = "";
    /// <summary>A sender address on the linked email domain, e.g. DoNotReply@xxxx.azurecomm.net.</summary>
    public string FromAddress { get; set; } = "";
}

/// <summary>
/// Sends email through Azure Communication Services, signed in with the app's managed identity (no password to store).
/// Like the SMTP sender, a delivery problem is logged and swallowed so an invitation or reset request never fails because of it.
/// </summary>
public sealed class AcsEmailSender : IEmailSender
{
    private readonly EmailClient _client;
    private readonly string _from;
    private readonly ILogger<AcsEmailSender> _logger;

    public AcsEmailSender(IOptions<AcsEmailOptions> options, ILogger<AcsEmailSender> logger)
    {
        _client = new EmailClient(new Uri(options.Value.Endpoint), new DefaultAzureCredential());
        _from = options.Value.FromAddress;
        _logger = logger;
    }

    public async Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        var cleanSubject = subject.ReplaceLineEndings(" ").Trim(); // no header injection through a trip or person name
        try
        {
            var message = new EmailMessage(_from, toEmail, new EmailContent(cleanSubject) { Html = htmlBody });
            await _client.SendAsync(WaitUntil.Started, message, ct);
            _logger.LogInformation("Email '{Subject}' sent", cleanSubject);
        }
        catch (Exception ex) when (ex is RequestFailedException or ArgumentException or FormatException or InvalidOperationException or TaskCanceledException or AuthenticationFailedException)
        {
            // The recipient is never logged.
            _logger.LogError(ex, "Could not send email '{Subject}' through Azure Communication Services", cleanSubject);
        }
    }
}
