using FluentValidation;
using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Validators;

public sealed class AddFavoriteDestinationRequestValidator : AbstractValidator<AddFavoriteDestinationRequest>
{
    public AddFavoriteDestinationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Note).MaximumLength(300);
    }
}

public sealed class NotificationListQueryValidator : AbstractValidator<NotificationListQuery>
{
    public NotificationListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}
