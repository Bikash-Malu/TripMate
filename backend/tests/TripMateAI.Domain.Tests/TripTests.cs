using FluentAssertions;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Tests;

public class TripTests
{
    private static readonly DateOnly D = new(2026, 6, 10);
    private static Trip NewTrip(DateOnly? s = null, DateOnly? e = null, decimal budget = 50000m)
        => Trip.Create(Guid.NewGuid(), " Goa ", " Goa, India ", s ?? D, e ?? D.AddDays(5), GroupType.Friends, budget, "inr");

    [Fact]
    public void Creator_becomes_trip_manager()
    {
        var creator = Guid.NewGuid();
        var t = Trip.Create(creator, "T", "X", D, D, GroupType.Solo, 0, "INR");
        t.Members.Should().ContainSingle(m => m.UserId == creator && m.Role == TripRole.TripManager);
    }

    [Fact]
    public void Normalizes_fields()
    {
        var t = NewTrip();
        t.Name.Should().Be("Goa");
        t.Currency.Should().Be("INR");
    }

    [Fact] public void Rejects_start_after_end() => FluentActions.Invoking(() => NewTrip(D.AddDays(3), D)).Should().Throw<DomainException>();
    [Fact] public void Rejects_negative_budget() => FluentActions.Invoking(() => NewTrip(budget: -1)).Should().Throw<DomainException>();

    [Theory]
    [InlineData(-10, TripStatus.Upcoming)]   // today is 10 days before start
    [InlineData(0, TripStatus.Ongoing)]
    [InlineData(5, TripStatus.Ongoing)]       // last day inclusive
    [InlineData(6, TripStatus.Completed)]
    public void Effective_status_is_derived_from_dates(int offsetFromStart, TripStatus expected)
        => NewTrip().EffectiveStatus(D.AddDays(offsetFromStart)).Should().Be(expected);
}
