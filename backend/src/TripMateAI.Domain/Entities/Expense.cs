using TripMateAI.Domain.Common;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

/// <summary>A cost somebody on the trip paid for, split between the people it was for. Shares always add up to the amount.</summary>
public class Expense : AuditableEntity
{
    public const decimal MaxAmount = 100_000_000m;

    private Expense() { }

    public static Expense Create(Guid tripId, Guid recordedById, string title, ExpenseCategory category, decimal amount, DateOnly paidOn,
        Guid paidById, string? note, IReadOnlyList<(Guid UserId, decimal Amount)> shares)
    {
        var e = new Expense { TripId = tripId, RecordedById = recordedById };
        e.Apply(title, category, amount, paidOn, paidById, note, shares);
        return e;
    }

    public Guid TripId { get; private set; }
    public Guid RecordedById { get; private set; }
    public string Title { get; private set; } = default!;
    public ExpenseCategory Category { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly PaidOn { get; private set; }
    public Guid PaidById { get; private set; }
    public string? Note { get; private set; }
    public ICollection<ExpenseShare> Shares { get; private set; } = new List<ExpenseShare>();

    /// <summary>Replaces the details and the split. Old shares are returned so the caller can remove them from storage.</summary>
    public IReadOnlyList<ExpenseShare> Update(string title, ExpenseCategory category, decimal amount, DateOnly paidOn, Guid paidById, string? note,
        IReadOnlyList<(Guid UserId, decimal Amount)> shares)
    {
        var old = Shares.ToList();
        Shares.Clear();
        Apply(title, category, amount, paidOn, paidById, note, shares);
        return old;
    }

    private void Apply(string title, ExpenseCategory category, decimal amount, DateOnly paidOn, Guid paidById, string? note,
        IReadOnlyList<(Guid UserId, decimal Amount)> shares)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("A title is required.");
        if (amount <= 0 || amount > MaxAmount) throw new DomainException("The amount must be above zero and at most 100,000,000.");
        var total = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (shares.Count == 0) throw new DomainException("Choose at least one person to split the expense between.");
        if (shares.Select(s => s.UserId).Distinct().Count() != shares.Count) throw new DomainException("Each person can appear only once in the split.");
        if (shares.Any(s => s.Amount < 0)) throw new DomainException("A share cannot be negative.");
        var rounded = shares.Select(s => (s.UserId, Amount: Math.Round(s.Amount, 2, MidpointRounding.AwayFromZero))).ToList();
        if (rounded.Sum(s => s.Amount) != total) throw new DomainException($"The shares add up to {rounded.Sum(s => s.Amount):0.##}, not the expense amount of {total:0.##}.");

        Title = title.Trim();
        Category = category;
        Amount = total;
        PaidOn = paidOn;
        PaidById = paidById;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        foreach (var (userId, share) in rounded) Shares.Add(ExpenseShare.Create(Id, userId, share));
    }
}

public class ExpenseShare : AuditableEntity
{
    private ExpenseShare() { }
    internal static ExpenseShare Create(Guid expenseId, Guid userId, decimal amount) => new() { ExpenseId = expenseId, UserId = userId, Amount = amount };

    public Guid ExpenseId { get; private set; }
    public Guid UserId { get; private set; }
    public decimal Amount { get; private set; }
}

/// <summary>Money one person has paid another to settle what they owed each other. Voiding it soft-deletes it.</summary>
public class Settlement : AuditableEntity
{
    private Settlement() { }

    public static Settlement Create(Guid tripId, Guid recordedById, Guid fromUserId, Guid toUserId, decimal amount, DateOnly paidOn, string? note)
    {
        if (fromUserId == toUserId) throw new DomainException("Someone cannot settle with themselves.");
        if (amount <= 0 || amount > Expense.MaxAmount) throw new DomainException("A settlement must be above zero.");
        return new Settlement
        {
            TripId = tripId, RecordedById = recordedById, FromUserId = fromUserId, ToUserId = toUserId,
            Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero), PaidOn = paidOn,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }

    public Guid TripId { get; private set; }
    public Guid RecordedById { get; private set; }
    public Guid FromUserId { get; private set; }
    public Guid ToUserId { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly PaidOn { get; private set; }
    public string? Note { get; private set; }
}
