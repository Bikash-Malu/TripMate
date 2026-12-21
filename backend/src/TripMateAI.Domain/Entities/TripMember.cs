using TripMateAI.Domain.Common;
using TripMateAI.Domain.Enums;

namespace TripMateAI.Domain.Entities;

/// <summary>Membership with a trip-specific role. Roles are never global.</summary>
public class TripMember : AuditableEntity
{
    private TripMember() { }

    internal TripMember(Guid tripId, Guid userId, TripRole role)
    {
        TripId = tripId;
        UserId = userId;
        Role = role;
        JoinedAtUtc = DateTime.UtcNow;
    }

    public Guid TripId { get; private set; }
    public Guid UserId { get; private set; }
    public TripRole Role { get; private set; }
    public DateTime JoinedAtUtc { get; private set; }

    internal void SetRole(TripRole role) => Role = role;
}
