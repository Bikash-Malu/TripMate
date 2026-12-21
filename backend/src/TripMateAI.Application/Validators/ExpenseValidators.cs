using FluentValidation;
using TripMateAI.Application.DTOs;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Application.Validators;

public sealed class ExpenseRequestValidator : AbstractValidator<ExpenseRequest>
{
    public ExpenseRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(Expense.MaxAmount);
        RuleFor(x => x.PaidOn).NotEmpty();
        RuleFor(x => x.PaidById).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.SplitMode).IsInEnum();
        RuleFor(x => x.Participants).NotNull().Must(p => p is { Count: > 0 and <= 50 }).WithMessage("Choose who the expense is split between.");
        RuleFor(x => x.Participants).Must(p => p is null || p.Select(i => i.UserId).Distinct().Count() == p.Count)
            .WithMessage("Each person can appear only once in the split.");
        RuleFor(x => x.Participants).Must(p => p is null || p.All(i => i.Amount is >= 0))
            .When(x => x.SplitMode == SplitMode.Exact).WithMessage("Enter an amount for everyone in the split.");
    }
}

public sealed class RecordSettlementRequestValidator : AbstractValidator<RecordSettlementRequest>
{
    public RecordSettlementRequestValidator()
    {
        RuleFor(x => x.FromUserId).NotEmpty();
        RuleFor(x => x.ToUserId).NotEmpty().NotEqual(x => x.FromUserId).WithMessage("Choose two different people.");
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(Expense.MaxAmount);
        RuleFor(x => x.PaidOn).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(300);
    }
}
