using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.DTOs;

public enum SplitMode { Equal = 0, Exact = 1 }

/// <summary>For <see cref="SplitMode.Equal"/> only the user matters; for <see cref="SplitMode.Exact"/> every amount is required and must add up to the expense.</summary>
public sealed record ParticipantInput(Guid UserId, decimal? Amount = null);

public sealed record ExpenseRequest(
    string Title, ExpenseCategory Category, decimal Amount, DateOnly PaidOn, Guid PaidById, string? Note,
    SplitMode SplitMode, IReadOnlyList<ParticipantInput> Participants);

public sealed record ExpenseShareDto(Guid UserId, string Name, decimal Amount);

public sealed record ExpenseDto(
    Guid Id, string Title, string Category, decimal Amount, DateOnly PaidOn, Guid PaidById, string PaidByName, string? Note,
    string RecordedByName, IReadOnlyList<ExpenseShareDto> Shares, bool CanEdit);

/// <summary><see cref="Allocated"/> comes from the budget breakdown (0 when none was set for that category).</summary>
public sealed record CategorySpendDto(string Category, decimal Spent, decimal Allocated);

public sealed record ExpensesDto(
    Guid TripId, string Currency, decimal Total, IReadOnlyList<ExpenseDto> Expenses, IReadOnlyList<CategorySpendDto> ByCategory, bool IsOpen);

public sealed record RecordSettlementRequest(Guid FromUserId, Guid ToUserId, decimal Amount, DateOnly PaidOn, string? Note);

/// <summary>Net is positive when the person is owed money, negative when they owe. It already includes recorded settlements.</summary>
public sealed record BalanceDto(Guid UserId, string Name, bool IsYou, bool IsMember, decimal Paid, decimal Owed, decimal Net);
public sealed record TransferDto(Guid FromUserId, string FromName, Guid ToUserId, string ToName, decimal Amount);
public sealed record SettlementDto(
    Guid Id, Guid FromUserId, string FromName, Guid ToUserId, string ToName, decimal Amount, DateOnly PaidOn, string? Note,
    string RecordedByName, bool CanVoid);

public sealed record SettlementSummaryDto(
    Guid TripId, string Currency, IReadOnlyList<BalanceDto> Balances, IReadOnlyList<TransferDto> Transfers,
    IReadOnlyList<SettlementDto> Settlements, bool IsSettled, bool IsOpen);
