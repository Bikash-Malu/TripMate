using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>The signed-in user's own saved destinations and starred trips.</summary>
[Authorize]
[Route("api/favorites")]
public class FavoritesController : BaseController
{
    private readonly IFavoriteService _favorites;

    public FavoritesController(IFavoriteService favorites, ICurrentUser user)
        : base(user)
    {
        _favorites = favorites;
    }

    private static ActionResult<ApiResponse<FavoritesDto>> Done(FavoritesDto dto) => new OkObjectResult(ApiResponse<FavoritesDto>.Ok(dto));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<FavoritesDto>>> List(CancellationToken ct) => Done(await _favorites.ListAsync(CurrentUserId, ct));

    [HttpPost("destinations")]
    public async Task<ActionResult<ApiResponse<FavoritesDto>>> AddDestination(AddFavoriteDestinationRequest request, CancellationToken ct)
        => Done(await _favorites.AddDestinationAsync(CurrentUserId, request, ct));

    [HttpPost("trips/{tripId:guid}")]
    public async Task<ActionResult<ApiResponse<FavoritesDto>>> AddTrip(Guid tripId, CancellationToken ct) => Done(await _favorites.AddTripAsync(CurrentUserId, tripId, ct));

    [HttpDelete("{favoriteId:guid}")]
    public async Task<ActionResult<ApiResponse<FavoritesDto>>> Remove(Guid favoriteId, CancellationToken ct) => Done(await _favorites.RemoveAsync(CurrentUserId, favoriteId, ct));
}

/// <summary>The signed-in user's notifications. Someone else's notification is a 404.</summary>
[Authorize]
[Route("api/notifications")]
public class NotificationsController : BaseController
{
    private readonly INotificationService _notifications;

    public NotificationsController(INotificationService notifications, ICurrentUser user)
        : base(user)
    {
        _notifications = notifications;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<NotificationListDto>>> List([FromQuery] NotificationListQuery query, CancellationToken ct)
        => Ok(ApiResponse<NotificationListDto>.Ok(await _notifications.ListAsync(CurrentUserId, query, ct)));

    [HttpGet("unread-count")]
    public async Task<ActionResult<ApiResponse<UnreadCountDto>>> UnreadCount(CancellationToken ct)
        => Ok(ApiResponse<UnreadCountDto>.Ok(new UnreadCountDto(await _notifications.UnreadCountAsync(CurrentUserId, ct))));

    [HttpPost("{notificationId:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid notificationId, CancellationToken ct)
    {
        await _notifications.MarkReadAsync(CurrentUserId, notificationId, ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await _notifications.MarkAllReadAsync(CurrentUserId, ct);
        return NoContent();
    }

    [HttpDelete("{notificationId:guid}")]
    public async Task<IActionResult> Delete(Guid notificationId, CancellationToken ct)
    {
        await _notifications.DeleteAsync(CurrentUserId, notificationId, ct);
        return NoContent();
    }
}
