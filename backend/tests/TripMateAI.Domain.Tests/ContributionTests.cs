using FluentAssertions;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Tests;

public class ContributionTests
{
    private static readonly DateOnly Day = new(2099, 1, 1);
    private static Contribution New(decimal target = 1000) => Contribution.Create(Guid.NewGuid(), Guid.NewGuid(), target);

    [Fact]
    public void Status_follows_the_payments()
    {
        var c = New();
        c.Status.Should().Be(PaymentStatus.Pending);
        c.AddPayment(400, Day, null, Guid.NewGuid());
        c.Status.Should().Be(PaymentStatus.PartiallyPaid);
        c.Outstanding.Should().Be(600);
        c.AddPayment(600, Day, null, Guid.NewGuid());
        c.Status.Should().Be(PaymentStatus.Paid);
        c.Outstanding.Should().Be(0);
    }

    [Fact]
    public void A_payment_cannot_exceed_what_is_outstanding()
        => New(100).Invoking(c => c.AddPayment(100.01m, Day, null, Guid.NewGuid())).Should().Throw<DomainException>().WithMessage("*outstanding*");

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void A_payment_must_be_positive(decimal amount)
        => New().Invoking(c => c.AddPayment(amount, Day, null, Guid.NewGuid())).Should().Throw<DomainException>();

    [Fact]
    public void Amounts_round_away_from_zero_to_cents()
    {
        var c = New(100.005m);
        c.Target.Should().Be(100.01m);
        c.AddPayment(10.005m, Day, "  note ", Guid.NewGuid()).Amount.Should().Be(10.01m);
        c.Payments.Single().Note.Should().Be("note");
    }

    [Fact]
    public void The_target_cannot_drop_below_what_is_paid()
    {
        var c = New();
        c.AddPayment(300, Day, null, Guid.NewGuid());
        c.Invoking(x => x.SetTarget(299)).Should().Throw<DomainException>().WithMessage("*already been paid*");
        c.SetTarget(300);
        c.Status.Should().Be(PaymentStatus.Paid);
    }

    [Fact]
    public void Removing_a_payment_restores_the_balance()
    {
        var c = New();
        var p = c.AddPayment(1000, Day, null, Guid.NewGuid());
        c.RemovePayment(p.Id);
        c.Status.Should().Be(PaymentStatus.Pending);
        c.Invoking(x => x.RemovePayment(p.Id)).Should().Throw<NotFoundException>();
    }

    [Fact]
    public void Allocations_must_be_positive_and_are_rounded()
    {
        BudgetAllocation.Create(Guid.NewGuid(), ExpenseCategory.Food, 10.005m).Amount.Should().Be(10.01m);
        FluentActions.Invoking(() => BudgetAllocation.Create(Guid.NewGuid(), ExpenseCategory.Food, 0)).Should().Throw<DomainException>();
    }
}
