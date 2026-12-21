using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.Services;

/// <summary>
/// Read-only aggregates scoped strictly to trips the caller is a member of.
/// Expense, contribution, payment and favorite figures come from modules that arrive in later phases;
/// until then they are reported as genuinely empty rather than invented.
/// </summary>
public sealed class DashboardService : IDashboardService
{
    private readonly IAppDbContext _context;
    private readonly IDateTimeProvider _clock;

    public DashboardService(IAppDbContext context, IDateTimeProvider clock)
    {
        _context = context;
        _clock = clock;
    }

    private IQueryable<Trip> MyTrips(Guid userId) =>
        _context.Trips.AsNoTracking().Where(t => t.Members.Any(m => m.UserId == userId));

    private DateOnly Today => DateOnly.FromDateTime(_clock.UtcNow);

    public async Task<DashboardSummaryDto> GetSummaryAsync(Guid userId, CancellationToken ct)
    {
        var today = Today;
        var trips = (await MyTrips(userId).ToListAsync(ct))
            .Where(t => t.Status != TripStatus.Archived)
            .ToList();

        var ids = trips.Select(t => t.Id).ToList();
        var travelers = ids.Count == 0 ? 0 :
            await _context.TripMembers.Where(m => ids.Contains(m.TripId)).Select(m => m.UserId).Distinct().CountAsync(ct);

        bool Is(Trip t, TripStatus s) => t.EffectiveStatus(today) == s;
        var upcoming = trips.Where(t => Is(t, TripStatus.Upcoming)).OrderBy(t => t.StartDate).ToList();

        // What the caller still owes, per currency, on trips that are still going ahead.
        var live = trips.Where(t => !Is(t, TripStatus.Cancelled)).ToDictionary(t => t.Id);
        var mine = (await _context.Contributions.AsNoTracking().Include(c => c.Payments)
            .Where(c => c.UserId == userId && live.Keys.Contains(c.TripId)).ToListAsync(ct));
        // Actual spending is the whole trip's expenses (what the group has spent), per currency. Summed in memory: SQLite cannot aggregate decimals.
        var spend = await _context.Expenses.AsNoTracking().Where(e => live.Keys.Contains(e.TripId)).Select(e => new { e.TripId, e.Category, e.Amount }).ToListAsync(ct);
        var spentByCurrency = spend.GroupBy(e => live[e.TripId].Currency).OrderBy(g => g.Key)
            .Select(g => new CurrencyAmount(g.Key, g.Sum(e => e.Amount))).ToList();
        var favorites = (await _context.Favorites.AsNoTracking().Where(f => f.UserId == userId && f.Kind == FavoriteKind.Destination).ToListAsync(ct))
            .OrderByDescending(f => f.CreatedAt).Take(5).Select(f => new FavoriteDestinationDto(f.Id, f.Name!)).ToList();
        var pending = mine.Where(c => c.Outstanding > 0)
            .GroupBy(c => live[c.TripId].Currency).OrderBy(g => g.Key)
            .Select(g => new CurrencyAmount(g.Key, g.Sum(c => c.Outstanding))).ToList();

        return new DashboardSummaryDto(
            TotalTrips: trips.Count,
            UpcomingTrips: upcoming.Count,
            CompletedTrips: trips.Count(t => Is(t, TripStatus.Completed)),
            TotalTravelers: travelers,
            TotalPlannedBudget: trips.Where(t => !Is(t, TripStatus.Cancelled))
                .GroupBy(t => t.Currency).OrderBy(g => g.Key)
                .Select(g => new CurrencyAmount(g.Key, g.Sum(t => t.TotalBudget))).ToList(),
            TotalActualExpenses: spentByCurrency,
            PendingContributions: pending,
            UpcomingTravelDates: upcoming.Take(5)
                .Select(t => new UpcomingTripDto(t.Id, t.Name, t.Destination, t.StartDate, t.EndDate,
                    t.StartDate.DayNumber - today.DayNumber)).ToList(),
            FavoriteDestinations: favorites);
    }

