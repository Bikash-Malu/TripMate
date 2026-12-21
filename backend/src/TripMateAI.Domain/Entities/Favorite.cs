using TripMateAI.Domain.Common;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

public enum FavoriteKind { Destination = 0, Trip = 1 }

/// <summary>Something a user saved: a destination they like, or a trip they want quick access to. Personal to one user.</summary>
public class Favorite : AuditableEntity
{
    public const int MaxPerUser = 100;

    private Favorite() { }

    public static Favorite Destination(Guid userId, string name, string? note)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A destination name is required.");
        var n = name.Trim();
        if (n.Length > 200) throw new DomainException("A destination name can be at most 200 characters.");
        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmedNote?.Length > 300) throw new DomainException("A note can be at most 300 characters.");
        return new Favorite { UserId = userId, Kind = FavoriteKind.Destination, Name = n, NormalizedName = n.ToUpperInvariant(), Note = trimmedNote };
    }

    public static Favorite ForTrip(Guid userId, Guid tripId) => new() { UserId = userId, Kind = FavoriteKind.Trip, TripId = tripId };

    public Guid UserId { get; private set; }
    public FavoriteKind Kind { get; private set; }
    public string? Name { get; private set; }
    public string? NormalizedName { get; private set; }
    public string? Note { get; private set; }
    public Guid? TripId { get; private set; }
}
