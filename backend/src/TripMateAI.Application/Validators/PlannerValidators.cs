using FluentValidation;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Application.Validators;

/// <summary>Single source of truth for the planner's selectable values (also served to the UI).</summary>
public static class PlannerCatalog
{
    public const int MaxDays = 14;
    public const int MaxTravelers = 20;
    public const int MaxItemsPerDay = 10;
    public static readonly IReadOnlyList<string> Interests =
    [
        "Culture", "History", "Nature", "Adventure", "Food", "Shopping", "Nightlife",
        "Relaxation", "Beaches", "Wildlife", "Photography", "Spiritual", "Architecture", "Art",
    ];
}

public sealed class GenerateItineraryRequestValidator : AbstractValidator<GenerateItineraryRequest>
{
    public GenerateItineraryRequestValidator(IDateTimeProvider clock)
    {
        RuleFor(x => x.Destination).NotEmpty().MaximumLength(200);
        RuleFor(x => x.StartDate).Must(d => d >= DateOnly.FromDateTime(clock.UtcNow.AddDays(-1)))
            .WithMessage("Start date cannot be in the past.");
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).WithMessage("End date cannot be before the start date.");
        RuleFor(x => x).Must(x => x.EndDate.DayNumber - x.StartDate.DayNumber + 1 <= PlannerCatalog.MaxDays)
            .WithName("EndDate").WithMessage($"Trips can be at most {PlannerCatalog.MaxDays} days for AI planning.");
        RuleFor(x => x.Budget).GreaterThan(0).LessThanOrEqualTo(100_000_000m);
        RuleFor(x => x.Currency).NotEmpty().Length(3).Matches("^[A-Za-z]{3}$").WithMessage("Currency must be a 3-letter code.");
        RuleFor(x => x.GroupType).IsInEnum();
        RuleFor(x => x.Travelers).InclusiveBetween(1, PlannerCatalog.MaxTravelers);
        RuleFor(x => x.Interests).NotNull().Must(i => i is { Count: >= 1 and <= 8 }).WithMessage("Choose between 1 and 8 interests.");
        RuleForEach(x => x.Interests).Must(i => PlannerCatalog.Interests.Contains(i, StringComparer.OrdinalIgnoreCase))
            .WithMessage("'{PropertyValue}' is not a supported interest.");
        RuleFor(x => x.Pace).IsInEnum();
        RuleFor(x => x.Accommodation).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public sealed class ItineraryItemRequestValidator : AbstractValidator<ItineraryItemRequest>
{
    public ItineraryItemRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Address).MaximumLength(300);
        RuleFor(x => x.EstimatedCost).InclusiveBetween(0, TripMateAI.Domain.Entities.ItineraryItem.MaxCost);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(1, TripMateAI.Domain.Entities.ItineraryItem.MaxDurationMinutes)
            .When(x => x.DurationMinutes.HasValue);
        RuleFor(x => x.StartTime).Must(t => TimeOnly.TryParseExact(t, "HH:mm", out _))
            .When(x => !string.IsNullOrEmpty(x.StartTime)).WithMessage("Start time must be in HH:mm format.");
    }
}

public sealed class ReorderItineraryRequestValidator : AbstractValidator<ReorderItineraryRequest>
{
    public ReorderItineraryRequestValidator()
    {
        RuleFor(x => x.Days).NotNull().NotEmpty().Must(d => d.Count <= PlannerCatalog.MaxDays);
        RuleForEach(x => x.Days).ChildRules(d =>
        {
            d.RuleFor(x => x.DayId).NotEmpty();
            d.RuleFor(x => x.ItemIds).NotNull().Must(i => i.Count <= 200);
        });
    }
}
