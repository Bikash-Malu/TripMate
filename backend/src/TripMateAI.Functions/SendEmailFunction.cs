using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using TripMateAI.Infrastructure.ExternalServices.Email;

namespace TripMateAI.Functions;

/// <summary>
/// Sends the emails the API put on the "email" queue. The queue holds the retry rules: a failed send is tried again
/// (the queue's max delivery count, 5) and then moved to the dead-letter queue, so an email is never silently lost.
/// </summary>
public sealed class SendEmailFunction
{
    private readonly SmtpEmailSender _smtp;
    private readonly ILogger<SendEmailFunction> _logger;

    // The SMTP sender is injected directly (not IEmailSender) so this function can never queue its own mail in a loop.
    public SendEmailFunction(SmtpEmailSender smtp, ILogger<SendEmailFunction> logger)
    {
        _smtp = smtp;
        _logger = logger;
    }

    [Function("SendEmail")]
    public async Task Run(
        [ServiceBusTrigger("email", Connection = "ServiceBusConnection")] ServiceBusReceivedMessage message,
        ServiceBusMessageActions actions,
        CancellationToken ct)
    {
        // A message that is not a complete email can never succeed, so it goes straight to the dead-letter queue.
        if (!EmailMessageSerializer.TryRead(message.Body, out var email))
        {
            _logger.LogError("Queue message {MessageId} is not a valid email and was dead-lettered", message.MessageId);
            await actions.DeadLetterMessageAsync(message, deadLetterReason: "InvalidMessage", deadLetterErrorDescription: "The body is not a complete email message.", cancellationToken: ct);
            return;
        }

        try
        {
            await _smtp.DeliverAsync(email.To, email.Subject, email.HtmlBody, ct);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            // A malformed address will not become valid on a retry.
            _logger.LogError(ex, "Queue message {MessageId} has an invalid recipient and was dead-lettered", message.MessageId);
            await actions.DeadLetterMessageAsync(message, deadLetterReason: "InvalidRecipient", deadLetterErrorDescription: "The recipient address is not valid.", cancellationToken: ct);
        }
        // Any other failure (SMTP down, timeout) escapes on purpose: the message is released and Service Bus delivers it again.
    }
}
