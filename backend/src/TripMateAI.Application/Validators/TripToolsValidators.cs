using FluentValidation;
using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Validators;

public sealed class AssistantRequestValidator : AbstractValidator<AssistantRequest>
{
    public const int MaxMessage = 1000;
    public const int MaxTurns = 10;
    public const int MaxTurnText = 2000;

    public AssistantRequestValidator()
    {
        RuleFor(x => x.Message).NotEmpty().MaximumLength(MaxMessage);
        RuleFor(x => x.History).Must(h => h is null || h.Count <= MaxTurns).WithMessage($"At most {MaxTurns} earlier messages can be sent.");
        RuleForEach(x => x.History).ChildRules(t =>
        {
            t.RuleFor(y => y.Role).Must(r => r is "user" or "assistant").WithMessage("Role must be 'user' or 'assistant'.");
            t.RuleFor(y => y.Text).NotEmpty().MaximumLength(MaxTurnText);
        });
    }
}
