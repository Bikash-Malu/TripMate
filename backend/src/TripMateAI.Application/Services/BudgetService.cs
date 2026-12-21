using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

public sealed class BudgetService : IBudgetService
{
    private readonly IAppDbContext _context;
    private readonly IValidator<SetBudgetRequest> _validator;

    public BudgetService(IAppDbContext context, IValidator<SetBudgetRequest> validator)
    {
        _context = context;
        _validator = validator;
    }

    private const string OnlyManagers = "Only a trip manager can change the budget.";

    public async Task<BudgetDto> GetAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, OnlyManagers, ct);
        return await ToDtoAsync(trip, role, ct);
    }

    public async Task<BudgetDto> SetAsync(Guid userId, Guid tripId, SetBudgetRequest request, CancellationToken ct)
    {
        await _validator.ValidateAndThrowAsync(request, ct);
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: true, OnlyManagers, ct);
        if (!trip.CanEdit) throw new DomainException("Restore the trip before changing its budget.");

        var total = request.Allocations.Sum(a => Math.Round(a.Amount, 2, MidpointRounding.AwayFromZero));
        if (total > trip.TotalBudget)
            throw new DomainException($"The allocations add up to {total:0.##} {trip.Currency}, which is more than the trip budget of {trip.TotalBudget:0.##}.");

        var existing = await _context.BudgetAllocations.Where(a => a.TripId == tripId).ToListAsync(ct);
        var wanted = request.Allocations.ToDictionary(a => a.Category, a => a.Amount);
        foreach (var e in existing)
        {
            if (wanted.TryGetValue(e.Category, out var amount)) { e.SetAmount(amount); wanted.Remove(e.Category); }
            else _context.BudgetAllocations.Remove(e); // soft delete
        }
        foreach (var (category, amount) in wanted) _context.BudgetAllocations.Add(BudgetAllocation.Create(tripId, category, amount));

        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "budget_updated", "The budget breakdown was updated"));
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, role, ct);
    }

    private async Task<BudgetDto> ToDtoAsync(Trip trip, TripRole role, CancellationToken ct)
    {
        var rows = (await _context.BudgetAllocations.AsNoTracking().Where(a => a.TripId == trip.Id).ToListAsync(ct)).OrderBy(a => a.Category).ToList();
        var allocated = rows.Sum(a => a.Amount);
        var items = rows.Select(a => new AllocationDto(a.Category.ToString(), a.Amount,
            trip.TotalBudget > 0 ? Math.Round(a.Amount / trip.TotalBudget * 100, 1) : 0)).ToList();
        return new BudgetDto(trip.Id, trip.Currency, trip.TotalBudget, allocated, trip.TotalBudget - allocated, items,
            role == TripRole.TripManager && trip.CanEdit);
    }
}
