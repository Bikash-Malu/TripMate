using FluentAssertions;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Tests;

public class ItineraryTests
{
    private static readonly DateTime Now = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static ItemDetails Item(string name, ItineraryItemType type = ItineraryItemType.Attraction, decimal cost = 100)
        => new(type, name, null, null, 60, cost, null);

    private static Itinerary Build(out ItineraryDay d1, out ItineraryDay d2)
    {
        var it = Itinerary.Create(Guid.NewGuid(), "Summary", "gemini", "{}", Now);
        d1 = it.AddDay(1, new DateOnly(2027, 2, 1), "Day 1", null);
        d2 = it.AddDay(2, new DateOnly(2027, 2, 2), "Day 2", null);
        d1.AddItem(Item("A")); d1.AddItem(Item("B")); d2.AddItem(Item("C"));
        return it;
    }

    [Fact]
    public void Items_are_appended_in_order()
    {
        Build(out var d1, out _);
        d1.Items.OrderBy(i => i.OrderIndex).Select(i => i.Name).Should().Equal("A", "B");
        d1.Items.Select(i => i.OrderIndex).Should().Equal(0, 1);
    }

    [Theory]
    [InlineData("", 10, 60)]
    [InlineData("X", -1, 60)]
    [InlineData("X", 10, 0)]
    [InlineData("X", 10, 2000)]
    public void Invalid_items_are_rejected(string name, decimal cost, int minutes)
    {
        var it = Itinerary.Create(Guid.NewGuid(), "s", "gemini", "{}", Now);
        var day = it.AddDay(1, new DateOnly(2027, 2, 1), "D", null);
        var act = () => day.AddItem(new ItemDetails(ItineraryItemType.Attraction, name, null, null, minutes, cost, null));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Money_is_rounded_to_two_decimals()
    {
        Build(out var d1, out _);
        d1.AddItem(Item("Rounded", cost: 10.005m)).EstimatedCost.Should().Be(10.01m);
    }

    [Fact]
    public void Removing_an_item_renumbers_the_day()
    {
        var it = Build(out var d1, out _);
        it.RemoveItem(d1.Items.First(i => i.Name == "A").Id);
        d1.Items.Single().OrderIndex.Should().Be(0);
    }

    [Fact]
    public void Layout_can_reorder_and_move_between_days()
    {
        var it = Build(out var d1, out var d2);
        var (a, b, c) = (it.Days.SelectMany(d => d.Items).Single(i => i.Name == "A").Id,
            it.Days.SelectMany(d => d.Items).Single(i => i.Name == "B").Id,
            it.Days.SelectMany(d => d.Items).Single(i => i.Name == "C").Id);

        it.ApplyLayout([new DayLayout(d1.Id, [c]), new DayLayout(d2.Id, [b, a])]);

        d1.Items.Select(i => i.Name).Should().Equal("C");
        d2.Items.OrderBy(i => i.OrderIndex).Select(i => i.Name).Should().Equal("B", "A");
        it.FindItem(a).ItineraryDayId.Should().Be(d2.Id);
    }

    [Fact]
    public void Invalid_layouts_change_nothing()
    {
        var it = Build(out var d1, out var d2);
        var all = it.Days.SelectMany(d => d.Items).Select(i => i.Id).ToList();

        // missing item
        new Action(() => it.ApplyLayout([new DayLayout(d1.Id, all.Take(2).ToList()), new DayLayout(d2.Id, [])])).Should().Throw<DomainException>();
        // duplicate item
        new Action(() => it.ApplyLayout([new DayLayout(d1.Id, all), new DayLayout(d2.Id, [all[0]])])).Should().Throw<DomainException>();
        // unknown day
        new Action(() => it.ApplyLayout([new DayLayout(d1.Id, all), new DayLayout(Guid.NewGuid(), [])])).Should().Throw<DomainException>();
        // missing day
        new Action(() => it.ApplyLayout([new DayLayout(d1.Id, all)])).Should().Throw<DomainException>();

        d1.Items.Select(i => i.Name).Should().BeEquivalentTo("A", "B");
        d2.Items.Select(i => i.Name).Should().BeEquivalentTo("C");
    }

    [Fact]
    public void Regeneration_clears_days_and_bumps_version()
    {
        var it = Build(out _, out _);
        it.BeginRegeneration("New summary", "gemini", "{}", Now.AddDays(1));
        it.Days.Should().BeEmpty();
        it.Version.Should().Be(2);
        it.Summary.Should().Be("New summary");
    }

    [Fact]
    public void Updating_an_item_changes_its_details_but_a_blank_address_keeps_the_existing_one()
    {
        Build(out var d1, out _);
        var item = d1.Items.First();
        item.Update(Item("Hawa Mahal", cost: 999) with { Address = "Gangori Bazaar, Jaipur" });
        (item.Name, item.EstimatedCost, item.Address).Should().Be(("Hawa Mahal", 999m, "Gangori Bazaar, Jaipur"));

        item.Update(Item("Hawa Mahal", cost: 500) with { Address = "  " });
        item.EstimatedCost.Should().Be(500m);
        item.Address.Should().Be("Gangori Bazaar, Jaipur");
    }
}
