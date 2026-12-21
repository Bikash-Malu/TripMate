using FluentValidation;
using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Validators;

public static class TripCatalog
{
    public const int MaxDays = 366;
    public const int MaxPageSize = 50;
    /// <summary>Status filter values: the statuses a trip can effectively have.</summary>
    public static readonly IReadOnlyList<string> Statuses = ["Upcoming", "Ongoing", "Completed", "Cancelled", "Archived"];
    public static readonly IReadOnlyList<string> Sorts = ["start_desc", "start_asc", "name_asc", "name_desc", "created_desc", "budget_desc"];
    public static readonly IReadOnlyList<string> Actions = ["cancel", "complete", "archive", "restore"];
}

public sealed class TripRequestValidator : AbstractValidator<TripRequest>
{
    public TripRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Destination).NotEmpty().MaximumLength(200);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).WithMessage("End date cannot be before the start date.");
        RuleFor(x => x).Must(x => x.EndDate.DayNumber - x.StartDate.DayNumber + 1 <= TripCatalog.MaxDays)
            .WithName("EndDate").WithMessage($"A trip can be at most {TripCatalog.MaxDays} days long.");
        RuleFor(x => x.GroupType).IsInEnum();
        RuleFor(x => x.Budget).InclusiveBetween(0, 100_000_000m);
        RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Za-z]{3}$").WithMessage("Currency must be a 3-letter code.");
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class TripListQueryValidator : AbstractValidator<TripListQuery>
{
    public TripListQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Status).Must(s => TripCatalog.Statuses.Contains(s!, StringComparer.OrdinalIgnoreCase))
            .When(x => !string.IsNullOrEmpty(x.Status)).WithMessage("Unknown status filter.");
        RuleFor(x => x.Sort).Must(s => TripCatalog.Sorts.Contains(s!)).When(x => !string.IsNullOrEmpty(x.Sort)).WithMessage("Unknown sort order.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, TripCatalog.MaxPageSize);
    }
}
