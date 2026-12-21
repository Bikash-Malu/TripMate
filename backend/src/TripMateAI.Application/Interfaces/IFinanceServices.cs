using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

public interface IBudgetService
{
    Task<BudgetDto> GetAsync(Guid userId, Guid tripId, CancellationToken ct);
    Task<BudgetDto> SetAsync(Guid userId, Guid tripId, SetBudgetRequest request, CancellationToken ct);
}

public interface IContributionService
{
    Task<ContributionsDto> ListAsync(Guid userId, Guid tripId, CancellationToken ct);
    /// <summary>Divides the trip budget evenly between the current members (leftover cents go to the earliest members).</summary>
    Task<ContributionsDto> SplitEquallyAsync(Guid userId, Guid tripId, CancellationToken ct);
    Task<ContributionsDto> SetTargetAsync(Guid userId, Guid tripId, Guid memberUserId, SetContributionRequest request, CancellationToken ct);
    /// <summary>A member records their own payment; a manager can record one for anybody.</summary>
    Task<ContributionsDto> RecordPaymentAsync(Guid userId, Guid tripId, Guid memberUserId, RecordPaymentRequest request, CancellationToken ct);
    Task<ContributionsDto> VoidPaymentAsync(Guid userId, Guid tripId, Guid memberUserId, Guid paymentId, CancellationToken ct);
}
