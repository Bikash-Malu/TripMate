using FluentAssertions;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Validators;

namespace TripMateAI.Application.Tests;

public class AuthValidatorTests
{
    private readonly RegisterRequestValidator _register = new();

    [Theory]
    [InlineData("a@b.com", "Passw0rd!OK", "A", "B", true)]
    [InlineData("not-an-email", "Passw0rd!OK", "A", "B", false)]
    [InlineData("a@b.com", "short1A", "A", "B", false)]
    [InlineData("a@b.com", "alllowercase1", "A", "B", false)]
    [InlineData("a@b.com", "NoDigitsHere!", "A", "B", false)]
    [InlineData("a@b.com", "NoSpecial123", "A", "B", false)]
    [InlineData("a@b.com", "Sp3cial_ok", "A", "B", true)]
    [InlineData("a@b.com", "Has Space1x", "A", "B", true)]
    [InlineData("a@b.com", "Passw0rd!OK", "", "B", false)]
    public void Register_rules(string email, string pw, string first, string last, bool valid)
        => _register.Validate(new RegisterRequest(email, pw, first, last)).IsValid.Should().Be(valid);

    [Fact]
    public void Reset_requires_strong_password_and_token()
    {
        var v = new ResetPasswordRequestValidator();
        v.Validate(new ResetPasswordRequest("a@b.com", "tok", "Passw0rd!OK")).IsValid.Should().BeTrue();
        v.Validate(new ResetPasswordRequest("a@b.com", "", "weak")).Errors.Should().HaveCountGreaterThan(1);
    }

    [Theory]
    [InlineData("INR", true)]
    [InlineData("RUPEE", false)]
    [InlineData("12", false)]
    public void Profile_currency_must_be_three_letters(string cur, bool valid)
        => new UpdateProfileRequestValidator()
            .Validate(new UpdateProfileRequest("A", "B", null, null, null, cur)).IsValid.Should().Be(valid);

    [Fact]
    public void Profile_phone_rejects_letters()
        => new UpdateProfileRequestValidator()
            .Validate(new UpdateProfileRequest("A", "B", "abc", null, null, "INR")).IsValid.Should().BeFalse();
}
