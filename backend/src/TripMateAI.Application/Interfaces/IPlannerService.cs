using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

public interface IPlannerService
{
    PlannerOptionsDto GetOptions();
    /// <summary>Generates an itinerary and creates the trip (caller becomes TripManager).</summary>
    Task<ItineraryDto> GenerateAsync(Guid userId, GenerateItineraryRequest request, CancellationToken ct);
    Task<ItineraryDto> GetAsync(Guid userId, Guid tripId, CancellationToken ct);
    Task<ItineraryDto> RegenerateAsync(Guid userId, Guid tripId, CancellationToken ct);
    Task<ItineraryDto> AddItemAsync(Guid userId, Guid tripId, Guid dayId, ItineraryItemRequest request, CancellationToken ct);
    Task<ItineraryDto> UpdateItemAsync(Guid userId, Guid tripId, Guid itemId, ItineraryItemRequest request, CancellationToken ct);
    Task<ItineraryDto> DeleteItemAsync(Guid userId, Guid tripId, Guid itemId, CancellationToken ct);
    Task<ItineraryDto> ReorderAsync(Guid userId, Guid tripId, ReorderItineraryRequest request, CancellationToken ct);
}
