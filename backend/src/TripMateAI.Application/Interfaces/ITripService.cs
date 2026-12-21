using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

public interface ITripService
{
    Task<PagedResult<TripSummaryDto>> ListAsync(Guid userId, TripListQuery query, CancellationToken ct);
    Task<TripDetailDto> GetAsync(Guid userId, Guid tripId, CancellationToken ct);
    Task<TripDetailDto> CreateAsync(Guid userId, TripRequest request, CancellationToken ct);
    Task<TripDetailDto> UpdateAsync(Guid userId, Guid tripId, TripRequest request, CancellationToken ct);
    /// <param name="action">One of cancel, complete, archive, restore.</param>
    Task<TripDetailDto> ChangeStatusAsync(Guid userId, Guid tripId, string action, CancellationToken ct);
    Task DeleteAsync(Guid userId, Guid tripId, CancellationToken ct);
}
