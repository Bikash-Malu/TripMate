using TripMateAI.Domain.Common;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

/// <summary>Details of a stop that the caller (user or AI pipeline) supplies; validated on entry to the aggregate.</summary>
public sealed record ItemDetails(
    ItineraryItemType Type, string Name, string? Description, TimeOnly? StartTime,
    int? DurationMinutes, decimal EstimatedCost, string? Address);

public sealed record DayLayout(Guid DayId, IReadOnlyList<Guid> ItemIds);

/// <summary>The day-by-day plan of a trip (one per trip).</summary>
public class Itinerary : AuditableEntity
{
    private Itinerary() { }

    public Guid TripId { get; private set; }
    public string Summary { get; private set; } = default!;
    public string Source { get; private set; } = default!;
    /// <summary>The planner inputs, kept so the itinerary can be regenerated.</summary>
    public string PreferencesJson { get; private set; } = "{}";
    public int Version { get; private set; } = 1;
    public DateTime GeneratedAtUtc { get; private set; }
    public ICollection<ItineraryDay> Days { get; private set; } = new List<ItineraryDay>();

    public static Itinerary Create(Guid tripId, string summary, string source, string preferencesJson, DateTime nowUtc)
        => new()
        {
            TripId = tripId, Summary = Clean(summary, 2000), Source = source, PreferencesJson = preferencesJson,
            GeneratedAtUtc = nowUtc,
        };

    public ItineraryDay AddDay(int dayNumber, DateOnly date, string title, string? notes)
    {
        var day = new ItineraryDay(Id, dayNumber, date, title, notes);
        Days.Add(day);
        return day;
    }

    /// <summary>Discards all days (soft-deleted by the persistence layer) and starts a new version.</summary>
    public void BeginRegeneration(string summary, string source, string preferencesJson, DateTime nowUtc)
    {
        foreach (var day in Days.ToList()) Days.Remove(day);
        Summary = Clean(summary, 2000);
        Source = source;
        PreferencesJson = preferencesJson;
        GeneratedAtUtc = nowUtc;
        Version++;
    }

    /// <summary>Re-dates the days to follow a changed trip start: day N falls N-1 days after the start.</summary>
    public void Redate(DateOnly tripStart)
    {
        foreach (var day in Days) day.SetDate(tripStart.AddDays(day.DayNumber - 1));
    }

    public ItineraryDay FindDay(Guid dayId)
        => Days.FirstOrDefault(d => d.Id == dayId) ?? throw new NotFoundException("Itinerary day", dayId);

    public ItineraryItem FindItem(Guid itemId)
        => Days.SelectMany(d => d.Items).FirstOrDefault(i => i.Id == itemId) ?? throw new NotFoundException("Itinerary item", itemId);

    public void RemoveItem(Guid itemId)
    {
        var item = FindItem(itemId);
        var day = Days.First(d => d.Id == item.ItineraryDayId);
        day.Items.Remove(item);
        day.Renumber();
    }

    /// <summary>
    /// Applies a complete arrangement: every day and every existing item must appear exactly once.
    /// Items may move between days. Nothing is changed unless the whole layout is valid.
    /// </summary>
    public void ApplyLayout(IReadOnlyList<DayLayout> layout)
    {
        var days = Days.ToDictionary(d => d.Id);
        var items = Days.SelectMany(d => d.Items).ToDictionary(i => i.Id);

        if (layout.Count != days.Count || layout.Select(l => l.DayId).Distinct().Count() != layout.Count || layout.Any(l => !days.ContainsKey(l.DayId)))
            throw new DomainException("The layout must list every day of the itinerary exactly once.");
        var ids = layout.SelectMany(l => l.ItemIds).ToList();
        if (ids.Count != items.Count || ids.Distinct().Count() != ids.Count || ids.Any(id => !items.ContainsKey(id)))
            throw new DomainException("The layout must contain every itinerary item exactly once.");

        foreach (var dayLayout in layout)
        {
            var target = days[dayLayout.DayId];
            for (var i = 0; i < dayLayout.ItemIds.Count; i++)
            {
                var item = items[dayLayout.ItemIds[i]];
                if (item.ItineraryDayId != target.Id)
                {
                    days[item.ItineraryDayId].Items.Remove(item);
                    target.Items.Add(item);
                    item.MoveTo(target.Id);
                }
                item.SetOrder(i);
            }
        }
    }

