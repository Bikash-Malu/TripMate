using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

/// <summary>
/// Who owes what towards a trip and what has been paid. Everyone on the trip sees all contributions (it is a shared pot);
/// a member records their own payments, a manager sets targets and can record or void anyone's. Only current members are
/// shown, so someone who leaves drops out of the totals and gets their record back if they rejoin.
/// </summary>
public sealed class ContributionService : IContributionService
{
    private readonly IAppDbContext _context;
    private readonly IDateTimeProvider _clock;
    private readonly INotifier _notifier;
    private readonly IValidator<SetContributionRequest> _targetValidator;
    private readonly IValidator<RecordPaymentRequest> _paymentValidator;
    private readonly ILogger<ContributionService> _logger;

    public ContributionService(
        IAppDbContext context,
        IDateTimeProvider clock,
        INotifier notifier,
        IValidator<SetContributionRequest> targetValidator,
        IValidator<RecordPaymentRequest> paymentValidator,
        ILogger<ContributionService> logger)
    {
        _context = context;
        _clock = clock;
        _notifier = notifier;
        _targetValidator = targetValidator;
        _paymentValidator = paymentValidator;
        _logger = logger;
    }

    private const string OnlyManagers = "Only a trip manager can set contributions.";

    public async Task<ContributionsDto> ListAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, OnlyManagers, ct);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    public async Task<ContributionsDto> SplitEquallyAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: true, OnlyManagers, ct);
        EnsureOpen(trip);
        var members = trip.Members.OrderByDescending(m => m.Role == TripRole.TripManager).ThenBy(m => m.JoinedAtUtc).ToList();
        var cents = (long)Math.Round(trip.TotalBudget * 100, 0, MidpointRounding.AwayFromZero);
        var each = cents / members.Count;
        var extra = (int)(cents % members.Count); // the first members absorb leftover cents so shares add up exactly

        var existing = await Load(tripId, ct);
        for (var i = 0; i < members.Count; i++)
        {
            var share = (each + (i < extra ? 1 : 0)) / 100m;
            var c = existing.FirstOrDefault(x => x.UserId == members[i].UserId);
            if (c is null) _context.Contributions.Add(Contribution.Create(tripId, members[i].UserId, share));
            else c.SetTarget(share);
        }
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "contributions_split",
            $"The budget of {trip.TotalBudget:0.##} {trip.Currency} was split equally between {members.Count} {(members.Count == 1 ? "member" : "members")}"));
        await _notifier.NotifyAsync(userId, members.Select(m => m.UserId), "contribution_set",
            $"{{actor}} split the budget of \"{trip.Name}\" equally. See what you contribute.", tripId, ct);
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    public async Task<ContributionsDto> SetTargetAsync(Guid userId, Guid tripId, Guid memberUserId, SetContributionRequest request, CancellationToken ct)
    {
        await _targetValidator.ValidateAndThrowAsync(request, ct);
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: true, OnlyManagers, ct);
        EnsureOpen(trip);
        EnsureMember(trip, memberUserId);
        var c = (await Load(tripId, ct)).FirstOrDefault(x => x.UserId == memberUserId);
        if (c is null) _context.Contributions.Add(Contribution.Create(tripId, memberUserId, request.Target));
        else c.SetTarget(request.Target);
        var names = await TripAccess.NamesAsync(_context, [memberUserId], ct);
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "contribution_set",
            $"{names.GetValueOrDefault(memberUserId, "A member")}'s contribution was set to {Math.Round(request.Target, 2):0.##} {trip.Currency}"));
        await _notifier.NotifyAsync(userId, [memberUserId], "contribution_set",
            $"{{actor}} set your contribution for \"{trip.Name}\" to {Math.Round(request.Target, 2):0.##} {trip.Currency}", tripId, ct);
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    public async Task<ContributionsDto> RecordPaymentAsync(Guid userId, Guid tripId, Guid memberUserId, RecordPaymentRequest request, CancellationToken ct)
    {
        await _paymentValidator.ValidateAndThrowAsync(request, ct);
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, OnlyManagers, ct);
        if (memberUserId != userId && role != TripRole.TripManager) throw new ForbiddenException("You can only record your own payments.");
        EnsureOpen(trip);
        EnsureMember(trip, memberUserId);
        if (request.PaidOn > DateOnly.FromDateTime(_clock.UtcNow).AddDays(1)) throw new DomainException("A payment cannot be dated in the future.");

        var c = (await Load(tripId, ct)).FirstOrDefault(x => x.UserId == memberUserId)
            ?? throw new DomainException("No contribution has been set for this member yet.");
        var payment = c.AddPayment(request.Amount, request.PaidOn, request.Note, userId);
        _context.Payments.Add(payment);
        var names = await TripAccess.NamesAsync(_context, [memberUserId], ct);
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "payment_recorded",
            $"A payment of {payment.Amount:0.##} {trip.Currency} was recorded for {names.GetValueOrDefault(memberUserId, "a member")}"));
        await _notifier.NotifyAsync(userId, [memberUserId], "payment_recorded",
            $"{{actor}} recorded a payment of {payment.Amount:0.##} {trip.Currency} from you for \"{trip.Name}\"", tripId, ct);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Payment {PaymentId} recorded on trip {TripId}", payment.Id, tripId);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    public async Task<ContributionsDto> VoidPaymentAsync(Guid userId, Guid tripId, Guid memberUserId, Guid paymentId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, manager: false, OnlyManagers, ct);
        if (memberUserId != userId && role != TripRole.TripManager) throw new ForbiddenException("You can only remove your own payments.");
        EnsureOpen(trip);
        var c = (await Load(tripId, ct)).FirstOrDefault(x => x.UserId == memberUserId) ?? throw new NotFoundException("Payment", paymentId);
        var payment = c.RemovePayment(paymentId);
        _context.Payments.Remove(payment); // soft delete
        var names = await TripAccess.NamesAsync(_context, [memberUserId], ct);
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "payment_voided",
            $"A payment of {payment.Amount:0.##} {trip.Currency} for {names.GetValueOrDefault(memberUserId, "a member")} was removed"));
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, role, userId, ct);
    }

    // ---- helpers ----

    private static void EnsureOpen(Trip trip)
    {
        if (!trip.CanEdit) throw new DomainException("Restore the trip before changing its contributions.");
    }

    private static void EnsureMember(Trip trip, Guid userId)
    {
        if (trip.Members.All(m => m.UserId != userId)) throw new NotFoundException("Member", userId);
    }

    private Task<List<Contribution>> Load(Guid tripId, CancellationToken ct)
        => _context.Contributions.Include(c => c.Payments).Where(c => c.TripId == tripId).ToListAsync(ct);

    private async Task<ContributionsDto> ToDtoAsync(Trip trip, TripRole role, Guid userId, CancellationToken ct)
    {
        var rows = await _context.Contributions.AsNoTracking().Include(c => c.Payments).Where(c => c.TripId == trip.Id).ToListAsync(ct);
        var names = await TripAccess.NamesAsync(_context, trip.Members.Select(m => m.UserId).Concat(rows.SelectMany(r => r.Payments.Select(p => p.RecordedById))), ct);
        string NameOf(Guid id) => names.GetValueOrDefault(id, "Former member");

        var members = trip.Members.OrderByDescending(m => m.Role == TripRole.TripManager).ThenBy(m => m.JoinedAtUtc).Select(m =>
        {
            var c = rows.FirstOrDefault(r => r.UserId == m.UserId);
            if (c is null) return new ContributionDto(m.UserId, NameOf(m.UserId), m.UserId == userId, false, 0, 0, 0, "NotSet", []);
            var payments = c.Payments.OrderByDescending(p => p.PaidOn).ThenByDescending(p => p.CreatedAt)
                .Select(p => new PaymentDto(p.Id, p.Amount, p.PaidOn, p.Note, NameOf(p.RecordedById), p.CreatedAt)).ToList();
            return new ContributionDto(m.UserId, NameOf(m.UserId), m.UserId == userId, true, c.Target, c.Paid, c.Outstanding, c.Status.ToString(), payments);
        }).ToList();

        return new ContributionsDto(trip.Id, trip.Currency, trip.TotalBudget, members,
            members.Sum(m => m.Target), members.Sum(m => m.Paid), members.Sum(m => m.Outstanding),
            trip.CanEdit, role == TripRole.TripManager && trip.CanEdit);
    }
}
