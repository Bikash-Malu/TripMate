using FluentAssertions;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Tests;

public class MembershipTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static Trip NewTrip() => Trip.Create(Owner, "Goa", "Goa", new(2099, 3, 10), new(2099, 3, 14), GroupType.Friends, 1000, "INR");

    [Fact]
    public void Adds_a_member_once()
    {
        var trip = NewTrip();
        var id = Guid.NewGuid();
        trip.AddMember(id, TripRole.NormalUser);
        trip.Members.Should().HaveCount(2);
        trip.Invoking(t => t.AddMember(id, TripRole.NormalUser)).Should().Throw<DomainException>().WithMessage("*already a member*");
    }

    [Fact]
    public void Caps_the_number_of_members()
    {
        var trip = NewTrip();
        for (var i = trip.Members.Count; i < Trip.MaxMembers; i++) trip.AddMember(Guid.NewGuid(), TripRole.NormalUser);
        trip.Invoking(t => t.AddMember(Guid.NewGuid(), TripRole.NormalUser)).Should().Throw<DomainException>().WithMessage("*at most*");
    }

    [Fact]
    public void The_last_manager_cannot_be_demoted_or_removed()
    {
        var trip = NewTrip();
        trip.Invoking(t => t.ChangeMemberRole(Owner, TripRole.NormalUser)).Should().Throw<DomainException>().WithMessage("*at least one manager*");
        trip.Invoking(t => t.RemoveMember(Owner)).Should().Throw<DomainException>().WithMessage("*at least one manager*");
    }

    [Fact]
    public void A_manager_can_step_down_once_another_manager_exists()
    {
        var trip = NewTrip();
        var other = Guid.NewGuid();
        trip.AddMember(other, TripRole.NormalUser);
        trip.ChangeMemberRole(other, TripRole.TripManager);
        trip.ChangeMemberRole(Owner, TripRole.NormalUser);
        trip.Members.Single(m => m.UserId == Owner).Role.Should().Be(TripRole.NormalUser);
        trip.RemoveMember(Owner);
        trip.Members.Should().ContainSingle(m => m.UserId == other);
    }

    [Fact]
    public void Members_cannot_change_on_a_cancelled_trip()
    {
        var trip = NewTrip();
        trip.Cancel(new DateOnly(2099, 1, 1));
        trip.Invoking(t => t.AddMember(Guid.NewGuid(), TripRole.NormalUser)).Should().Throw<DomainException>().WithMessage("*Restore*");
    }

    [Fact]
    public void Unknown_member_is_not_found()
        => NewTrip().Invoking(t => t.RemoveMember(Guid.NewGuid())).Should().Throw<NotFoundException>();
}

public class InvitationTests
{
    private static readonly DateTime Now = new(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static TripInvitation New() => TripInvitation.Create(Guid.NewGuid(), Guid.NewGuid(), " Raj@Example.com ", TripRole.NormalUser, "hash", Now);

    [Fact]
    public void Normalizes_the_email_and_expires_after_a_week()
    {
        var i = New();
        i.NormalizedEmail.Should().Be("RAJ@EXAMPLE.COM");
        i.IsOpen(Now.AddDays(6)).Should().BeTrue();
        i.IsOpen(Now.AddDays(8)).Should().BeFalse();
    }

    [Fact]
    public void Cannot_be_accepted_after_expiry_or_twice()
    {
        var i = New();
        i.Invoking(x => x.Accept(Guid.NewGuid(), Now.AddDays(8))).Should().Throw<DomainException>().WithMessage("*expired*");
        i.Accept(Guid.NewGuid(), Now.AddDays(1));
        i.Invoking(x => x.Accept(Guid.NewGuid(), Now.AddDays(1))).Should().Throw<DomainException>();
    }

    [Fact]
    public void Refresh_replaces_the_token_and_extends_the_lifetime()
    {
        var i = New();
        i.Refresh("new-hash", Now.AddDays(6), TripRole.TripManager);
        i.TokenHash.Should().Be("new-hash");
        i.Role.Should().Be(TripRole.TripManager);
        i.IsOpen(Now.AddDays(10)).Should().BeTrue();
    }

    [Fact]
    public void A_withdrawn_invitation_cannot_be_used_or_refreshed()
    {
        var i = New();
        i.Revoke();
        i.Invoking(x => x.Accept(Guid.NewGuid(), Now)).Should().Throw<DomainException>();
        i.Invoking(x => x.Refresh("h", Now)).Should().Throw<DomainException>();
    }
}
