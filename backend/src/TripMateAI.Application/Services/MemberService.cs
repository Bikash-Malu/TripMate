using System.Net;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

public sealed class MemberService : IMemberService
{
    private readonly IAppDbContext _context;
    private readonly ITokenService _tokens;
    private readonly IEmailSender _email;
    private readonly IDateTimeProvider _clock;
    private readonly INotifier _notifier;
    private readonly IValidator<InviteMemberRequest> _inviteValidator;
    private readonly IValidator<ChangeMemberRoleRequest> _roleValidator;
    private readonly ILogger<MemberService> _logger;

    public MemberService(
        IAppDbContext context,
        ITokenService tokens,
        IEmailSender email,
        IDateTimeProvider clock,
        INotifier notifier,
        IValidator<InviteMemberRequest> inviteValidator,
        IValidator<ChangeMemberRoleRequest> roleValidator,
        ILogger<MemberService> logger)
    {
        _context = context;
        _tokens = tokens;
        _email = email;
        _clock = clock;
        _notifier = notifier;
        _inviteValidator = inviteValidator;
        _roleValidator = roleValidator;
        _logger = logger;
    }

    public async Task<TripMembersDto> ListAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, _) = await LoadAsync(userId, tripId, manager: false, ct);
        return await ToDtoAsync(trip, userId, ct);
    }

    public async Task<TripMembersDto> InviteAsync(Guid userId, Guid tripId, InviteMemberRequest request, string acceptUrlBase, CancellationToken ct)
    {
        await _inviteValidator.ValidateAndThrowAsync(request, ct);
        var (trip, _) = await LoadAsync(userId, tripId, manager: true, ct);
        if (!trip.CanChangeMembers) throw new DomainException("Restore the trip before inviting people.");

        var normalized = User.Normalize(request.Email);
        var memberIds = trip.Members.Select(m => m.UserId).ToList();
        if (await _context.Users.AnyAsync(u => u.NormalizedEmail == normalized && memberIds.Contains(u.Id), ct))
            throw new DomainException("This person is already a member of the trip.");

        var now = _clock.UtcNow;
        var raw = _tokens.GenerateOpaqueToken();
        var existing = await _context.TripInvitations.FirstOrDefaultAsync(
            i => i.TripId == tripId && i.NormalizedEmail == normalized && i.Status == InvitationStatus.Pending, ct);
        TripInvitation invitation;
        if (existing is not null)
        {
            // Inviting the same address again re-sends: a new link replaces the old one instead of creating a duplicate.
            existing.Refresh(_tokens.Hash(raw), now, request.Role);
            invitation = existing;
        }
        else
        {
            if (trip.Members.Count + await PendingCountAsync(tripId, now, ct) >= Trip.MaxMembers)
                throw new DomainException($"A trip can have at most {Trip.MaxMembers} members, including pending invitations.");
            invitation = TripInvitation.Create(tripId, userId, request.Email, request.Role, _tokens.Hash(raw), now);
            _context.TripInvitations.Add(invitation);
        }
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "member_invited", $"{invitation.Email} was invited to the trip"));
        var invitee = await _context.Users.AsNoTracking().Where(u => u.NormalizedEmail == normalized).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct);
        if (invitee is { } inviteeId)
            await _notifier.NotifyAsync(userId, [inviteeId], "invitation_received", $"{{actor}} invited you to join \"{trip.Name}\"", null, ct);
        await _context.SaveChangesAsync(ct);
        await SendInviteEmailAsync(trip, invitation, raw, acceptUrlBase, userId, ct);
        _logger.LogInformation("Invitation {InvitationId} issued for trip {TripId}", invitation.Id, tripId);
        return await ToDtoAsync(trip, userId, ct);
    }

    public async Task<TripMembersDto> ResendAsync(Guid userId, Guid tripId, Guid invitationId, string acceptUrlBase, CancellationToken ct)
    {
        var (trip, _) = await LoadAsync(userId, tripId, manager: true, ct);
        var invitation = await FindPendingAsync(tripId, invitationId, ct);
        var raw = _tokens.GenerateOpaqueToken();
        invitation.Refresh(_tokens.Hash(raw), _clock.UtcNow);
        await _context.SaveChangesAsync(ct);
        await SendInviteEmailAsync(trip, invitation, raw, acceptUrlBase, userId, ct);
        return await ToDtoAsync(trip, userId, ct);
    }

    public async Task<TripMembersDto> RevokeAsync(Guid userId, Guid tripId, Guid invitationId, CancellationToken ct)
    {
        var (trip, _) = await LoadAsync(userId, tripId, manager: true, ct);
        var invitation = await FindPendingAsync(tripId, invitationId, ct);
        invitation.Revoke();
        _context.TripActivities.Add(TripActivity.Create(tripId, userId, "invitation_revoked", $"The invitation for {invitation.Email} was withdrawn"));
        await _context.SaveChangesAsync(ct);
        return await ToDtoAsync(trip, userId, ct);
    }

    public async Task<TripMembersDto> ChangeRoleAsync(Guid userId, Guid tripId, Guid memberUserId, ChangeMemberRoleRequest request, CancellationToken ct)
    {
        await _roleValidator.ValidateAndThrowAsync(request, ct);
        var (trip, _) = await LoadAsync(userId, tripId, manager: true, ct);
        var before = trip.Members.FirstOrDefault(m => m.UserId == memberUserId)?.Role;
        trip.ChangeMemberRole(memberUserId, request.Role);
        if (before != request.Role)
        {
            var name = await NameAsync(memberUserId, ct);
            _context.TripActivities.Add(TripActivity.Create(tripId, userId, "member_role_changed",
                $"{name} is now {(request.Role == TripRole.TripManager ? "a manager" : "a member")}"));
            await _notifier.NotifyAsync(userId, [memberUserId], "member_role_changed",
                $"{{actor}} made you {(request.Role == TripRole.TripManager ? "a manager" : "a member")} of \"{trip.Name}\"", tripId, ct);
        }
        await _context.SaveChangesAsync(ct);
        // A manager can demote themselves; what they may do afterwards depends on their new role.
        return await ToDtoAsync(trip, userId, ct);
    }

    public async Task RemoveAsync(Guid userId, Guid tripId, Guid memberUserId, CancellationToken ct)
    {
        var (trip, _) = await LoadAsync(userId, tripId, manager: userId != memberUserId, ct);
        var removed = trip.RemoveMember(memberUserId);
        _context.TripMembers.Remove(removed); // soft delete in the persistence layer
        var name = await NameAsync(memberUserId, ct);
        _context.TripActivities.Add(userId == memberUserId
            ? TripActivity.Create(tripId, userId, "member_left", $"{name} left the trip")
            : TripActivity.Create(tripId, userId, "member_removed", $"{name} was removed from the trip"));
        if (userId == memberUserId)
            await _notifier.NotifyAsync(userId, Managers(trip), "member_left", $"{{actor}} left \"{trip.Name}\"", tripId, ct);
        else
            await _notifier.NotifyAsync(userId, [memberUserId], "member_removed", $"{{actor}} removed you from \"{trip.Name}\"", null, ct);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Member {MemberId} removed from trip {TripId}", memberUserId, tripId);
    }

    // ---- invitee side ----

    public async Task<InvitationPreviewDto> PreviewInvitationAsync(Guid userId, string token, CancellationToken ct)
    {
        var (invitation, trip, me) = await FindByTokenAsync(userId, token, ct);
        var inviter = await NameAsync(invitation.InvitedById, ct);
        var state = invitation.Status != InvitationStatus.Pending ? invitation.Status.ToString()
            : invitation.IsOpen(_clock.UtcNow) ? "Pending" : "Expired";
        return new InvitationPreviewDto(trip.Name, trip.Destination, trip.StartDate, trip.EndDate, inviter, invitation.Role.ToString(),
            invitation.Email, state, invitation.NormalizedEmail == me.NormalizedEmail, trip.Members.Any(m => m.UserId == userId));
    }

    public async Task<InvitationAcceptedDto> AcceptInvitationAsync(Guid userId, string token, CancellationToken ct)
    {
        var (invitation, trip, me) = await FindByTokenAsync(userId, token, ct);
        EnsureAddressedTo(invitation, me);
        return await AcceptAsync(invitation, trip, me, ct);
    }

    public async Task DeclineInvitationAsync(Guid userId, string token, CancellationToken ct)
    {
        var (invitation, trip, me) = await FindByTokenAsync(userId, token, ct);
        EnsureAddressedTo(invitation, me);
        await DeclineAsync(invitation, trip, me, ct);
    }

    // ---- invitee side, from inside the app (no emailed link needed) ----

    public async Task<IReadOnlyList<MyInvitationDto>> ListMyInvitationsAsync(Guid userId, CancellationToken ct)
    {
        var me = await _context.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        var now = _clock.UtcNow;
        var rows = await _context.TripInvitations.AsNoTracking()
            .Where(i => i.NormalizedEmail == me.NormalizedEmail && i.Status == InvitationStatus.Pending && i.ExpiresAtUtc > now).ToListAsync(ct);
        var tripIds = rows.Select(i => i.TripId).ToList();
        var trips = await _context.Trips.AsNoTracking().Where(t => tripIds.Contains(t.Id)).ToListAsync(ct);
        var list = new List<MyInvitationDto>();
        foreach (var i in rows.OrderByDescending(i => i.CreatedAt))
        {
            var t = trips.FirstOrDefault(x => x.Id == i.TripId);
            if (t is null) continue; // the trip was deleted
            list.Add(new MyInvitationDto(i.Id, t.Name, t.Destination, t.StartDate, t.EndDate, await NameAsync(i.InvitedById, ct), i.Role.ToString(), i.ExpiresAtUtc));
        }
        return list;
    }

    public async Task<InvitationAcceptedDto> AcceptMyInvitationAsync(Guid userId, Guid invitationId, CancellationToken ct)
    {
        var (invitation, trip, me) = await FindMineAsync(userId, invitationId, ct);
        return await AcceptAsync(invitation, trip, me, ct);
    }

    public async Task DeclineMyInvitationAsync(Guid userId, Guid invitationId, CancellationToken ct)
    {
        var (invitation, trip, me) = await FindMineAsync(userId, invitationId, ct);
        await DeclineAsync(invitation, trip, me, ct);
    }

    private async Task<InvitationAcceptedDto> AcceptAsync(TripInvitation invitation, Trip trip, User me, CancellationToken ct)
    {
        if (trip.Members.Any(m => m.UserId == me.Id))
        {
            // Already in (for example added another way): just close the invitation.
            invitation.Accept(me.Id, _clock.UtcNow);
            await _context.SaveChangesAsync(ct);
            return new InvitationAcceptedDto(trip.Id, trip.Name);
        }
        invitation.Accept(me.Id, _clock.UtcNow);
        _context.TripMembers.Add(trip.AddMember(me.Id, invitation.Role));
        _context.TripActivities.Add(TripActivity.Create(trip.Id, me.Id, "member_joined", $"{me.FullName} joined the trip"));
        await _notifier.NotifyAsync(me.Id, Managers(trip), "member_joined", $"{{actor}} joined \"{trip.Name}\"", trip.Id, ct);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Invitation {InvitationId} accepted by {UserId}", invitation.Id, me.Id);
        return new InvitationAcceptedDto(trip.Id, trip.Name);
    }

    private async Task DeclineAsync(TripInvitation invitation, Trip trip, User me, CancellationToken ct)
    {
        invitation.Decline(_clock.UtcNow);
        _context.TripActivities.Add(TripActivity.Create(trip.Id, me.Id, "invitation_declined", $"{me.FullName} declined the invitation"));
        await _notifier.NotifyAsync(me.Id, [invitation.InvitedById], "invitation_declined", $"{{actor}} declined your invitation to \"{trip.Name}\"", trip.Id, ct);
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>Someone else's invitation is a 404, the same as an unknown one.</summary>
    private async Task<(TripInvitation Invitation, Trip Trip, User Me)> FindMineAsync(Guid userId, Guid invitationId, CancellationToken ct)
    {
        var me = await _context.Users.FirstAsync(u => u.Id == userId, ct);
        var invitation = await _context.TripInvitations.FirstOrDefaultAsync(i => i.Id == invitationId && i.NormalizedEmail == me.NormalizedEmail, ct)
            ?? throw new NotFoundException("Invitation", invitationId);
        var trip = await _context.Trips.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == invitation.TripId, ct)
            ?? throw new NotFoundException("Invitation", invitationId);
        return (invitation, trip, me);
    }

    private static IEnumerable<Guid> Managers(Trip trip) => trip.Members.Where(m => m.Role == TripRole.TripManager).Select(m => m.UserId);

    // ---- helpers ----

    /// <summary>Non-members get 404 so a trip's existence is not revealed; non-managers get 403 for changes.</summary>
    private async Task<(Trip Trip, TripRole Role)> LoadAsync(Guid userId, Guid tripId, bool manager, CancellationToken ct)
    {
        var trip = await _context.Trips.Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == tripId && t.Members.Any(m => m.UserId == userId), ct)
            ?? throw new NotFoundException("Trip", tripId);
        var role = trip.Members.First(m => m.UserId == userId).Role;
        if (manager && role != TripRole.TripManager) throw new ForbiddenException("Only a trip manager can change who is on this trip.");
        return (trip, role);
    }

    private async Task<TripInvitation> FindPendingAsync(Guid tripId, Guid invitationId, CancellationToken ct)
        => await _context.TripInvitations.FirstOrDefaultAsync(i => i.Id == invitationId && i.TripId == tripId && i.Status == InvitationStatus.Pending, ct)
           ?? throw new NotFoundException("Invitation", invitationId);

    private Task<int> PendingCountAsync(Guid tripId, DateTime now, CancellationToken ct)
        => _context.TripInvitations.CountAsync(i => i.TripId == tripId && i.Status == InvitationStatus.Pending && i.ExpiresAtUtc > now, ct);

    private async Task<(TripInvitation Invitation, Trip Trip, User Me)> FindByTokenAsync(Guid userId, string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) throw new NotFoundException("Invitation", "token");
        var hash = _tokens.Hash(token.Trim());
        var invitation = await _context.TripInvitations.FirstOrDefaultAsync(i => i.TokenHash == hash, ct)
            ?? throw new NotFoundException("Invitation", "token");
        var trip = await _context.Trips.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == invitation.TripId, ct)
            ?? throw new NotFoundException("Invitation", "token"); // the trip was deleted
        var me = await _context.Users.FirstAsync(u => u.Id == userId, ct);
        return (invitation, trip, me);
    }

    private static void EnsureAddressedTo(TripInvitation invitation, User me)
    {
        if (invitation.NormalizedEmail != me.NormalizedEmail)
            throw new ForbiddenException("This invitation was sent to a different email address. Sign in with that account to accept it.");
    }

    private async Task SendInviteEmailAsync(Trip trip, TripInvitation invitation, string rawToken, string acceptUrlBase, Guid inviterId, CancellationToken ct)
    {
        var inviter = await NameAsync(inviterId, ct);
        var link = $"{acceptUrlBase.TrimEnd('/')}?token={WebUtility.UrlEncode(rawToken)}";
        await _email.SendAsync(invitation.Email, $"{inviter} invited you to {trip.Name}",
            $"<p>{WebUtility.HtmlEncode(inviter)} invited you to join <strong>{WebUtility.HtmlEncode(trip.Name)}</strong> ({WebUtility.HtmlEncode(trip.Destination)}) on TripMate AI.</p>" +
            $"<p><a href=\"{link}\">View the invitation</a>. It expires in {(int)TripInvitation.Lifetime.TotalDays} days. Sign in (or create an account) with this email address to accept.</p>", ct);
    }

    private async Task<string> NameAsync(Guid id, CancellationToken ct)
    {
        var n = await _context.Users.AsNoTracking().Where(u => u.Id == id).Select(u => new { u.FirstName, u.LastName }).FirstOrDefaultAsync(ct);
        return n is null ? "Former member" : $"{n.FirstName} {n.LastName}".Trim();
    }

    private async Task<TripMembersDto> ToDtoAsync(Trip trip, Guid userId, CancellationToken ct)
    {
        var role = trip.Members.First(m => m.UserId == userId).Role; // re-read: a manager may just have demoted themselves
        var now = _clock.UtcNow;
        var invitations = role == TripRole.TripManager
            ? await _context.TripInvitations.AsNoTracking().Where(i => i.TripId == trip.Id && i.Status == InvitationStatus.Pending)
                .OrderByDescending(i => i.CreatedAt).ToListAsync(ct)
            : [];
        var ids = trip.Members.Select(m => m.UserId).Concat(invitations.Select(i => i.InvitedById)).Distinct().ToList();
        var names = await _context.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => new { u.Id, u.FirstName, u.LastName }).ToListAsync(ct);
        string NameOf(Guid g) => names.Where(n => n.Id == g).Select(n => $"{n.FirstName} {n.LastName}".Trim()).FirstOrDefault() ?? "Former member";

        var members = trip.Members.OrderByDescending(m => m.Role == TripRole.TripManager).ThenBy(m => m.JoinedAtUtc)
            .Select(m => new TripMemberDto(m.UserId, NameOf(m.UserId), m.Role.ToString(), m.JoinedAtUtc, m.UserId == userId)).ToList();
        var inv = invitations.Select(i => new TripInvitationDto(i.Id, i.Email, i.Role.ToString(), NameOf(i.InvitedById), i.CreatedAt, i.ExpiresAtUtc, i.ExpiresAtUtc <= now)).ToList();
        return new TripMembersDto(members, inv, role == TripRole.TripManager && trip.CanChangeMembers, Trip.MaxMembers);
    }
}
