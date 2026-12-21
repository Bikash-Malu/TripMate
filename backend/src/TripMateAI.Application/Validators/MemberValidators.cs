using FluentValidation;
using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Validators;

public sealed class InviteMemberRequestValidator : AbstractValidator<InviteMemberRequest>
{
    public InviteMemberRequestValidator()
    {
        RuleFor(x => x.Email).EmailRule();
        RuleFor(x => x.Role).IsInEnum();
    }
}

public sealed class ChangeMemberRoleRequestValidator : AbstractValidator<ChangeMemberRoleRequest>
{
    public ChangeMemberRoleRequestValidator() => RuleFor(x => x.Role).IsInEnum();
}
