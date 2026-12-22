using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

/// <summary>Looks up places and pictures from free public sources. Both calls are conveniences: they return nothing, never an error, when the source is down.</summary>
public interface IPlaceLookup
{
    Task<IReadOnlyList<PlaceSuggestionDto>> SearchAsync(string query, CancellationToken ct);
    Task<PlaceImageDto?> FindImageAsync(string query, CancellationToken ct);
}
