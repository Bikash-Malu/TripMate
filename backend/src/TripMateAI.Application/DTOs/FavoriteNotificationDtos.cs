using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.DTOs;

public sealed record AddFavoriteDestinationRequest(string Name, string? Note = null);

public sealed record FavoriteDestinationItemDto(Guid Id, string Name, string? Note, DateTime AddedAtUtc);
/// <summary><see cref="Id"/> is the favorite's id (used to remove it); <see cref="TripId"/> is the trip.</summary>
public sealed record FavoriteTripDto(Guid Id, Guid TripId, string Name, string Destination, DateOnly StartDate, DateOnly EndDate, TripStatus Status);
public sealed record FavoritesDto(IReadOnlyList<FavoriteDestinationItemDto> Destinations, IReadOnlyList<FavoriteTripDto> Trips, int MaxFavorites);

/// <summary><see cref="TripId"/> is null when the notification is not about a trip, or the trip no longer exists or is no longer yours.</summary>
public sealed record NotificationDto(Guid Id, string Type, string Message, Guid? TripId, string? TripName, DateTime CreatedAtUtc, bool IsRead);
public sealed record NotificationListDto(IReadOnlyList<NotificationDto> Items, int Page, int PageSize, int TotalCount, int UnreadCount);
public sealed record UnreadCountDto(int Count);
public sealed record NotificationListQuery(bool UnreadOnly = false, int Page = 1, int PageSize = 20);

/// <summary>An invitation addressed to the signed-in user's email, shown in the app so it can be answered without the email link.</summary>
public sealed record MyInvitationDto(
    Guid Id, string TripName, string Destination, DateOnly StartDate, DateOnly EndDate, string InvitedByName, string Role, DateTime ExpiresAtUtc);
