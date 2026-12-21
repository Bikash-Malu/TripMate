using FluentValidation;
using TripMateAI.Application.DTOs;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Application.Validators;

public sealed class SetBudgetRequestValidator : AbstractValidator<SetBudgetRequest>
{
    public SetBudgetRequestValidator()
    {
        RuleFor(x => x.Allocations).NotNull().Must(a => a is null || a.Count <= 20).WithMessage("Too many allocations.");
        RuleFor(x => x.Allocations).Must(a => a is null || a.Select(i => i.Category).Distinct().Count() == a.Count)
            .WithMessage("Each category can appear only once.");
        RuleForEach(x => x.Allocations).ChildRules(i =>
        {
            i.RuleFor(a => a.Category).IsInEnum();
            i.RuleFor(a => a.Amount).GreaterThan(0).LessThanOrEqualTo(BudgetAllocation.MaxAmount).WithMessage("Each amount must be above zero.");
        });
    }
}

public sealed class SetContributionRequestValidator : AbstractValidator<SetContributionRequest>
{
    public SetContributionRequestValidator() => RuleFor(x => x.Target).InclusiveBetween(0, Contribution.MaxAmount);
}

public sealed class RecordPaymentRequestValidator : AbstractValidator<RecordPaymentRequest>
{
    public RecordPaymentRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(Contribution.MaxAmount);
        RuleFor(x => x.PaidOn).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(300);
    }
}
