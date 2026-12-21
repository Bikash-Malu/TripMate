using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

public interface IMemberService
{
    Task<TripMembersDto> ListAsync(Guid userId, Guid tripId, CancellationToken ct);
    /// <param name="acceptUrlBase">Frontend page that handles the emailed link; the token is appended as a query value.</param>
    Task<TripMembersDto> InviteAsync(Guid userId, Guid tripId, InviteMemberRequest request, string acceptUrlBase, CancellationToken ct);
    Task<TripMembersDto> ResendAsync(Guid userId, Guid tripId, Guid invitationId, string acceptUrlBase, CancellationToken ct);
    Task<TripMembersDto> RevokeAsync(Guid userId, Guid tripId, Guid invitationId, CancellationToken ct);
    Task<TripMembersDto> ChangeRoleAsync(Guid userId, Guid tripId, Guid memberUserId, ChangeMemberRoleRequest request, CancellationToken ct);
    /// <summary>A manager removes someone, or any member removes themselves (leaves).</summary>
    Task RemoveAsync(Guid userId, Guid tripId, Guid memberUserId, CancellationToken ct);

    Task<InvitationPreviewDto> PreviewInvitationAsync(Guid userId, string token, CancellationToken ct);
    Task<InvitationAcceptedDto> AcceptInvitationAsync(Guid userId, string token, CancellationToken ct);
    Task DeclineInvitationAsync(Guid userId, string token, CancellationToken ct);

    /// <summary>Pending, unexpired invitations addressed to the caller's email.</summary>
    Task<IReadOnlyList<MyInvitationDto>> ListMyInvitationsAsync(Guid userId, CancellationToken ct);
    Task<InvitationAcceptedDto> AcceptMyInvitationAsync(Guid userId, Guid invitationId, CancellationToken ct);
    Task DeclineMyInvitationAsync(Guid userId, Guid invitationId, CancellationToken ct);
}
