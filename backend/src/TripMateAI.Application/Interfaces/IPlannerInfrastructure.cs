using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.Interfaces;

/// <summary>Validated planner inputs handed to the AI model.</summary>
public sealed record PlannerPreferences(
    string Destination, DateOnly StartDate, DateOnly EndDate, decimal Budget, string Currency, GroupType GroupType,
    int Travelers, IReadOnlyList<string> Interests, TripPace Pace, AccommodationLevel Accommodation, string? Notes)
{
    public int DayCount => EndDate.DayNumber - StartDate.DayNumber + 1;
}

/// <summary>
/// What the model proposed. Deliberately has no coordinates, photo URLs or place ids: those are never taken from AI output.
/// </summary>
public sealed record AiItinerary(string? TripTitle, string Summary, IReadOnlyList<AiDay> Days);
public sealed record AiDay(string Title, string? Notes, IReadOnlyList<AiItem> Items);
public sealed record AiItem(ItineraryItemType Type, string Name, string? Description, string? StartTime,
    int? DurationMinutes, decimal EstimatedCost, string? Address);

public interface IItineraryGenerator
{
    /// <exception cref="TripMateAI.Domain.Exceptions.FeatureNotConfiguredException">No API key.</exception>
    /// <exception cref="TripMateAI.Domain.Exceptions.ExternalServiceException">Provider failure or unusable response.</exception>
    Task<AiItinerary> GenerateAsync(PlannerPreferences preferences, CancellationToken ct);
}
