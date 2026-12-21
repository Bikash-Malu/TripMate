using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TripMateAI.API.Extensions;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>Who is on a trip and who has been invited. Reads need membership; changes need the TripManager role (enforced in the service).</summary>
[Authorize]
[Route("api/trips/{tripId:guid}")]
public class MembersController : BaseController
{
    private readonly IMemberService _members;
    private readonly IConfiguration _config;

    public MembersController(IMemberService members, ICurrentUser user, IConfiguration config)
        : base(user)
    {
        _members = members;
        _config = config;
    }

    private string AcceptUrl => $"{(_config["Frontend:BaseUrl"] ?? "http://localhost:5173").TrimEnd('/')}/invitations/accept";
    private static ActionResult<ApiResponse<TripMembersDto>> Done(TripMembersDto dto) => new OkObjectResult(ApiResponse<TripMembersDto>.Ok(dto));

    [HttpGet("members")]
    public async Task<ActionResult<ApiResponse<TripMembersDto>>> List(Guid tripId, CancellationToken ct)
        => Done(await _members.ListAsync(CurrentUserId, tripId, ct));

    [HttpPost("invitations")]
    [EnableRateLimiting(ServiceCollectionExtensions.InviteRateLimitPolicy)]
    public async Task<ActionResult<ApiResponse<TripMembersDto>>> Invite(Guid tripId, InviteMemberRequest request, CancellationToken ct)
        => Done(await _members.InviteAsync(CurrentUserId, tripId, request, AcceptUrl, ct));

    [HttpPost("invitations/{invitationId:guid}/resend")]
    [EnableRateLimiting(ServiceCollectionExtensions.InviteRateLimitPolicy)]
    public async Task<ActionResult<ApiResponse<TripMembersDto>>> Resend(Guid tripId, Guid invitationId, CancellationToken ct)
        => Done(await _members.ResendAsync(CurrentUserId, tripId, invitationId, AcceptUrl, ct));

    [HttpDelete("invitations/{invitationId:guid}")]
    public async Task<ActionResult<ApiResponse<TripMembersDto>>> Revoke(Guid tripId, Guid invitationId, CancellationToken ct)
        => Done(await _members.RevokeAsync(CurrentUserId, tripId, invitationId, ct));

    [HttpPut("members/{memberUserId:guid}")]
    public async Task<ActionResult<ApiResponse<TripMembersDto>>> ChangeRole(Guid tripId, Guid memberUserId, ChangeMemberRoleRequest request, CancellationToken ct)
        => Done(await _members.ChangeRoleAsync(CurrentUserId, tripId, memberUserId, request, ct));

    /// <summary>A manager removes a member, or a member removes themselves to leave the trip.</summary>
    [HttpDelete("members/{memberUserId:guid}")]
    public async Task<IActionResult> Remove(Guid tripId, Guid memberUserId, CancellationToken ct)
    {
        await _members.RemoveAsync(CurrentUserId, tripId, memberUserId, ct);
        return NoContent();
    }
}

/// <summary>The invitee's side: look at an emailed invitation, then accept or decline it.</summary>
[Authorize]
[Route("api/invitations")]
public class InvitationsController : BaseController
{
    private readonly IMemberService _members;

    public InvitationsController(IMemberService members, ICurrentUser user)
        : base(user)
    {
        _members = members;
    }

    /// <summary>Pending invitations addressed to the caller's email, so they can be answered inside the app.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MyInvitationDto>>>> Mine(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MyInvitationDto>>.Ok(await _members.ListMyInvitationsAsync(CurrentUserId, ct)));

    [HttpPost("{invitationId:guid}/accept")]
    public async Task<ActionResult<ApiResponse<InvitationAcceptedDto>>> AcceptMine(Guid invitationId, CancellationToken ct)
        => Ok(ApiResponse<InvitationAcceptedDto>.Ok(await _members.AcceptMyInvitationAsync(CurrentUserId, invitationId, ct)));

    [HttpPost("{invitationId:guid}/decline")]
    public async Task<IActionResult> DeclineMine(Guid invitationId, CancellationToken ct)
    {
        await _members.DeclineMyInvitationAsync(CurrentUserId, invitationId, ct);
        return NoContent();
    }

    // The token is sent in the body (not the URL) so it does not end up in server logs.
    [HttpPost("preview")]
    public async Task<ActionResult<ApiResponse<InvitationPreviewDto>>> Preview(InvitationTokenRequest request, CancellationToken ct)
        => Ok(ApiResponse<InvitationPreviewDto>.Ok(await _members.PreviewInvitationAsync(CurrentUserId, request.Token, ct)));

    [HttpPost("accept")]
    public async Task<ActionResult<ApiResponse<InvitationAcceptedDto>>> Accept(InvitationTokenRequest request, CancellationToken ct)
        => Ok(ApiResponse<InvitationAcceptedDto>.Ok(await _members.AcceptInvitationAsync(CurrentUserId, request.Token, ct)));

    [HttpPost("decline")]
    public async Task<IActionResult> Decline(InvitationTokenRequest request, CancellationToken ct)
    {
        await _members.DeclineInvitationAsync(CurrentUserId, request.Token, ct);
        return NoContent();
    }
}
