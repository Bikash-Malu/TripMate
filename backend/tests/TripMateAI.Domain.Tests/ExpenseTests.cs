using FluentAssertions;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;
using TripMateAI.Domain.Services;

namespace TripMateAI.Domain.Tests;

public class ExpenseMathTests
{
    private static readonly Guid A = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = Guid.Parse("00000000-0000-0000-0000-00000000000c");

    [Theory]
    [InlineData(100, 3)]
    [InlineData(0.05, 3)]
    [InlineData(10, 7)]
    [InlineData(1234.57, 4)]
    public void An_equal_split_always_adds_up_exactly(double amount, int people)
    {
        var ids = Enumerable.Range(0, people).Select(_ => Guid.NewGuid()).ToList();
        var shares = ExpenseMath.SplitEqually((decimal)amount, ids);
        shares.Sum(s => s.Amount).Should().Be((decimal)amount);
        (shares.Max(s => s.Amount) - shares.Min(s => s.Amount)).Should().BeLessThanOrEqualTo(0.01m);
    }

    [Fact]
    public void The_first_people_take_the_leftover_cents()
        => ExpenseMath.SplitEqually(100, [A, B, C]).Select(s => s.Amount).Should().Equal(33.34m, 33.33m, 33.33m);

    [Fact]
    public void Balances_net_what_was_paid_against_what_is_owed_and_settled()
    {
        // A paid 90 for all three (30 each); B then paid A 10.
        var net = ExpenseMath.Balances([(A, 90m)], [(A, 30m), (B, 30m), (C, 30m)], [(B, A, 10m)]);
        net[A].Should().Be(50m);   // owed 60, already got 10
        net[B].Should().Be(-20m);  // owed 30, paid 10
        net[C].Should().Be(-30m);
        net.Values.Sum().Should().Be(0);
    }

    [Fact]
    public void The_plan_settles_everyone_in_few_transfers()
    {
        var balances = new Dictionary<Guid, decimal> { [A] = 50m, [B] = -20m, [C] = -30m };
        var plan = ExpenseMath.PlanTransfers(balances);
        plan.Should().BeEquivalentTo([new Transfer(C, A, 30m), new Transfer(B, A, 20m)]);
    }

    [Fact]
    public void Applying_the_plan_leaves_everyone_square()
    {
        var rnd = new Random(7);
        var ids = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToList();
        var paid = ids.Select(i => (i, (decimal)rnd.Next(0, 50000) / 100m)).ToList();
        var shares = ExpenseMath.SplitEqually(paid.Sum(p => p.Item2), ids);
        var balances = ExpenseMath.Balances(paid, shares, []);
        var plan = ExpenseMath.PlanTransfers(balances);
        plan.Count.Should().BeLessThanOrEqualTo(ids.Count - 1);
        var after = ExpenseMath.Balances(paid, shares, plan.Select(t => (t.From, t.To, t.Amount)));
        after.Values.Should().OnlyContain(v => v == 0m);
    }

    [Fact]
    public void Nothing_is_planned_when_everyone_is_square()
        => ExpenseMath.PlanTransfers(new Dictionary<Guid, decimal> { [A] = 0, [B] = 0 }).Should().BeEmpty();
}

public class ExpenseTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly DateOnly Day = new(2099, 1, 1);
    private static Expense New(decimal amount = 100, params (Guid, decimal)[] shares)
        => Expense.Create(Guid.NewGuid(), A, " Dinner ", ExpenseCategory.Food, amount, Day, A, null, shares.Length == 0 ? [(A, 50m), (B, 50m)] : shares);

    [Fact]
    public void Trims_and_keeps_the_split()
    {
        var e = New();
        e.Title.Should().Be("Dinner");
        e.Shares.Sum(s => s.Amount).Should().Be(100);
    }

    [Fact]
    public void Shares_must_add_up_to_the_amount()
        => FluentActions.Invoking(() => New(100, (A, 40m), (B, 50m))).Should().Throw<DomainException>().WithMessage("*add up*");

    [Fact]
    public void Needs_someone_to_split_between_and_no_duplicates_or_negatives()
    {
        FluentActions.Invoking(() => Expense.Create(Guid.NewGuid(), A, "x", ExpenseCategory.Food, 10, Day, A, null, [])).Should().Throw<DomainException>();
        FluentActions.Invoking(() => New(10, (A, 5m), (A, 5m))).Should().Throw<DomainException>().WithMessage("*only once*");
        FluentActions.Invoking(() => New(10, (A, 15m), (B, -5m))).Should().Throw<DomainException>().WithMessage("*negative*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void The_amount_must_be_positive(decimal amount)
        => FluentActions.Invoking(() => New(amount, (A, amount))).Should().Throw<DomainException>();

    [Fact]
    public void Update_replaces_the_split_and_returns_the_old_shares()
    {
        var e = New();
        var old = e.Update("Lunch", ExpenseCategory.Food, 60, Day, B, "n", [(B, 60m)]);
        old.Should().HaveCount(2);
        e.Shares.Should().ContainSingle().Which.Amount.Should().Be(60);
        (e.Title, e.PaidById, e.Note).Should().Be(("Lunch", B, "n"));
    }

    [Fact]
    public void A_settlement_needs_two_different_people_and_a_positive_amount()
    {
        FluentActions.Invoking(() => Settlement.Create(Guid.NewGuid(), A, A, A, 5, Day, null)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Settlement.Create(Guid.NewGuid(), A, A, B, 0, Day, null)).Should().Throw<DomainException>();
        Settlement.Create(Guid.NewGuid(), A, A, B, 5.005m, Day, "  ").Amount.Should().Be(5.01m);
    }
}
