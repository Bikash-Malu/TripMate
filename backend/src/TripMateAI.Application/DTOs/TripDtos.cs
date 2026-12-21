using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.DTOs;

public sealed record TripListQuery(string? Search = null, string? Status = null, string? Sort = null, int Page = 1, int PageSize = 12);

public sealed record TripRequest(
    string Name, string Destination, DateOnly StartDate, DateOnly EndDate, GroupType GroupType,
    decimal Budget, string Currency, string? Description);

public sealed record TripSummaryDto(
    Guid Id, string Name, string Destination, DateOnly StartDate, DateOnly EndDate, TripStatus Status, GroupType GroupType,
    decimal TotalBudget, string Currency, int MemberCount, string YourRole, bool HasItinerary);

public sealed record TripMemberDto(Guid UserId, string Name, string Role, DateTime JoinedAtUtc, bool IsYou);

public sealed record TripActivityDto(string Type, string Message, DateTime OccurredAtUtc, string? ActorName);

public sealed record TripItinerarySummaryDto(int Version, int DayCount, decimal EstimatedTotal, bool OutOfSync);

public sealed record TripDetailDto(
    Guid Id, string Name, string Destination, DateOnly StartDate, DateOnly EndDate, TripStatus Status, GroupType GroupType,
    decimal TotalBudget, string Currency, string? Description, int DurationDays, int? DaysUntilStart, string YourRole,
    IReadOnlyList<string> AvailableActions, IReadOnlyList<TripMemberDto> Members, TripItinerarySummaryDto? Itinerary,
    IReadOnlyList<TripActivityDto> Activity);
