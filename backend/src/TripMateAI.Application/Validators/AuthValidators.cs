using FluentValidation;
using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Validators;

internal static class Rules
{
    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rb) => rb
        .NotEmpty().MinimumLength(8).MaximumLength(128)
        .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
        .Matches("[a-z]").WithMessage("Password must contain a lowercase letter.")
        .Matches("[0-9]").WithMessage("Password must contain a number.")
        .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain a special character.");

    public static IRuleBuilderOptions<T, string> EmailRule<T>(this IRuleBuilder<T, string> rb) => rb
        .NotEmpty().MaximumLength(256).EmailAddress().WithMessage("A valid email address is required.");
}

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).EmailRule();
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(x => x.Email).EmailRule();
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Email).EmailRule();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(256);
        RuleFor(x => x.NewPassword).StrongPassword();
    }
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PhoneNumber).MaximumLength(30).Matches(@"^[0-9+()\-\s]*$")
            .WithMessage("Phone number contains invalid characters.");
        RuleFor(x => x.Bio).MaximumLength(500);
        RuleFor(x => x.HomeCity).MaximumLength(100);
        RuleFor(x => x.PreferredCurrency).Length(3).Matches("^[A-Za-z]{3}$").WithMessage("Currency must be a 3-letter code.");
    }
}
