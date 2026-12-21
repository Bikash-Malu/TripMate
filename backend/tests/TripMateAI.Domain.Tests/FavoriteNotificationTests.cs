using FluentAssertions;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Tests;

public class FavoriteTests
{
    [Fact]
    public void A_destination_is_trimmed_and_normalized()
    {
        var f = Favorite.Destination(Guid.NewGuid(), "  Jaipur, India ", "  pink city ");
        (f.Name, f.NormalizedName, f.Note, f.Kind).Should().Be(("Jaipur, India", "JAIPUR, INDIA", "pink city", FavoriteKind.Destination));
        Favorite.Destination(Guid.NewGuid(), "x", "   ").Note.Should().BeNull();
    }

    [Fact]
    public void A_destination_needs_a_sensible_name_and_note()
    {
        FluentActions.Invoking(() => Favorite.Destination(Guid.NewGuid(), "  ", null)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Favorite.Destination(Guid.NewGuid(), new string('a', 201), null)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Favorite.Destination(Guid.NewGuid(), "ok", new string('a', 301))).Should().Throw<DomainException>();
    }

    [Fact]
    public void A_trip_favorite_points_at_the_trip()
    {
        var trip = Guid.NewGuid();
        var f = Favorite.ForTrip(Guid.NewGuid(), trip);
        (f.TripId, f.Kind, f.NormalizedName).Should().Be((trip, FavoriteKind.Trip, null));
    }
}

public class NotificationTests
{
    [Fact]
    public void Starts_unread_and_stays_read_at_the_first_time()
    {
        var n = Notification.Create(Guid.NewGuid(), "x", "hello", null);
        n.IsRead.Should().BeFalse();
        var first = new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        n.MarkRead(first);
        n.MarkRead(first.AddDays(1));
        (n.IsRead, n.ReadAtUtc).Should().Be((true, first));
    }

    [Fact]
    public void Long_messages_are_cut_and_a_type_is_required()
    {
        Notification.Create(Guid.NewGuid(), "x", new string('a', 400), null).Message.Should().HaveLength(300);
        FluentActions.Invoking(() => Notification.Create(Guid.NewGuid(), " ", "m", null)).Should().Throw<DomainException>();
    }
}
