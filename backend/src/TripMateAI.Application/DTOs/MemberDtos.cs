using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.DTOs;

public sealed record InviteMemberRequest(string Email, TripRole Role = TripRole.NormalUser);
public sealed record ChangeMemberRoleRequest(TripRole Role);
public sealed record InvitationTokenRequest(string Token);

public sealed record TripInvitationDto(Guid Id, string Email, string Role, string InvitedByName, DateTime SentAtUtc, DateTime ExpiresAtUtc, bool IsExpired);

/// <summary>Members for everyone; pending invitations only for managers (others get an empty list).</summary>
public sealed record TripMembersDto(
    IReadOnlyList<TripMemberDto> Members, IReadOnlyList<TripInvitationDto> Invitations, bool CanManage, int MaxMembers);

/// <summary>What an invitee sees before accepting. <see cref="State"/> is Pending, Expired, Accepted, Declined or Revoked.</summary>
public sealed record InvitationPreviewDto(
    string TripName, string Destination, DateOnly StartDate, DateOnly EndDate, string InvitedByName, string Role,
    string Email, string State, bool MatchesYourAccount, bool AlreadyMember);

public sealed record InvitationAcceptedDto(Guid TripId, string TripName);
