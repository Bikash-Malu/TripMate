using FluentAssertions;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Validators;
using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.Tests;

public class TripValidatorTests
{
    private readonly TripRequestValidator _req = new();
    private readonly TripListQueryValidator _q = new();
    private static TripRequest Ok() => new("Goa", "Goa, India", new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 5), GroupType.Friends, 1000, "INR", null);

    [Fact] public void Valid_request_passes() => _req.Validate(Ok()).IsValid.Should().BeTrue();
    [Fact] public void Past_dates_are_allowed_so_old_trips_can_be_logged() => _req.Validate(Ok() with { StartDate = new DateOnly(2001, 1, 1), EndDate = new DateOnly(2001, 1, 2) }).IsValid.Should().BeTrue();
    [Fact] public void Zero_budget_is_allowed() => _req.Validate(Ok() with { Budget = 0 }).IsValid.Should().BeTrue();
    [Fact] public void Blank_name_fails() => _req.Validate(Ok() with { Name = " " }).IsValid.Should().BeFalse();
    [Fact] public void End_before_start_fails() => _req.Validate(Ok() with { EndDate = new DateOnly(2026, 12, 31) }).IsValid.Should().BeFalse();
    [Fact] public void Trips_over_a_year_fail() => _req.Validate(Ok() with { EndDate = new DateOnly(2028, 6, 1) }).IsValid.Should().BeFalse();
    [Fact] public void Negative_budget_fails() => _req.Validate(Ok() with { Budget = -1 }).IsValid.Should().BeFalse();
    [Fact] public void Bad_currency_fails() => _req.Validate(Ok() with { Currency = "RUPEE" }).IsValid.Should().BeFalse();
    [Fact] public void Long_description_fails() => _req.Validate(Ok() with { Description = new string('x', 2001) }).IsValid.Should().BeFalse();

    [Fact] public void Default_query_is_valid() => _q.Validate(new TripListQuery()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("Upcoming")]
    [InlineData("archived")]
    [InlineData("Completed")]
    public void Known_statuses_pass(string s) => _q.Validate(new TripListQuery(Status: s)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("Planning")]
    [InlineData("nope")]
    public void Unknown_statuses_fail(string s) => _q.Validate(new TripListQuery(Status: s)).IsValid.Should().BeFalse();

    [Fact] public void Unknown_sort_fails() => _q.Validate(new TripListQuery(Sort: "name; DROP TABLE")).IsValid.Should().BeFalse();

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 51)]
    [InlineData(-1, 10)]
    public void Bad_paging_fails(int page, int size) => _q.Validate(new TripListQuery(Page: page, PageSize: size)).IsValid.Should().BeFalse();
}
