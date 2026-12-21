using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.DTOs;

public sealed record GenerateItineraryRequest(
    string Destination, DateOnly StartDate, DateOnly EndDate, decimal Budget, string Currency,
    GroupType GroupType, int Travelers, IReadOnlyList<string> Interests, TripPace Pace,
    AccommodationLevel Accommodation, string? Notes);

/// <summary>Create or fully replace an item. StartTime is "HH:mm".</summary>
public sealed record ItineraryItemRequest(
    ItineraryItemType Type, string Name, string? Description, string? StartTime,
    int? DurationMinutes, decimal EstimatedCost, string? Address);

public sealed record DayLayoutRequest(Guid DayId, IReadOnlyList<Guid> ItemIds);
public sealed record ReorderItineraryRequest(IReadOnlyList<DayLayoutRequest> Days);

public sealed record ItineraryItemDto(
    Guid Id, ItineraryItemType Type, string Name, string? Description, string? StartTime, int? DurationMinutes,
    decimal EstimatedCost, string? Address);

public sealed record ItineraryDayDto(
    Guid Id, int DayNumber, DateOnly Date, string Title, string? Notes, decimal EstimatedCost,
    IReadOnlyList<ItineraryItemDto> Items);

public sealed record ItineraryDto(
    Guid TripId, string TripName, string Destination, DateOnly StartDate, DateOnly EndDate, string Currency,
    decimal Budget, string Summary, string Source, int Version, DateTime GeneratedAtUtc,
    decimal EstimatedTotal, bool OverBudget, string YourRole, bool OutOfSync,
    IReadOnlyList<ItineraryDayDto> Days);

public sealed record PlannerOptionsDto(
    IReadOnlyList<string> Interests, IReadOnlyList<string> Paces, IReadOnlyList<string> AccommodationLevels,
    IReadOnlyList<string> GroupTypes, IReadOnlyList<string> ItemTypes, int MaxDays, int MaxTravelers);
