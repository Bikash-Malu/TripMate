using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

/// <summary>A user's own saved destinations and starred trips. Nobody else can see or change them.</summary>
public sealed class FavoriteService : IFavoriteService
{
    private readonly IAppDbContext _context;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<AddFavoriteDestinationRequest> _validator;

    public FavoriteService(IAppDbContext context, IDateTimeProvider clock, IValidator<AddFavoriteDestinationRequest> validator)
    {
        _context = context;
        _clock = clock;
        _validator = validator;
    }

    public Task<FavoritesDto> ListAsync(Guid userId, CancellationToken ct) => ToDtoAsync(userId, ct);

    public async Task<FavoritesDto> AddDestinationAsync(Guid userId, AddFavoriteDestinationRequest request, CancellationToken ct)
    {
        await _validator.ValidateAndThrowAsync(request, ct);
        var fav = Favorite.Destination(userId, request.Name, request.Note);
        if (!await _context.Favorites.AnyAsync(f => f.UserId == userId && f.NormalizedName == fav.NormalizedName, ct))
        {
            await EnsureRoomAsync(userId, ct);
            _context.Favorites.Add(fav);
            await SaveAsync(ct);
        }
        return await ToDtoAsync(userId, ct);
    }

    public async Task<FavoritesDto> AddTripAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        // Only trips the caller belongs to; anything else is a 404 so a trip's existence is not revealed.
        if (!await _context.Trips.AnyAsync(t => t.Id == tripId && t.Members.Any(m => m.UserId == userId), ct)) throw new NotFoundException("Trip", tripId);
        if (!await _context.Favorites.AnyAsync(f => f.UserId == userId && f.TripId == tripId, ct))
        {
            await EnsureRoomAsync(userId, ct);
            _context.Favorites.Add(Favorite.ForTrip(userId, tripId));
            await SaveAsync(ct);
        }
        return await ToDtoAsync(userId, ct);
    }

    public async Task<FavoritesDto> RemoveAsync(Guid userId, Guid favoriteId, CancellationToken ct)
    {
        var fav = await _context.Favorites.FirstOrDefaultAsync(f => f.Id == favoriteId && f.UserId == userId, ct) ?? throw new NotFoundException("Favorite", favoriteId);
        _context.Favorites.Remove(fav); // soft delete
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(userId, ct);
    }

    private async Task EnsureRoomAsync(Guid userId, CancellationToken ct)
    {
        if (await _context.Favorites.CountAsync(f => f.UserId == userId, ct) >= Favorite.MaxPerUser)
            throw new DomainException($"You can save at most {Favorite.MaxPerUser} favorites. Remove one first.");
    }

    /// <summary>Two quick double-taps can race on the unique index; the second one simply finds it already saved.</summary>
    private async Task SaveAsync(CancellationToken ct)
    {
        try { await _context.SaveChangesAsync(ct); }
        catch (DbUpdateException) { /* already saved by a concurrent request */ }
    }

    private async Task<FavoritesDto> ToDtoAsync(Guid userId, CancellationToken ct)
    {
        var rows = (await _context.Favorites.AsNoTracking().Where(f => f.UserId == userId).ToListAsync(ct)).OrderByDescending(f => f.CreatedAt).ToList();
        var destinations = rows.Where(f => f.Kind == FavoriteKind.Destination).Select(f => new FavoriteDestinationItemDto(f.Id, f.Name!, f.Note, f.CreatedAt)).ToList();

        // Starred trips show only while the user still belongs to them.
        var tripIds = rows.Where(f => f.TripId is not null).Select(f => f.TripId!.Value).ToList();
        var trips = await _context.Trips.AsNoTracking().Where(t => tripIds.Contains(t.Id) && t.Members.Any(m => m.UserId == userId)).ToListAsync(ct);
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var starred = rows.Where(f => f.TripId is not null)
            .Select(f => (Fav: f, Trip: trips.FirstOrDefault(t => t.Id == f.TripId)))
            .Where(x => x.Trip is not null)
            .Select(x => new FavoriteTripDto(x.Fav.Id, x.Trip!.Id, x.Trip.Name, x.Trip.Destination, x.Trip.StartDate, x.Trip.EndDate, x.Trip.EffectiveStatus(today))).ToList();
        return new FavoritesDto(destinations, starred, Favorite.MaxPerUser);
    }
}
