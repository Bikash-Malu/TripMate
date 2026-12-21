using TripMateAI.Domain.Common;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

/// <summary>Part of a trip's budget set aside for one spending category. At most one live row per trip and category.</summary>
public class BudgetAllocation : AuditableEntity
{
    public const decimal MaxAmount = 100_000_000m;

    private BudgetAllocation() { }

    public static BudgetAllocation Create(Guid tripId, ExpenseCategory category, decimal amount)
    {
        var a = new BudgetAllocation { TripId = tripId, Category = category };
        a.SetAmount(amount);
        return a;
    }

    public Guid TripId { get; private set; }
    public ExpenseCategory Category { get; private set; }
    public decimal Amount { get; private set; }

    public void SetAmount(decimal amount)
    {
        if (amount <= 0 || amount > MaxAmount) throw new DomainException("An allocation must be above zero and at most 100,000,000.");
        Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
    }
}