    internal static string Clean(string? value, int max)
    {
        var v = (value ?? string.Empty).Trim();
        return v.Length <= max ? v : v[..max];
    }
}

public class ItineraryDay : AuditableEntity
{
    private ItineraryDay() { }

    internal ItineraryDay(Guid itineraryId, int dayNumber, DateOnly date, string title, string? notes)
    {
        if (dayNumber < 1) throw new DomainException("Day number must be positive.");
        ItineraryId = itineraryId;
        DayNumber = dayNumber;
        Date = date;
        Title = Itinerary.Clean(title, 200);
        Notes = string.IsNullOrWhiteSpace(notes) ? null : Itinerary.Clean(notes, 1000);
    }

    public Guid ItineraryId { get; private set; }
    public int DayNumber { get; private set; }
    public DateOnly Date { get; private set; }
    public string Title { get; private set; } = default!;
    public string? Notes { get; private set; }
    public ICollection<ItineraryItem> Items { get; private set; } = new List<ItineraryItem>();

    public ItineraryItem AddItem(ItemDetails details)
    {
        var item = new ItineraryItem(Id, Items.Count == 0 ? 0 : Items.Max(i => i.OrderIndex) + 1, details);
        Items.Add(item);
        return item;
    }

    internal void SetDate(DateOnly date) => Date = date;

    internal void Renumber()
    {
        var i = 0;
        foreach (var item in Items.OrderBy(x => x.OrderIndex)) item.SetOrder(i++);
    }
}

public class ItineraryItem : AuditableEntity
{
    public const int MaxDurationMinutes = 24 * 60;
    public const decimal MaxCost = 10_000_000m;

    private ItineraryItem() { }

    internal ItineraryItem(Guid dayId, int orderIndex, ItemDetails details)
    {
        ItineraryDayId = dayId;
        OrderIndex = orderIndex;
        Apply(details);
    }

    public Guid ItineraryDayId { get; private set; }
    public int OrderIndex { get; private set; }
    public ItineraryItemType Type { get; private set; }
    public string Name { get; private set; } = default!;
    public string? Description { get; private set; }
    public TimeOnly? StartTime { get; private set; }
    public int? DurationMinutes { get; private set; }
    public decimal EstimatedCost { get; private set; }
    public string? Address { get; private set; }

    public void Update(ItemDetails details)
    {
        // A blank address means "not provided": it must not wipe the existing one.
        var newAddress = string.IsNullOrWhiteSpace(details.Address) ? null : details.Address.Trim();
        Apply(newAddress is null && Address is not null ? details with { Address = Address } : details);
    }

    internal void SetOrder(int index) => OrderIndex = index;
    internal void MoveTo(Guid dayId) => ItineraryDayId = dayId;

    private void Apply(ItemDetails d)
    {
        if (string.IsNullOrWhiteSpace(d.Name)) throw new DomainException("Item name is required.");
        if (d.Name.Trim().Length > 200) throw new DomainException("Item name is too long (max 200 characters).");
        if (d.EstimatedCost < 0 || d.EstimatedCost > MaxCost) throw new DomainException("Estimated cost is out of range.");
        if (d.DurationMinutes is < 1 or > MaxDurationMinutes) throw new DomainException("Duration must be between 1 minute and 24 hours.");
        Type = d.Type;
        Name = d.Name.Trim();
        Description = string.IsNullOrWhiteSpace(d.Description) ? null : Itinerary.Clean(d.Description, 1000);
        StartTime = d.StartTime;
        DurationMinutes = d.DurationMinutes;
        EstimatedCost = Math.Round(d.EstimatedCost, 2, MidpointRounding.AwayFromZero);
        Address = string.IsNullOrWhiteSpace(d.Address) ? null : Itinerary.Clean(d.Address, 300);
    }
}
