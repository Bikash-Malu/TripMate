using System.Globalization;
using TripMateAI.Application.Interfaces;
using TripMateAI.Application.Validators;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

/// <summary>
/// Model output is untrusted input. This enforces the shape we need (right number of days, usable items,
/// sane costs), trims what is too long and rejects anything it cannot repair, so the caller can retry.
/// </summary>
public static class AiItineraryValidator
{
    public sealed class InvalidAiOutputException(string reason) : Exception(reason);

    public static AiItinerary Sanitize(AiItinerary raw, PlannerPreferences prefs)
    {
        if (raw is null) throw new InvalidAiOutputException("empty response");
        if (raw.Days is null || raw.Days.Count != prefs.DayCount)
            throw new InvalidAiOutputException($"expected {prefs.DayCount} days but got {raw.Days?.Count ?? 0}");

        var days = new List<AiDay>();
        for (var i = 0; i < raw.Days.Count; i++)
        {
            var day = raw.Days[i];
            var items = new List<AiItem>();
            foreach (var item in (day.Items ?? []).Where(x => !string.IsNullOrWhiteSpace(x?.Name)))
            {
                if (item.EstimatedCost < 0 || item.EstimatedCost > ItineraryItem.MaxCost)
                    throw new InvalidAiOutputException($"day {i + 1}: cost out of range");
                items.Add(item with
                {
                    Name = Trim(item.Name, 200)!, Description = Trim(item.Description, 1000), Address = Trim(item.Address, 300),
                    StartTime = NormalizeTime(item.StartTime),
                    DurationMinutes = item.DurationMinutes is >= 1 and <= ItineraryItem.MaxDurationMinutes ? item.DurationMinutes : null,
                });
                if (items.Count == PlannerCatalog.MaxItemsPerDay) break;
            }
            if (items.Count == 0) throw new InvalidAiOutputException($"day {i + 1} has no usable items");
            days.Add(new AiDay(Trim(day.Title, 200) is { Length: > 0 } t ? t : $"Day {i + 1}", Trim(day.Notes, 1000), items));
        }

        var summary = Trim(raw.Summary, 2000);
        if (string.IsNullOrEmpty(summary)) throw new InvalidAiOutputException("missing summary");
        return new AiItinerary(Trim(raw.TripTitle, 150), summary, days);
    }

    public static TimeOnly? ParseTime(string? s)
        => TimeOnly.TryParseExact(s, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;

    private static string? NormalizeTime(string? s) => ParseTime(s?.Trim())?.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static string? Trim(string? s, int max)
    {
        var v = s?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        return v.Length <= max ? v : v[..max];
    }
}