    public async Task<DashboardStatisticsDto> GetStatisticsAsync(Guid userId, CancellationToken ct)
    {
        var today = Today;
        var trips = (await MyTrips(userId).ToListAsync(ct))
            .Where(t => t.EffectiveStatus(today) is not (TripStatus.Archived or TripStatus.Cancelled))
            .ToList();

        // 12 months centred on now (5 back, 6 ahead) so upcoming trips appear; zero-filled so the axis is continuous.
        var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-5);
        var counts = trips.GroupBy(t => (t.StartDate.Year, t.StartDate.Month)).ToDictionary(g => g.Key, g => g.Count());
        var monthly = Enumerable.Range(0, 12).Select(i =>
        {
            var m = first.AddMonths(i);
            return new MonthlyTravelPoint(m.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                counts.GetValueOrDefault((m.Year, m.Month)));
        }).ToList();

        var budget = trips.Where(t => t.TotalBudget > 0)
            .OrderByDescending(t => t.TotalBudget).Take(5)
            .Select(t => new BudgetSlice(t.Id, t.Name, t.Currency, t.TotalBudget)).ToList();

        // Contribution status across everyone on the caller's active trips.
        var activeIds = trips.Select(t => t.Id).ToList();
        var contributions = await _context.Contributions.AsNoTracking().Include(c => c.Payments)
            .Where(c => activeIds.Contains(c.TripId)).ToListAsync(ct);
        var memberKeys = (await _context.TripMembers.AsNoTracking().Where(m => activeIds.Contains(m.TripId)).Select(m => new { m.TripId, m.UserId }).ToListAsync(ct))
            .Select(m => (m.TripId, m.UserId)).ToHashSet();
        var statuses = contributions.Where(c => memberKeys.Contains((c.TripId, c.UserId))).GroupBy(c => c.Status)
            .OrderBy(g => g.Key).Select(g => new PaymentStatusSlice(g.Key.ToString(), g.Count())).ToList();

        var spendRows = await _context.Expenses.AsNoTracking().Where(e => activeIds.Contains(e.TripId)).Select(e => new { e.TripId, e.Category, e.Amount }).ToListAsync(ct);
        var currencyOf = trips.ToDictionary(t => t.Id, t => t.Currency);
        var categories = spendRows.GroupBy(e => (e.Category, Currency: currencyOf[e.TripId])).OrderBy(g => g.Key.Currency).ThenByDescending(g => g.Sum(e => e.Amount))
            .Select(g => new CategorySlice(g.Key.Category.ToString(), g.Key.Currency, g.Sum(e => e.Amount))).ToList();

        return new DashboardStatisticsDto(monthly, budget, categories, statuses);
    }

    public async Task<IReadOnlyList<RecentActivityDto>> GetRecentActivityAsync(Guid userId, int take, CancellationToken ct)
    {
        take = Math.Clamp(take, 1, 50);
        var created = (await MyTrips(userId).OrderByDescending(t => t.CreatedAt).Take(take)
                .Select(t => new { t.Id, t.Name, t.CreatedAt }).ToListAsync(ct))
            .Select(t => new RecentActivityDto("trip_created", $"Trip \"{t.Name}\" was created", t.CreatedAt, t.Id));
        // Later changes (updates, cancellations...) come from the activity log; creation is derived from the trip itself.
        var mine = MyTrips(userId).Select(t => t.Id);
        var changes = (await _context.TripActivities.AsNoTracking().Where(a => mine.Contains(a.TripId))
                .OrderByDescending(a => a.CreatedAt).Take(take).ToListAsync(ct))
            .Select(a => new RecentActivityDto(a.Type, a.Message, a.CreatedAt, a.TripId));
        return created.Concat(changes).OrderByDescending(a => a.OccurredAtUtc).Take(take).ToList();
    }
}

