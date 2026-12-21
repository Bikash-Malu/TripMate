using TripMateAI.Domain.Common;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

/// <summary>What one member has agreed to put towards a trip, and the payments recorded against it.</summary>
public class Contribution : AuditableEntity
{
    public const decimal MaxAmount = 100_000_000m;

    private Contribution() { }

    public static Contribution Create(Guid tripId, Guid userId, decimal target)
    {
        var c = new Contribution { TripId = tripId, UserId = userId };
        c.SetTarget(target);
        return c;
    }

    public Guid TripId { get; private set; }
    public Guid UserId { get; private set; }
    public decimal Target { get; private set; }
    public ICollection<Payment> Payments { get; private set; } = new List<Payment>();

    public decimal Paid => Payments.Sum(p => p.Amount);
    public decimal Outstanding => Math.Max(0, Target - Paid);

    /// <summary>Derived, so it can never disagree with the payments. A target of zero needs nothing, so counts as paid.</summary>
    public PaymentStatus Status => Paid >= Target ? PaymentStatus.Paid : Paid > 0 ? PaymentStatus.PartiallyPaid : PaymentStatus.Pending;

    public void SetTarget(decimal target)
    {
        if (target < 0 || target > MaxAmount) throw new DomainException("A contribution must be between 0 and 100,000,000.");
        var rounded = Math.Round(target, 2, MidpointRounding.AwayFromZero);
        if (rounded < Paid) throw new DomainException($"{Paid:0.##} has already been paid, so the contribution cannot be lowered below that.");
        Target = rounded;
    }

    public Payment AddPayment(decimal amount, DateOnly paidOn, string? note, Guid recordedById)
    {
        if (amount <= 0 || amount > MaxAmount) throw new DomainException("A payment must be above zero.");
        var rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded > Outstanding) throw new DomainException($"Only {Outstanding:0.##} is still outstanding, so a larger payment cannot be recorded.");
        var p = Payment.Create(Id, rounded, paidOn, note, recordedById);
        Payments.Add(p);
        return p;
    }

    public Payment RemovePayment(Guid paymentId)
    {
        var p = Payments.FirstOrDefault(x => x.Id == paymentId) ?? throw new NotFoundException("Payment", paymentId);
        Payments.Remove(p);
        return p;
    }
}

/// <summary>A sum of money a member has paid towards their contribution. Voiding one soft-deletes it.</summary>
public class Payment : AuditableEntity
{
    private Payment() { }

    internal static Payment Create(Guid contributionId, decimal amount, DateOnly paidOn, string? note, Guid recordedById)
    {
        var n = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        return new Payment { ContributionId = contributionId, Amount = amount, PaidOn = paidOn, Note = n, RecordedById = recordedById };
    }

    public Guid ContributionId { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly PaidOn { get; private set; }
    public string? Note { get; private set; }
    public Guid RecordedById { get; private set; }
}
