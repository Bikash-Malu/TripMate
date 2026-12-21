using FluentAssertions;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Domain.Tests;

public class UserTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static User NewUser() => new("  Ann@Example.com ", "hash", " Ann ", "Lee");

    [Fact]
    public void Creation_normalizes_email_and_creates_profile()
    {
        var u = NewUser();
        u.Email.Should().Be("Ann@Example.com");
        u.NormalizedEmail.Should().Be("ANN@EXAMPLE.COM");
        u.FirstName.Should().Be("Ann");
        u.Profile.UserId.Should().Be(u.Id);
        u.Profile.PreferredCurrency.Should().Be("INR");
    }

    [Fact]
    public void Locks_out_after_max_failed_attempts()
    {
        var u = NewUser();
        for (var i = 0; i < User.MaxFailedAttempts - 1; i++) u.RegisterFailedLogin(Now);
        u.IsLockedOut(Now).Should().BeFalse();
        u.RegisterFailedLogin(Now);
        u.IsLockedOut(Now).Should().BeTrue();
        u.IsLockedOut(Now + User.LockoutDuration + TimeSpan.FromSeconds(1)).Should().BeFalse();
    }

    [Fact]
    public void Expired_lockout_restarts_the_count()
    {
        var u = NewUser();
        for (var i = 0; i < User.MaxFailedAttempts; i++) u.RegisterFailedLogin(Now);
        u.RegisterFailedLogin(Now + User.LockoutDuration + TimeSpan.FromMinutes(1));
        u.FailedLoginCount.Should().Be(1);
        u.IsLockedOut(Now + User.LockoutDuration + TimeSpan.FromMinutes(1)).Should().BeFalse();
    }

    [Fact]
    public void Successful_login_clears_failures()
    {
        var u = NewUser();
        u.RegisterFailedLogin(Now);
        u.RegisterSuccessfulLogin();
        u.FailedLoginCount.Should().Be(0);
    }

    [Fact]
    public void Reset_token_valid_until_expiry_and_only_for_matching_hash()
    {
        var u = NewUser();
        u.SetPasswordResetToken("abc", Now.AddHours(1));
        u.HasValidPasswordResetToken("abc", Now).Should().BeTrue();
        u.HasValidPasswordResetToken("abd", Now).Should().BeFalse();
        u.HasValidPasswordResetToken("abc", Now.AddHours(2)).Should().BeFalse();
    }

    [Fact]
    public void Changing_password_consumes_reset_token_and_unlocks()
    {
        var u = NewUser();
        u.SetPasswordResetToken("abc", Now.AddHours(1));
        for (var i = 0; i < User.MaxFailedAttempts; i++) u.RegisterFailedLogin(Now);
        u.ChangePassword("new");
        u.PasswordHash.Should().Be("new");
        u.HasValidPasswordResetToken("abc", Now).Should().BeFalse();
        u.IsLockedOut(Now).Should().BeFalse();
    }
}

public class RefreshTokenTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Active_until_expired_or_revoked()
    {
        var t = new RefreshToken(Guid.NewGuid(), "h", Now, Now.AddDays(1), null);
        t.IsActive(Now).Should().BeTrue();
        t.IsActive(Now.AddDays(2)).Should().BeFalse();
        t.Revoke(Now, "next");
        t.IsActive(Now).Should().BeFalse();
        t.ReplacedByTokenHash.Should().Be("next");
    }

    [Fact]
    public void Revoking_twice_keeps_first_revocation()
    {
        var t = new RefreshToken(Guid.NewGuid(), "h", Now, Now.AddDays(1), null);
        t.Revoke(Now);
        t.Revoke(Now.AddHours(1), "x");
        t.RevokedAtUtc.Should().Be(Now);
        t.ReplacedByTokenHash.Should().BeNull();
    }
}
