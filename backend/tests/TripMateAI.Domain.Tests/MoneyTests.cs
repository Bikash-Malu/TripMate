using FluentAssertions;
using TripMateAI.Domain.Exceptions;
using TripMateAI.Domain.ValueObjects;

namespace TripMateAI.Domain.Tests;

public class MoneyTests
{
    [Fact]
    public void Rounds_to_two_places_away_from_zero()
        => new Money(1.005m, "inr").Amount.Should().Be(1.01m);

    [Fact]
    public void Normalizes_currency_to_upper_case()
        => new Money(1m, "inr").Currency.Should().Be("INR");

    [Theory]
    [InlineData("")]
    [InlineData("RUPEES")]
    public void Rejects_invalid_currency(string code)
    {
        var act = () => new Money(1m, code);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Adds_same_currency()
        => (new Money(10m, "INR") + new Money(5.5m, "INR")).Amount.Should().Be(15.5m);

    [Fact]
    public void Refuses_mixed_currency_arithmetic()
    {
        var act = () => new Money(10m, "INR") + new Money(5m, "USD");
        act.Should().Throw<DomainException>().WithMessage("Currency mismatch.");
    }
}
