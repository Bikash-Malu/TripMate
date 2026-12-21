using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.Services;

/// <summary>Read-only views of a trip for its members: spending analytics.</summary>
public sealed class TripInsightsService : ITripInsightsService
{
    private readonly IAppDbContext _context;

    public TripInsightsService(IAppDbContext context)
    {
        _context = context;
    }

    public async Task<TripAnalyticsDto> GetAnalyticsAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, _) = await TripAccess.LoadAsync(_context, userId, tripId, false, "", ct);
        // Decimals are summed in memory: SQLite (used in tests) cannot aggregate them.
        var expenses = await _context.Expenses.AsNoTracking().Include(e => e.Shares).Where(e => e.TripId == tripId).ToListAsync(ct);
        var allocations = await _context.BudgetAllocations.AsNoTracking().Where(a => a.TripId == tripId).ToListAsync(ct);
        var contributions = await _context.Contributions.AsNoTracking().Include(c => c.Payments).Where(c => c.TripId == tripId).ToListAsync(ct);
        var itinerary = await _context.Itineraries.AsNoTracking().Include(i => i.Days).ThenInclude(d => d.Items).FirstOrDefaultAsync(i => i.TripId == tripId, ct);

        var spent = expenses.Sum(e => e.Amount);
        var dayCount = trip.EndDate.DayNumber - trip.StartDate.DayNumber + 1;
        var memberIds = trip.Members.Select(m => m.UserId).ToHashSet();
        var peopleIds = memberIds.Concat(expenses.Select(e => e.PaidById)).Concat(expenses.SelectMany(e => e.Shares).Select(s => s.UserId)).Distinct().ToList();
        var names = await TripAccess.NamesAsync(_context, peopleIds, ct);

        var byCategory = Enum.GetValues<ExpenseCategory>()
            .Select(c => new CategorySpendDto(c.ToString(), expenses.Where(e => e.Category == c).Sum(e => e.Amount), allocations.Where(a => a.Category == c).Sum(a => a.Amount)))
            .Where(c => c.Spent > 0 || c.Allocated > 0).ToList();
        var byDate = expenses.GroupBy(e => e.PaidOn).OrderBy(g => g.Key).Select(g => new DailySpendDto(g.Key, g.Sum(e => e.Amount))).ToList();
        var byPerson = peopleIds
            .Select(id => new PersonSpendDto(id, names.GetValueOrDefault(id, "Former member"), memberIds.Contains(id),
                expenses.Where(e => e.PaidById == id).Sum(e => e.Amount),
                expenses.SelectMany(e => e.Shares).Where(s => s.UserId == id).Sum(s => s.Amount)))
            .Where(p => p.IsMember || p.Paid > 0 || p.Share > 0)
            .OrderByDescending(p => p.Paid).ThenBy(p => p.Name).ToList();

        var live = contributions.Where(c => memberIds.Contains(c.UserId)).ToList();
        var progress = new ContributionProgressDto(live.Sum(c => c.Target), live.Sum(c => c.Paid), live.Sum(c => c.Outstanding),
            live.Count, live.Count(c => c.Status == PaymentStatus.Paid));
        var estimate = itinerary?.Days.SelectMany(d => d.Items).Sum(i => i.EstimatedCost) ?? 0m;
        var people = Math.Max(1, memberIds.Count);

        return new TripAnalyticsDto(tripId, trip.Currency, trip.TotalBudget, spent, trip.TotalBudget - spent, estimate,
            expenses.Count, dayCount, memberIds.Count,
            Math.Round(spent / Math.Max(1, dayCount), 2, MidpointRounding.AwayFromZero),
            Math.Round(spent / people, 2, MidpointRounding.AwayFromZero),
            byCategory, byDate, byPerson, progress);
    }
}
