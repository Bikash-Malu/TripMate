using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.ExternalServices.Email;

/// <summary>
/// Puts the email on an Azure Service Bus queue and returns at once; a function sends it later, with retries.
/// Like the SMTP sender it never fails the request that triggered it (an invitation or password reset must not
/// fail, or reveal whether an address exists, because the mail path is down). A problem is logged instead.
/// </summary>
public sealed class QueuedEmailSender : IEmailSender
{
    private readonly ServiceBusSender _sender;
    private readonly ILogger<QueuedEmailSender> _logger;

    public QueuedEmailSender(ServiceBusClient client, IOptions<ServiceBusOptions> options, ILogger<QueuedEmailSender> logger)
    {
        _sender = client.CreateSender(options.Value.EmailQueue);
        _logger = logger;
    }

    public async Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        var message = new ServiceBusMessage(EmailMessageSerializer.ToBody(new EmailMessage(toEmail, subject, htmlBody)))
        {
            ContentType = "application/json",
            MessageId = Guid.NewGuid().ToString("N"),
            Subject = "email",
        };
        try
        {
            await _sender.SendMessageAsync(message, ct);
            _logger.LogInformation("Email '{Subject}' queued", subject); // the recipient is never logged
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Could not queue email '{Subject}'", subject);
        }
    }
}
