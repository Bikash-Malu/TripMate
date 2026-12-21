using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;
using TripMateAI.Domain.Services;

namespace TripMateAI.Application.Services;

/// <summary>
/// The trip's shared spending. Any member can record an expense (paid by, and split between, current members); the person who
/// recorded it or a manager can change or remove it. Nothing changes while the trip is cancelled or archived.
/// </summary>
public sealed class ExpenseService : IExpenseService
{
    private readonly IAppDbContext _context;
    private readonly IDateTimeProvider _clock;
    private readonly INotifier _notifier;
    private readonly IValidator<ExpenseRequest> _validator;
    private readonly ILogger<ExpenseService> _logger;

    public ExpenseService(
        IAppDbContext context,
        IDateTimeProvider clock,
        INotifier notifier,
        IValidator<ExpenseRequest> validator,
        ILogger<ExpenseService> logger)
    {
        _context = context;
        _clock = clock;
        _notifier = notifier;
        _validator = validator;
        _logger = logger;
    }

    private const string Unused = "";

    public async Task<ExpensesDto> ListAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, Unused, ct);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    public async Task<ExpensesDto> CreateAsync(Guid userId, Guid tripId, ExpenseRequest request, CancellationToken ct)
    {
        await _validator.ValidateAndThrowAsync(request, ct);
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, Unused, ct);
        EnsureOpen(trip);
        EnsureNotFuture(request.PaidOn);
        var shares = BuildShares(trip, request);
        var expense = Expense.Create(tripId, userId, request.Title, request.Category, request.Amount, request.PaidOn, request.PaidById, request.Note, shares);
        _context.Expenses.Add(expense);
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "expense_added", $"Expense \"{expense.Title}\" of {expense.Amount:0.##} {trip.Currency} was added"));
        await _notifier.NotifyAsync(userId, expense.Shares.Select(s => s.UserId).Append(expense.PaidById), "expense_added",
            $"{{actor}} added \"{expense.Title}\" ({expense.Amount:0.##} {trip.Currency}) to \"{trip.Name}\"", tripId, ct);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Expense {ExpenseId} added to trip {TripId}", expense.Id, tripId);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    public async Task<ExpensesDto> UpdateAsync(Guid userId, Guid tripId, Guid expenseId, ExpenseRequest request, CancellationToken ct)
    {
        await _validator.ValidateAndThrowAsync(request, ct);
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, Unused, ct);
        EnsureOpen(trip);
        var expense = await FindAsync(tripId, expenseId, ct);
        EnsureCanChange(expense, userId, role);
        EnsureNotFuture(request.PaidOn);
        var old = expense.Update(request.Title, request.Category, request.Amount, request.PaidOn, request.PaidById, request.Note, BuildShares(trip, request));
        foreach (var s in old) _context.ExpenseShares.Remove(s); // soft delete: the replaced split stays in history
        foreach (var s in expense.Shares) _context.ExpenseShares.Add(s);
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "expense_updated", $"Expense \"{expense.Title}\" was updated"));
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    public async Task<ExpensesDto> DeleteAsync(Guid userId, Guid tripId, Guid expenseId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, Unused, ct);
        EnsureOpen(trip);
        var expense = await FindAsync(tripId, expenseId, ct);
        EnsureCanChange(expense, userId, role);
        foreach (var s in expense.Shares.ToList()) _context.ExpenseShares.Remove(s);
        _context.Expenses.Remove(expense);
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "expense_removed", $"Expense \"{expense.Title}\" was removed"));
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    // ---- helpers ----

    private void EnsureNotFuture(DateOnly paidOn)
    {
        if (paidOn > DateOnly.FromDateTime(_clock.UtcNow).AddDays(1)) throw new DomainException("An expense cannot be dated in the future.");
    }

    private static void EnsureOpen(Trip trip)
    {
        if (!trip.CanEdit) throw new DomainException("Restore the trip before changing its expenses.");
    }

    private static void EnsureCanChange(Expense e, Guid userId, TripRole role)
    {
        if (role != TripRole.TripManager && e.RecordedById != userId)
            throw new ForbiddenException("Only the person who added an expense, or a trip manager, can change it.");
    }

    private async Task<Expense> FindAsync(Guid tripId, Guid expenseId, CancellationToken ct)
        => await _context.Expenses.Include(e => e.Shares).FirstOrDefaultAsync(e => e.Id == expenseId && e.TripId == tripId, ct)
           ?? throw new NotFoundException("Expense", expenseId);

    private static IReadOnlyList<(Guid UserId, decimal Amount)> BuildShares(Trip trip, ExpenseRequest r)
    {
        var members = trip.Members.Select(m => m.UserId).ToHashSet();
        if (!members.Contains(r.PaidById)) throw new DomainException("The person who paid must be a member of the trip.");
        if (r.Participants.Any(p => !members.Contains(p.UserId))) throw new DomainException("Everyone in the split must be a member of the trip.");
        if (r.SplitMode == SplitMode.Equal) return ExpenseMath.SplitEqually(Math.Round(r.Amount, 2, MidpointRounding.AwayFromZero), r.Participants.Select(p => p.UserId).ToList());
        if (r.Participants.Any(p => p.Amount is null)) throw new DomainException("Enter an amount for everyone in the split.");
        return r.Participants.Select(p => (p.UserId, p.Amount!.Value)).ToList();
    }

    private async Task<ExpensesDto> ToDtoAsync(Trip trip, TripRole role, Guid userId, CancellationToken ct)
    {
        var rows = (await _context.Expenses.AsNoTracking().Include(e => e.Shares).Where(e => e.TripId == trip.Id).ToListAsync(ct))
            .OrderByDescending(e => e.PaidOn).ThenByDescending(e => e.CreatedAt).ToList();
        var allocations = (await _context.BudgetAllocations.AsNoTracking().Where(a => a.TripId == trip.Id).ToListAsync(ct)).ToDictionary(a => a.Category, a => a.Amount);
        var names = await TripAccess.NamesAsync(_context, rows.SelectMany(e => e.Shares.Select(s => s.UserId).Append(e.PaidById).Append(e.RecordedById)), ct);
        string NameOf(Guid id) => names.GetValueOrDefault(id, "Former member");
        var open = trip.CanEdit;

        var items = rows.Select(e => new ExpenseDto(e.Id, e.Title, e.Category.ToString(), e.Amount, e.PaidOn, e.PaidById, NameOf(e.PaidById), e.Note,
            NameOf(e.RecordedById), e.Shares.OrderByDescending(s => s.Amount).ThenBy(s => NameOf(s.UserId)).Select(s => new ExpenseShareDto(s.UserId, NameOf(s.UserId), s.Amount)).ToList(),
            open && (role == TripRole.TripManager || e.RecordedById == userId))).ToList();

        var spent = rows.GroupBy(e => e.Category).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
        var byCategory = spent.Keys.Concat(allocations.Keys).Distinct().OrderBy(c => c)
            .Select(c => new CategorySpendDto(c.ToString(), spent.GetValueOrDefault(c), allocations.GetValueOrDefault(c))).ToList();
        return new ExpensesDto(trip.Id, trip.Currency, rows.Sum(e => e.Amount), items, byCategory, open);
    }
}
