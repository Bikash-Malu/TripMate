namespace TripMateAI.Application.DTOs;

/// <summary>Amounts are never summed across currencies; each currency gets its own total.</summary>
public sealed record CurrencyAmount(string Currency, decimal Amount);

public sealed record UpcomingTripDto(Guid Id, string Name, string Destination, DateOnly StartDate, DateOnly EndDate, int DaysUntilStart);

public sealed record FavoriteDestinationDto(Guid Id, string Name);

public sealed record DashboardSummaryDto(
    int TotalTrips,
    int UpcomingTrips,
    int CompletedTrips,
    int TotalTravelers,
    IReadOnlyList<CurrencyAmount> TotalPlannedBudget,
    IReadOnlyList<CurrencyAmount> TotalActualExpenses,
    IReadOnlyList<CurrencyAmount> PendingContributions,
    IReadOnlyList<UpcomingTripDto> UpcomingTravelDates,
    IReadOnlyList<FavoriteDestinationDto> FavoriteDestinations);

public sealed record MonthlyTravelPoint(string Month, int Trips);
public sealed record BudgetSlice(Guid TripId, string TripName, string Currency, decimal Amount);
public sealed record CategorySlice(string Category, string Currency, decimal Amount);
public sealed record PaymentStatusSlice(string Status, int Count);

public sealed record DashboardStatisticsDto(
    IReadOnlyList<MonthlyTravelPoint> MonthlyTravel,
    IReadOnlyList<BudgetSlice> BudgetDistribution,
    IReadOnlyList<CategorySlice> ExpenseCategories,
    IReadOnlyList<PaymentStatusSlice> PaymentStatus);

public sealed record RecentActivityDto(string Type, string Message, DateTime OccurredAtUtc, Guid? TripId);
