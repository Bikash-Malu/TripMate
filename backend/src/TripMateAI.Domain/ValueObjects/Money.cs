using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.ValueObjects;

/// <summary>Monetary amount. Uses decimal only; rounding is always away-from-zero to 2 places.</summary>
public readonly record struct Money
{
    public decimal Amount { get; }
    public string Currency { get; }

    public Money(decimal amount, string currency)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3)
            throw new DomainException("Currency must be a 3-letter ISO code.");
        Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        Currency = currency.ToUpperInvariant();
    }

    public static Money operator +(Money a, Money b) { Same(a, b); return new(a.Amount + b.Amount, a.Currency); }
    public static Money operator -(Money a, Money b) { Same(a, b); return new(a.Amount - b.Amount, a.Currency); }

    private static void Same(Money a, Money b)
    {
        if (a.Currency != b.Currency) throw new DomainException("Currency mismatch.");
    }
}
