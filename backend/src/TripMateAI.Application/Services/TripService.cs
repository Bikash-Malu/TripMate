using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Application.Validators;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

public sealed class TripService : ITripService
{
    private readonly IAppDbContext _context;
    private readonly IDateTimeProvider _clock;
    private readonly INotifier _notifier;
    private readonly IValidator<TripRequest> _requestValidator;
    private readonly IValidator<TripListQuery> _queryValidator;
    private readonly ILogger<TripService> _logger;

    public TripService(
        IAppDbContext context,
        IDateTimeProvider clock,
        INotifier notifier,
        IValidator<TripRequest> requestValidator,
        IValidator<TripListQuery> queryValidator,
        ILogger<TripService> logger)
    {
        _context = context;
        _clock = clock;
        _notifier = notifier;
        _requestValidator = requestValidator;
        _queryValidator = queryValidator;
        _logger = logger;
    }

    private const int ActivityLimit = 20;
    private DateOnly Today => DateOnly.FromDateTime(_clock.UtcNow);

    public async Task<PagedResult<TripSummaryDto>> ListAsync(Guid userId, TripListQuery query, CancellationToken ct)
    {
        await _queryValidator.ValidateAndThrowAsync(query, ct);
        var today = Today;

        var q = _context.Trips.AsNoTracking().Where(t => t.Members.Any(m => m.UserId == userId));
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // LIKE (not Contains) so matching is case-insensitive on every provider; user wildcards are escaped.
            var pattern = $"%{query.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[")}%";
            q = q.Where(t => EF.Functions.Like(t.Name, pattern, "\\") || EF.Functions.Like(t.Destination, pattern, "\\"));
        }
        // Archived trips are hidden unless asked for.
        q = string.IsNullOrEmpty(query.Status)
            ? q.Where(t => t.Status != TripStatus.Archived)
            : FilterByStatus(q, Enum.Parse<TripStatus>(query.Status, ignoreCase: true), today);

        q = query.Sort switch
        {
            "start_asc" => q.OrderBy(t => t.StartDate).ThenBy(t => t.Name),
            "name_asc" => q.OrderBy(t => t.Name),
            "name_desc" => q.OrderByDescending(t => t.Name),
            "created_desc" => q.OrderByDescending(t => t.CreatedAt),
            "budget_desc" => q.OrderByDescending(t => t.TotalBudget).ThenBy(t => t.Name),
            _ => q.OrderByDescending(t => t.StartDate).ThenBy(t => t.Name),
        };

        var total = await q.CountAsync(ct);
        var rows = await q.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(t => new
            {
                Trip = t,
                Members = t.Members.Count,
                Role = t.Members.Where(m => m.UserId == userId).Select(m => m.Role).First(),
                HasItinerary = _context.Itineraries.Any(i => i.TripId == t.Id),
            }).ToListAsync(ct);

        var items = rows.Select(r => new TripSummaryDto(r.Trip.Id, r.Trip.Name, r.Trip.Destination, r.Trip.StartDate, r.Trip.EndDate,
            r.Trip.EffectiveStatus(today), r.Trip.GroupType, r.Trip.TotalBudget, r.Trip.Currency, r.Members, r.Role.ToString(), r.HasItinerary)).ToList();
        return new PagedResult<TripSummaryDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<TripDetailDto> GetAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, role) = await LoadAsync(userId, tripId, manager: false, ct);
        return await ToDetailAsync(trip, userId, role, ct);
    }

    public async Task<TripDetailDto> CreateAsync(Guid userId, TripRequest request, CancellationToken ct)
    {
        await _requestValidator.ValidateAndThrowAsync(request, ct);
        var trip = Trip.Create(userId, request.Name, request.Destination, request.StartDate, request.EndDate,
            request.GroupType, request.Budget, request.Currency, request.Description);
        _context.Trips.Add(trip);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Trip {TripId} created", trip.Id);
        return await ToDetailAsync(trip, userId, TripRole.TripManager, ct);
    }

    public async Task<TripDetailDto> UpdateAsync(Guid userId, Guid tripId, TripRequest request, CancellationToken ct)
    {
        await _requestValidator.ValidateAndThrowAsync(request, ct);
        var (trip, role) = await LoadAsync(userId, tripId, manager: true, ct);
        // SQLite cannot aggregate decimals, so the (small) list is summed in memory.
        var allocated = (await _context.BudgetAllocations.Where(a => a.TripId == tripId).Select(a => a.Amount).ToListAsync(ct)).Sum();
        if (request.Budget < allocated)
            throw new DomainException($"The budget cannot be lower than the {allocated:0.##} already allocated to categories. Adjust the budget breakdown first.");
        var oldStart = trip.StartDate;
        trip.Update(request.Name, request.Destination, request.StartDate, request.EndDate, request.GroupType,
            request.Budget, request.Currency, request.Description);

        // Keep the itinerary's day dates aligned with the trip. If the length changed it is flagged out of sync instead of guessed at.
        if (trip.StartDate != oldStart)
        {
            var itinerary = await _context.Itineraries.Include(i => i.Days).FirstOrDefaultAsync(i => i.TripId == tripId, ct);
            itinerary?.Redate(trip.StartDate);
        }
        Record(trip, userId, "trip_updated", $"Trip \"{trip.Name}\" was updated");
        await _context.SaveChangesAsync(ct);
        return await ToDetailAsync(trip, userId, role, ct);
    }

    public async Task<TripDetailDto> ChangeStatusAsync(Guid userId, Guid tripId, string action, CancellationToken ct)
    {
        if (!TripCatalog.Actions.Contains(action)) throw new NotFoundException("Trip action", action);
        var (trip, role) = await LoadAsync(userId, tripId, manager: true, ct);
        var today = Today;
        switch (action)
        {
            case "cancel": trip.Cancel(today); break;
            case "complete": trip.Complete(today); break;
            case "archive": trip.Archive(today); break;
            case "restore": trip.Restore(); break;
        }
        var verb = action switch { "cancel" => "cancelled", "complete" => "marked as completed", "archive" => "archived", _ => "restored" };
        Record(trip, userId, $"trip_{(action == "complete" ? "completed" : verb)}", $"Trip \"{trip.Name}\" was {verb}");
        await _notifier.NotifyAsync(userId, trip.Members.Select(m => m.UserId), $"trip_{(action == "complete" ? "completed" : verb)}",
            $"{{actor}} {verb} \"{trip.Name}\"", tripId, ct);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Trip {TripId} {Action}", tripId, action);
        return await ToDetailAsync(trip, userId, role, ct);
    }

    public async Task DeleteAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        await LoadAsync(userId, tripId, manager: true, ct); // authorization
        var trip = await _context.Trips.Include(t => t.Members).FirstAsync(t => t.Id == tripId, ct);
        var itinerary = await _context.Itineraries.Include(i => i.Days).ThenInclude(d => d.Items)
            .FirstOrDefaultAsync(i => i.TripId == tripId, ct);
        // Soft delete (the persistence layer turns Remove into IsDeleted), so history stays in the database.
        if (itinerary is not null) _context.Itineraries.Remove(itinerary);
        await _notifier.NotifyAsync(userId, trip.Members.Select(m => m.UserId), "trip_deleted", $"{{actor}} deleted the trip \"{trip.Name}\"", null, ct);
        _context.Trips.Remove(trip);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Trip {TripId} deleted", tripId);
    }

    // ---- helpers ----

    /// <summary>Non-members get 404 so a trip's existence is not revealed; non-managers get 403 for changes.</summary>
    private async Task<(Trip Trip, TripRole Role)> LoadAsync(Guid userId, Guid tripId, bool manager, CancellationToken ct)
    {
        var trip = await _context.Trips.Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == tripId && t.Members.Any(m => m.UserId == userId), ct)
            ?? throw new NotFoundException("Trip", tripId);
        var role = trip.Members.First(m => m.UserId == userId).Role;
        if (manager && role != TripRole.TripManager) throw new ForbiddenException("Only a trip manager can change this trip.");
        return (trip, role);
    }

    private void Record(Trip trip, Guid userId, string type, string message)
        => _context.TripActivities.Add(TripActivity.Create(trip.Id, userId, type, message));

    private static IQueryable<Trip> FilterByStatus(IQueryable<Trip> q, TripStatus status, DateOnly today) => status switch
    {
        TripStatus.Cancelled => q.Where(t => t.Status == TripStatus.Cancelled),
        TripStatus.Archived => q.Where(t => t.Status == TripStatus.Archived),
        // Mirrors Trip.EffectiveStatus so filtering in SQL agrees with the status shown on each trip.
        TripStatus.Completed => q.Where(t => t.Status == TripStatus.Completed
            || (t.Status != TripStatus.Cancelled && t.Status != TripStatus.Archived && t.EndDate < today)),
        TripStatus.Ongoing => q.Where(t => t.Status != TripStatus.Cancelled && t.Status != TripStatus.Archived && t.Status != TripStatus.Completed
            && t.StartDate <= today && t.EndDate >= today),
        TripStatus.Upcoming => q.Where(t => t.Status != TripStatus.Cancelled && t.Status != TripStatus.Archived && t.Status != TripStatus.Completed
            && t.StartDate > today),
        _ => throw new DomainException("Unknown status filter."),
    };

    private async Task<TripDetailDto> ToDetailAsync(Trip trip, Guid userId, TripRole role, CancellationToken ct)
    {
        var today = Today;
        var memberIds = trip.Members.Select(m => m.UserId).ToList();
        var names = await _context.Users.AsNoTracking().Where(u => memberIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FirstName, u.LastName }).ToDictionaryAsync(u => u.Id, ct);
        string NameOf(Guid? id) => id is { } g && names.TryGetValue(g, out var n) ? $"{n.FirstName} {n.LastName}".Trim() : "Former member";

        var members = trip.Members.OrderByDescending(m => m.Role == TripRole.TripManager).ThenBy(m => m.JoinedAtUtc)
            .Select(m => new TripMemberDto(m.UserId, NameOf(m.UserId), m.Role.ToString(), m.JoinedAtUtc, m.UserId == userId)).ToList();

        var activity = (await _context.TripActivities.AsNoTracking().Where(a => a.TripId == trip.Id)
                .OrderByDescending(a => a.CreatedAt).Take(ActivityLimit).ToListAsync(ct))
            .Select(a => new TripActivityDto(a.Type, a.Message, a.CreatedAt, NameOf(a.ActorId))).ToList();
        // Creation is recorded on the trip itself rather than duplicated as an activity row.
        activity.Add(new TripActivityDto("trip_created", $"Trip \"{trip.Name}\" was created", trip.CreatedAt, NameOf(trip.CreatedBy)));
        activity = activity.OrderByDescending(a => a.OccurredAtUtc).Take(ActivityLimit).ToList();

        var itinerary = await _context.Itineraries.AsNoTracking().Include(i => i.Days).ThenInclude(d => d.Items)
            .FirstOrDefaultAsync(i => i.TripId == trip.Id, ct);
        var itinerarySummary = itinerary is null ? null : new TripItinerarySummaryDto(itinerary.Version, itinerary.Days.Count,
            itinerary.Days.SelectMany(d => d.Items).Sum(i => i.EstimatedCost),
            itinerary.Days.Count != trip.DurationDays);

        var status = trip.EffectiveStatus(today);
        return new TripDetailDto(trip.Id, trip.Name, trip.Destination, trip.StartDate, trip.EndDate, status, trip.GroupType,
            trip.TotalBudget, trip.Currency, trip.Description, trip.DurationDays,
            status == TripStatus.Upcoming ? trip.StartDate.DayNumber - today.DayNumber : null,
            role.ToString(), Actions(trip, role, today), members, itinerarySummary, activity);
    }

    /// <summary>What this caller may do right now. The UI renders from this, so it never offers something the API would refuse.</summary>
    private static IReadOnlyList<string> Actions(Trip trip, TripRole role, DateOnly today)
    {
        if (role != TripRole.TripManager) return [];
        var a = new List<string>();
        if (trip.CanEdit) a.Add("edit");
        if (trip.CanComplete(today)) a.Add("complete");
        if (trip.CanCancel(today)) a.Add("cancel");
        if (trip.CanArchive(today)) a.Add("archive");
        if (trip.CanRestore) a.Add("restore");
        a.Add("delete");
        return a;
    }
}
