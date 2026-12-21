using FluentAssertions;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Tests;

public class TripLifecycleTests
{
    private static readonly DateOnly Today = new(2027, 6, 15);
    private static Trip TripAt(int startOffset, int length = 3)
        => Trip.Create(Guid.NewGuid(), "Trip", "Goa", Today.AddDays(startOffset), Today.AddDays(startOffset + length - 1), GroupType.Friends, 1000, "inr");

    [Fact]
    public void Update_changes_details_and_normalises_values()
    {
        var t = TripAt(10);
        t.Update("  New name ", " Kyoto ", Today.AddDays(20), Today.AddDays(25), GroupType.Couple, 12.345m, "eur", " ");
        (t.Name, t.Destination, t.Currency, t.TotalBudget, t.Description).Should().Be(("New name", "Kyoto", "EUR", 12.35m, null));
        t.DurationDays.Should().Be(6);
    }

    [Theory]
    [InlineData("", "Goa", 1, 2, 10, "INR")]
    [InlineData("T", "", 1, 2, 10, "INR")]
    [InlineData("T", "Goa", 5, 2, 10, "INR")]
    [InlineData("T", "Goa", 1, 2, -1, "INR")]
    [InlineData("T", "Goa", 1, 2, 10, "RS")]
    public void Update_validates(string name, string dest, int s, int e, decimal budget, string cur)
        => new Action(() => TripAt(10).Update(name, dest, Today.AddDays(s), Today.AddDays(e), GroupType.Solo, budget, cur, null))
            .Should().Throw<DomainException>();

    [Fact]
    public void Status_is_derived_from_dates_until_something_explicit_happens()
    {
        TripAt(10).EffectiveStatus(Today).Should().Be(TripStatus.Upcoming);
        TripAt(-1).EffectiveStatus(Today).Should().Be(TripStatus.Ongoing);
        TripAt(-10).EffectiveStatus(Today).Should().Be(TripStatus.Completed);
    }

    [Fact]
    public void Upcoming_and_ongoing_trips_can_be_cancelled_but_finished_ones_cannot()
    {
        var up = TripAt(10);
        up.CanCancel(Today).Should().BeTrue();
        up.Cancel(Today);
        up.EffectiveStatus(Today).Should().Be(TripStatus.Cancelled);
        TripAt(-1).CanCancel(Today).Should().BeTrue();
        new Action(() => TripAt(-10).Cancel(Today)).Should().Throw<DomainException>();
        new Action(() => up.Cancel(Today)).Should().Throw<DomainException>(); // already cancelled
    }

    [Fact]
    public void Only_started_trips_can_be_marked_complete()
    {
        new Action(() => TripAt(10).Complete(Today)).Should().Throw<DomainException>();
        var ongoing = TripAt(-1);
        ongoing.Complete(Today);
        ongoing.EffectiveStatus(Today).Should().Be(TripStatus.Completed);
        ongoing.CanComplete(Today).Should().BeFalse();
        TripAt(-10).CanComplete(Today).Should().BeTrue(); // ended by date but never confirmed
    }

    [Fact]
    public void Only_finished_trips_can_be_archived_and_archived_trips_cannot_be_edited()
    {
        new Action(() => TripAt(10).Archive(Today)).Should().Throw<DomainException>();
        var done = TripAt(-10);
        done.Archive(Today);
        done.EffectiveStatus(Today).Should().Be(TripStatus.Archived);
        new Action(() => done.Update("x", "y", Today, Today, GroupType.Solo, 1, "INR", null)).Should().Throw<DomainException>();
    }

    [Fact]
    public void Cancelled_trips_cannot_be_edited_but_can_be_archived()
    {
        var t = TripAt(10);
        t.Cancel(Today);
        t.CanEdit.Should().BeFalse();
        new Action(() => t.Update("x", "y", Today, Today, GroupType.Solo, 1, "INR", null)).Should().Throw<DomainException>();
        t.CanArchive(Today).Should().BeTrue();
    }

    [Fact]
    public void Restore_returns_a_trip_to_date_derived_status()
    {
        var t = TripAt(10);
        t.Cancel(Today);
        t.Restore();
        t.EffectiveStatus(Today).Should().Be(TripStatus.Upcoming);
        t.CanEdit.Should().BeTrue();
        var done = TripAt(-10);
        done.Archive(Today);
        done.Restore();
        done.EffectiveStatus(Today).Should().Be(TripStatus.Completed);
        new Action(() => TripAt(10).Restore()).Should().Throw<DomainException>();
    }

    [Fact]
    public void Itinerary_days_follow_a_new_start_date()
    {
        var it = Itinerary.Create(Guid.NewGuid(), "s", "gemini", "{}", DateTime.UtcNow);
        it.AddDay(1, new DateOnly(2027, 7, 1), "a", null);
        it.AddDay(2, new DateOnly(2027, 7, 2), "b", null);
        it.Redate(new DateOnly(2027, 8, 10));
        it.Days.OrderBy(d => d.DayNumber).Select(d => d.Date).Should().Equal(new DateOnly(2027, 8, 10), new DateOnly(2027, 8, 11));
    }
}
