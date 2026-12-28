using System.Text.Json;
using TripMateAI.Application.DTOs;

namespace TripMateAI.Infrastructure.ExternalServices.Email;

/// <summary>The one place that knows how an email looks on the queue, so the sender and the consumer cannot drift apart.</summary>
public static class EmailMessageSerializer
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static BinaryData ToBody(EmailMessage message) => BinaryData.FromObjectAsJson(message, Json);

    /// <summary>False for anything that is not a complete email (bad JSON, missing recipient, subject or body).</summary>
    public static bool TryRead(BinaryData body, out EmailMessage message)
    {
        message = default!;
        try
        {
            var read = JsonSerializer.Deserialize<EmailMessage>(body.ToMemory().Span, Json);
            if (read is null || string.IsNullOrWhiteSpace(read.To) || string.IsNullOrWhiteSpace(read.Subject) || string.IsNullOrWhiteSpace(read.HtmlBody)) return false;
            message = read;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
