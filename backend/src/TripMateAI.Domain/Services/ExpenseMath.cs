namespace TripMateAI.Domain.Services;

public sealed record Transfer(Guid From, Guid To, decimal Amount);

/// <summary>Cent-exact arithmetic for splitting a cost and settling up. Works in whole cents so nothing is ever lost to rounding.</summary>
public static class ExpenseMath
{
    private static long Cents(decimal amount) => (long)Math.Round(amount * 100, 0, MidpointRounding.AwayFromZero);

    /// <summary>Splits an amount between people; the first ones absorb leftover cents, so the shares always add up exactly.</summary>
    public static IReadOnlyList<(Guid UserId, decimal Amount)> SplitEqually(decimal amount, IReadOnlyList<Guid> people)
    {
        if (people.Count == 0) return [];
        var cents = Cents(amount);
        var each = cents / people.Count;
        var extra = (int)(cents % people.Count);
        return people.Select((p, i) => (p, (each + (i < extra ? 1 : 0)) / 100m)).ToList();
    }

    /// <summary>
    /// Net balance per person: positive means they are owed money, negative means they owe. Pass what each person paid,
    /// what each owes, and settlements already made (a settlement from A to B raises A's balance and lowers B's).
    /// </summary>
    public static Dictionary<Guid, decimal> Balances(
        IEnumerable<(Guid UserId, decimal Amount)> paid, IEnumerable<(Guid UserId, decimal Amount)> owed,
        IEnumerable<(Guid From, Guid To, decimal Amount)> settlements)
    {
        var net = new Dictionary<Guid, long>();
        void Add(Guid id, long c) => net[id] = net.GetValueOrDefault(id) + c;
        foreach (var (u, a) in paid) Add(u, Cents(a));
        foreach (var (u, a) in owed) Add(u, -Cents(a));
        foreach (var (f, t, a) in settlements) { Add(f, Cents(a)); Add(t, -Cents(a)); }
        return net.ToDictionary(kv => kv.Key, kv => kv.Value / 100m);
    }

    /// <summary>
    /// A short list of payments that settles everyone: the biggest debtor pays the biggest creditor until all are square.
    /// At most (people - 1) transfers. Deterministic for equal amounts (ties broken by id).
    /// </summary>
    public static IReadOnlyList<Transfer> PlanTransfers(IReadOnlyDictionary<Guid, decimal> balances)
    {
        var creditors = balances.Where(b => Cents(b.Value) > 0).Select(b => (Id: b.Key, C: Cents(b.Value))).OrderByDescending(x => x.C).ThenBy(x => x.Id).ToList();
        var debtors = balances.Where(b => Cents(b.Value) < 0).Select(b => (Id: b.Key, C: -Cents(b.Value))).OrderByDescending(x => x.C).ThenBy(x => x.Id).ToList();
        var result = new List<Transfer>();
        int i = 0, j = 0;
        while (i < creditors.Count && j < debtors.Count)
        {
            var pay = Math.Min(creditors[i].C, debtors[j].C);
            result.Add(new Transfer(debtors[j].Id, creditors[i].Id, pay / 100m));
            creditors[i] = (creditors[i].Id, creditors[i].C - pay);
            debtors[j] = (debtors[j].Id, debtors[j].C - pay);
            if (creditors[i].C == 0) i++;
            if (debtors[j].C == 0) j++;
        }
        return result;
    }
}
