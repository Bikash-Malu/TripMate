using TripMateAI.Domain.Common;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

/// <summary>
/// An invitation to join a trip, addressed to an email. Only the SHA-256 hash of the emailed token is stored.
/// Expiry is derived from <see cref="ExpiresAtUtc"/>, so no background job is needed.
/// </summary>
public class TripInvitation : AuditableEntity
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private TripInvitation() { }

    public static TripInvitation Create(Guid tripId, Guid invitedById, string email, TripRole role, string tokenHash, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(email)) throw new DomainException("Email is required.");
        var inv = new TripInvitation { TripId = tripId, InvitedById = invitedById, Email = email.Trim(), NormalizedEmail = User.Normalize(email), Role = role };
        inv.Refresh(tokenHash, nowUtc);
        return inv;
    }

    public Guid TripId { get; private set; }
    public Guid InvitedById { get; private set; }
    public string Email { get; private set; } = default!;
    public string NormalizedEmail { get; private set; } = default!;
    public TripRole Role { get; private set; }
    public string TokenHash { get; private set; } = default!;
    public DateTime ExpiresAtUtc { get; private set; }
    public InvitationStatus Status { get; private set; } = InvitationStatus.Pending;
    public Guid? AcceptedByUserId { get; private set; }

    public bool IsOpen(DateTime nowUtc) => Status == InvitationStatus.Pending && ExpiresAtUtc > nowUtc;

    /// <summary>Issues a fresh token and lifetime (resend), optionally changing the offered role. The old link stops working.</summary>
    public void Refresh(string tokenHash, DateTime nowUtc, TripRole? role = null)
    {
        if (Status != InvitationStatus.Pending) throw new DomainException("This invitation is no longer pending.");
        TokenHash = tokenHash;
        ExpiresAtUtc = nowUtc + Lifetime;
        if (role is { } r) Role = r;
    }

    public void Accept(Guid userId, DateTime nowUtc)
    {
        EnsureOpen(nowUtc);
        Status = InvitationStatus.Accepted;
        AcceptedByUserId = userId;
    }

    public void Decline(DateTime nowUtc)
    {
        EnsureOpen(nowUtc);
        Status = InvitationStatus.Rejected;
    }

    public void Revoke()
    {
        if (Status != InvitationStatus.Pending) throw new DomainException("Only a pending invitation can be revoked.");
        Status = InvitationStatus.Cancelled;
    }

    private void EnsureOpen(DateTime nowUtc)
    {
        if (Status != InvitationStatus.Pending) throw new DomainException("This invitation has already been used or withdrawn.");
        if (ExpiresAtUtc <= nowUtc) throw new DomainException("This invitation has expired. Ask the trip manager to send a new one.");
    }
}
