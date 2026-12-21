using FluentAssertions;
using Moq;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Application.Services;
using TripMateAI.Application.Validators;
using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.Tests;

public class GenerateRequestValidatorTests
{
    private static readonly DateTime Today = new(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly GenerateItineraryRequestValidator _v = Create();

    private static GenerateItineraryRequestValidator Create()
    {
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(c => c.UtcNow).Returns(Today);
        return new(clock.Object);
    }

    private static GenerateItineraryRequest Valid() => new("Jaipur, India", new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 13), 50000, "inr",
        GroupType.Friends, 4, ["Culture", "food"], TripPace.Moderate, AccommodationLevel.MidRange, "No spicy food");

    [Fact] public void Valid_request_passes() => _v.Validate(Valid()).IsValid.Should().BeTrue();

    [Fact] public void Past_start_is_rejected() => _v.Validate(Valid() with { StartDate = new DateOnly(2027, 2, 1), EndDate = new DateOnly(2027, 2, 3) }).IsValid.Should().BeFalse();

    [Fact] public void End_before_start_is_rejected() => _v.Validate(Valid() with { EndDate = new DateOnly(2027, 3, 9) }).IsValid.Should().BeFalse();

    [Fact] public void Overlong_trips_are_rejected() => _v.Validate(Valid() with { EndDate = new DateOnly(2027, 3, 30) }).IsValid.Should().BeFalse();

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Non_positive_budget_is_rejected(decimal budget) => _v.Validate(Valid() with { Budget = budget }).IsValid.Should().BeFalse();

    [Theory]
    [InlineData("RS")]
    [InlineData("12A")]
    [InlineData("")]
    public void Bad_currency_is_rejected(string c) => _v.Validate(Valid() with { Currency = c }).IsValid.Should().BeFalse();

    [Fact] public void Unknown_interest_is_rejected() => _v.Validate(Valid() with { Interests = ["Culture", "Skydiving-in-lava"] }).IsValid.Should().BeFalse();

    [Fact] public void At_least_one_interest_is_required() => _v.Validate(Valid() with { Interests = [] }).IsValid.Should().BeFalse();

    [Fact] public void Travelers_are_bounded() => _v.Validate(Valid() with { Travelers = 0 }).IsValid.Should().BeFalse();

    [Fact] public void Long_notes_are_rejected() => _v.Validate(Valid() with { Notes = new string('x', 501) }).IsValid.Should().BeFalse();
}

public class ItemRequestValidatorTests
{
    private readonly ItineraryItemRequestValidator _v = new();
    private static ItineraryItemRequest Ok() => new(ItineraryItemType.Food, "Lunch", null, "13:00", 60, 500, null);

    [Fact] public void Valid_passes() => _v.Validate(Ok()).IsValid.Should().BeTrue();
    [Fact] public void Blank_name_fails() => _v.Validate(Ok() with { Name = " " }).IsValid.Should().BeFalse();
    [Fact] public void Negative_cost_fails() => _v.Validate(Ok() with { EstimatedCost = -1 }).IsValid.Should().BeFalse();
    [Theory]
    [InlineData("25:00")]
    [InlineData("9am")]
    public void Bad_time_fails(string t) => _v.Validate(Ok() with { StartTime = t }).IsValid.Should().BeFalse();
}

public class AiItineraryValidatorTests
{
    private static readonly PlannerPreferences Prefs = new("Jaipur", new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 11), 20000, "INR",
        GroupType.Couple, 2, ["Culture"], TripPace.Moderate, AccommodationLevel.MidRange, null);

    private static AiItem Item(string name = "Hawa Mahal", decimal cost = 200, string? time = "09:30")
        => new(ItineraryItemType.Attraction, name, "desc", time, 90, cost, "Hawa Mahal Rd");

    private static AiItinerary Valid() => new("Jaipur Weekend", "Two days in the pink city.",
        [new AiDay("Old city", null, [Item()]), new AiDay("Forts", "Start early", [Item("Amber Fort")])]);

    [Fact]
    public void Valid_output_passes_through()
    {
        var r = AiItineraryValidator.Sanitize(Valid(), Prefs);
        r.Days.Should().HaveCount(2);
        r.Days[0].Items[0].StartTime.Should().Be("09:30");
    }

    [Fact]
    public void Wrong_day_count_is_rejected()
    {
        var one = Valid() with { Days = [Valid().Days[0]] };
        new Action(() => AiItineraryValidator.Sanitize(one, Prefs)).Should().Throw<AiItineraryValidator.InvalidAiOutputException>();
    }

    [Fact]
    public void Day_without_usable_items_is_rejected()
    {
        var bad = Valid() with { Days = [Valid().Days[0], new AiDay("Empty", null, [Item(" ")])] };
        new Action(() => AiItineraryValidator.Sanitize(bad, Prefs)).Should().Throw<AiItineraryValidator.InvalidAiOutputException>();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1e12)]
    public void Absurd_costs_are_rejected(double cost)
    {
        var bad = Valid() with { Days = [new AiDay("a", null, [Item(cost: (decimal)cost)]), Valid().Days[1]] };
        new Action(() => AiItineraryValidator.Sanitize(bad, Prefs)).Should().Throw<AiItineraryValidator.InvalidAiOutputException>();
    }

    [Fact]
    public void Blank_summary_is_rejected() =>
        new Action(() => AiItineraryValidator.Sanitize(Valid() with { Summary = "  " }, Prefs)).Should().Throw<AiItineraryValidator.InvalidAiOutputException>();

    [Fact]
    public void Bad_times_are_dropped_and_long_text_is_trimmed()
    {
        var raw = Valid() with
        {
            Days = [new AiDay("", null, [Item(new string('N', 500), time: "morning")]), Valid().Days[1]],
        };
        var r = AiItineraryValidator.Sanitize(raw, Prefs);
        r.Days[0].Title.Should().Be("Day 1");
        r.Days[0].Items[0].StartTime.Should().BeNull();
        r.Days[0].Items[0].Name.Length.Should().Be(200);
    }

    [Fact]
    public void Items_per_day_are_capped()
    {
        var many = Enumerable.Range(0, 25).Select(i => Item($"Place {i}")).ToList();
        var r = AiItineraryValidator.Sanitize(Valid() with { Days = [new AiDay("a", null, many), Valid().Days[1]] }, Prefs);
        r.Days[0].Items.Should().HaveCount(PlannerCatalog.MaxItemsPerDay);
    }
}
