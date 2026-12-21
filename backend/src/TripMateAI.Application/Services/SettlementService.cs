using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;
using TripMateAI.Domain.Services;

namespace TripMateAI.Application.Services;

/// <summary>
/// Who owes whom once the shared expenses are added up. Balances are worked out from the expenses and the settlements already
/// recorded, and a short list of payments that would square everyone is suggested. People who left the trip stay in the
/// balances until they are settled, otherwise the others would be left short.
/// </summary>
public sealed class SettlementService : ISettlementService
{
    private readonly IAppDbContext _context;
    private readonly IDateTimeProvider _clock;
    private readonly INotifier _notifier;
    private readonly IValidator<RecordSettlementRequest> _validator;

    public SettlementService(
        IAppDbContext context,
        IDateTimeProvider clock,
        INotifier notifier,
        IValidator<RecordSettlementRequest> validator)
    {
        _context = context;
        _clock = clock;
        _notifier = notifier;
        _validator = validator;
    }

    public async Task<SettlementSummaryDto> GetAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, _) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, "", ct);
        return await ToDtoAsync(trip, userId, ct);
    }

    public async Task<SettlementSummaryDto> RecordAsync(Guid userId, Guid tripId, RecordSettlementRequest request, CancellationToken ct)
    {
        await _validator.ValidateAndThrowAsync(request, ct);
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, "", ct);
        if (!trip.CanEdit) throw new DomainException("Restore the trip before recording settlements.");
        if (role != TripRole.TripManager && userId != request.FromUserId && userId != request.ToUserId)
            throw new ForbiddenException("You can only record a payment you made or received.");
        if (request.PaidOn > DateOnly.FromDateTime(_clock.UtcNow).AddDays(1)) throw new DomainException("A settlement cannot be dated in the future.");

        var data = await LoadAsync(trip, ct);
        if (!data.People.Contains(request.FromUserId) || !data.People.Contains(request.ToUserId))
            throw new DomainException("Both people must be part of this trip's expenses.");

        var settlement = Settlement.Create(tripId, userId, request.FromUserId, request.ToUserId, request.Amount, request.PaidOn, request.Note);
        _context.Settlements.Add(settlement);
        var names = await TripAccess.NamesAsync(_context, [request.FromUserId, request.ToUserId], ct);
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "settlement_recorded",
            $"{names.GetValueOrDefault(request.FromUserId, "A member")} paid {names.GetValueOrDefault(request.ToUserId, "a member")} {settlement.Amount:0.##} {trip.Currency}"));
        await _notifier.NotifyAsync(userId, [request.FromUserId, request.ToUserId], "settlement_recorded",
            $"{{actor}} recorded that {names.GetValueOrDefault(request.FromUserId, "a member")} paid {names.GetValueOrDefault(request.ToUserId, "a member")} {settlement.Amount:0.##} {trip.Currency} in \"{trip.Name}\"", tripId, ct);
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, userId, ct);
    }

    public async Task<SettlementSummaryDto> VoidAsync(Guid userId, Guid tripId, Guid settlementId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, "", ct);
        if (!trip.CanEdit) throw new DomainException("Restore the trip before changing settlements.");
        var s = await _context.Settlements.FirstOrDefaultAsync(x => x.Id == settlementId && x.TripId == tripId, ct) ?? throw new NotFoundException("Settlement", settlementId);
        if (!CanVoid(s, userId, role)) throw new ForbiddenException("Only the people involved, or a trip manager, can remove a settlement.");
        _context.Settlements.Remove(s); // soft delete
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "settlement_voided", $"A settlement of {s.Amount:0.##} {trip.Currency} was removed"));
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, userId, ct);
    }

    private static bool CanVoid(Settlement s, Guid userId, TripRole role)
        => role == TripRole.TripManager || s.FromUserId == userId || s.ToUserId == userId || s.RecordedById == userId;

    private sealed record Data(List<Expense> Expenses, List<Settlement> Settlements, HashSet<Guid> People, Dictionary<Guid, decimal> Balances);

    private async Task<Data> LoadAsync(Trip trip, CancellationToken ct)
    {
        var expenses = await _context.Expenses.AsNoTracking().Include(e => e.Shares).Where(e => e.TripId == trip.Id).ToListAsync(ct);
        var settlements = (await _context.Settlements.AsNoTracking().Where(s => s.TripId == trip.Id).ToListAsync(ct)).OrderByDescending(s => s.PaidOn).ThenByDescending(s => s.CreatedAt).ToList();
        var people = trip.Members.Select(m => m.UserId)
            .Concat(expenses.SelectMany(e => e.Shares.Select(s => s.UserId).Append(e.PaidById)))
            .Concat(settlements.SelectMany(s => new[] { s.FromUserId, s.ToUserId })).ToHashSet();
        var balances = ExpenseMath.Balances(
            expenses.Select(e => (e.PaidById, e.Amount)), expenses.SelectMany(e => e.Shares.Select(s => (s.UserId, s.Amount))),
            settlements.Select(s => (s.FromUserId, s.ToUserId, s.Amount)));
        foreach (var p in people) balances.TryAdd(p, 0);
        return new Data(expenses, settlements, people, balances);
    }

    private async Task<SettlementSummaryDto> ToDtoAsync(Trip trip, Guid userId, CancellationToken ct)
    {
        var role = trip.Members.First(m => m.UserId == userId).Role;
        var d = await LoadAsync(trip, ct);
        var names = await TripAccess.NamesAsync(_context, d.People, ct);
        string NameOf(Guid id) => names.GetValueOrDefault(id, "Former member");
        var members = trip.Members.Select(m => m.UserId).ToHashSet();
        var paid = d.Expenses.GroupBy(e => e.PaidById).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
        var owed = d.Expenses.SelectMany(e => e.Shares).GroupBy(s => s.UserId).ToDictionary(g => g.Key, g => g.Sum(s => s.Amount));

        var balances = d.People.Select(p => new BalanceDto(p, NameOf(p), p == userId, members.Contains(p), paid.GetValueOrDefault(p), owed.GetValueOrDefault(p), d.Balances[p]))
            .OrderByDescending(b => b.IsMember).ThenByDescending(b => b.Net).ThenBy(b => b.Name).ToList();
        var transfers = ExpenseMath.PlanTransfers(d.Balances).Select(t => new TransferDto(t.From, NameOf(t.From), t.To, NameOf(t.To), t.Amount)).ToList();
        var settlements = d.Settlements.Select(s => new SettlementDto(s.Id, s.FromUserId, NameOf(s.FromUserId), s.ToUserId, NameOf(s.ToUserId), s.Amount, s.PaidOn, s.Note,
            NameOf(s.RecordedById), trip.CanEdit && CanVoid(s, userId, role))).ToList();
        return new SettlementSummaryDto(trip.Id, trip.Currency, balances, transfers, settlements, transfers.Count == 0, trip.CanEdit);
    }
}
