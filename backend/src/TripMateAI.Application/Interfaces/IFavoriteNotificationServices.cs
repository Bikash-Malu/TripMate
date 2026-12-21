using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

public interface IFavoriteService
{
    Task<FavoritesDto> ListAsync(Guid userId, CancellationToken ct);
    /// <summary>Saving one that already exists is a no-op that returns the current list.</summary>
    Task<FavoritesDto> AddDestinationAsync(Guid userId, AddFavoriteDestinationRequest request, CancellationToken ct);
    Task<FavoritesDto> AddTripAsync(Guid userId, Guid tripId, CancellationToken ct);
    Task<FavoritesDto> RemoveAsync(Guid userId, Guid favoriteId, CancellationToken ct);
}

public interface INotificationService
{
    Task<NotificationListDto> ListAsync(Guid userId, NotificationListQuery query, CancellationToken ct);
    Task<int> UnreadCountAsync(Guid userId, CancellationToken ct);
    Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct);
    Task MarkAllReadAsync(Guid userId, CancellationToken ct);
    Task DeleteAsync(Guid userId, Guid notificationId, CancellationToken ct);
}
