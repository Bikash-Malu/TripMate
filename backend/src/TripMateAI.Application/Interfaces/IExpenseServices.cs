using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

public interface IExpenseService
{
    Task<ExpensesDto> ListAsync(Guid userId, Guid tripId, CancellationToken ct);
    Task<ExpensesDto> CreateAsync(Guid userId, Guid tripId, ExpenseRequest request, CancellationToken ct);
    /// <summary>The person who recorded it, or a manager.</summary>
    Task<ExpensesDto> UpdateAsync(Guid userId, Guid tripId, Guid expenseId, ExpenseRequest request, CancellationToken ct);
    Task<ExpensesDto> DeleteAsync(Guid userId, Guid tripId, Guid expenseId, CancellationToken ct);
}

public interface ISettlementService
{
    Task<SettlementSummaryDto> GetAsync(Guid userId, Guid tripId, CancellationToken ct);
    /// <summary>Recorded by the payer, the receiver or a manager.</summary>
    Task<SettlementSummaryDto> RecordAsync(Guid userId, Guid tripId, RecordSettlementRequest request, CancellationToken ct);
    Task<SettlementSummaryDto> VoidAsync(Guid userId, Guid tripId, Guid settlementId, CancellationToken ct);
}
