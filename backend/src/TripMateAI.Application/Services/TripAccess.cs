using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

internal static class TripAccess
{
    /// <summary>Non-members get 404 so a trip's existence is not revealed; non-managers get 403 when a manager is required.</summary>
    public static async Task<(Trip Trip, TripRole Role)> LoadAsync(IAppDbContext db, Guid userId, Guid tripId, bool manager, string forbidden, CancellationToken ct)
    {
        var trip = await db.Trips.Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == tripId && t.Members.Any(m => m.UserId == userId), ct)
            ?? throw new NotFoundException("Trip", tripId);
        var role = trip.Members.First(m => m.UserId == userId).Role;
        if (manager && role != TripRole.TripManager) throw new ForbiddenException(forbidden);
        return (trip, role);
    }

    public static async Task<Dictionary<Guid, string>> NamesAsync(IAppDbContext db, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        var rows = await db.Users.AsNoTracking().Where(u => list.Contains(u.Id)).Select(u => new { u.Id, u.FirstName, u.LastName }).ToListAsync(ct);
        return rows.ToDictionary(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim());
    }
}
