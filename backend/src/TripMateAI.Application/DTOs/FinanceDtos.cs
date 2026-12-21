using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.DTOs;

public sealed record AllocationInput(ExpenseCategory Category, decimal Amount);
/// <summary>The complete set of allocations: categories left out are cleared.</summary>
public sealed record SetBudgetRequest(IReadOnlyList<AllocationInput> Allocations);
public sealed record SetContributionRequest(decimal Target);
public sealed record RecordPaymentRequest(decimal Amount, DateOnly PaidOn, string? Note);

public sealed record AllocationDto(string Category, decimal Amount, decimal PercentOfBudget);

public sealed record BudgetDto(
    Guid TripId, string Currency, decimal TotalBudget, decimal Allocated, decimal Unallocated,
    IReadOnlyList<AllocationDto> Allocations, bool CanManage);

public sealed record PaymentDto(Guid Id, decimal Amount, DateOnly PaidOn, string? Note, string RecordedByName, DateTime RecordedAtUtc);

/// <summary><see cref="Status"/> is NotSet, Pending, PartiallyPaid or Paid.</summary>
public sealed record ContributionDto(
    Guid UserId, string Name, bool IsYou, bool IsSet, decimal Target, decimal Paid, decimal Outstanding, string Status,
    IReadOnlyList<PaymentDto> Payments);

/// <param name="IsOpen">False while the trip is cancelled or archived: nothing can change.</param>
public sealed record ContributionsDto(
    Guid TripId, string Currency, decimal TotalBudget, IReadOnlyList<ContributionDto> Members,
    decimal TotalTarget, decimal TotalPaid, decimal TotalOutstanding, bool IsOpen, bool CanManage);
