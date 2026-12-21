using TripMateAI.Domain.Common;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

/// <summary>A message for one user about something that happened. Read state is per user; dismissing soft-deletes it.</summary>
public class Notification : AuditableEntity
{
    private Notification() { }

    public static Notification Create(Guid userId, string type, string message, Guid? tripId)
    {
        if (string.IsNullOrWhiteSpace(type)) throw new DomainException("A notification type is required.");
        var m = message.Trim();
        return new Notification { UserId = userId, Type = type, Message = m.Length > 300 ? m[..300] : m, TripId = tripId };
    }

    public Guid UserId { get; private set; }
    public string Type { get; private set; } = default!;
    public string Message { get; private set; } = default!;
    public Guid? TripId { get; private set; }
    public DateTime? ReadAtUtc { get; private set; }

    public bool IsRead => ReadAtUtc is not null;

    public void MarkRead(DateTime nowUtc) => ReadAtUtc ??= nowUtc;
}
