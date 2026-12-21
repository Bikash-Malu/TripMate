using TripMateAI.Domain.Common;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

/// <summary>Append-only record of a change to a trip, kept for history. Never edited.</summary>
public class TripActivity : AuditableEntity
{
    private TripActivity() { }

    public static TripActivity Create(Guid tripId, Guid? actorId, string type, string message)
    {
        if (string.IsNullOrWhiteSpace(type)) throw new DomainException("Activity type is required.");
        var m = message.Trim();
        return new TripActivity { TripId = tripId, ActorId = actorId, Type = type, Message = m.Length > 300 ? m[..300] : m };
    }

    public Guid TripId { get; private set; }
    public Guid? ActorId { get; private set; }
    public string Type { get; private set; } = default!;
    public string Message { get; private set; } = default!;
}
