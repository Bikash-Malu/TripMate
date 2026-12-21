using TripMateAI.Domain.Common;

namespace TripMateAI.Domain.Entities;

public class User : AuditableEntity
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private User() { }

    public User(string email, string passwordHash, string firstName, string lastName)
    {
        Email = email.Trim();
        NormalizedEmail = Normalize(email);
        PasswordHash = passwordHash;
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Profile = new UserProfile(Id);
    }

    public string Email { get; private set; } = default!;
    public string NormalizedEmail { get; private set; } = default!;
    public string PasswordHash { get; private set; } = default!;
    public string FirstName { get; private set; } = default!;
    public string LastName { get; private set; } = default!;
    public string? PhoneNumber { get; private set; }

    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEndUtc { get; private set; }

    /// <summary>SHA-256 hash of the outstanding password reset token (the raw token is only ever emailed).</summary>
    public string? PasswordResetTokenHash { get; private set; }
    public DateTime? PasswordResetExpiresUtc { get; private set; }

    public UserProfile Profile { get; private set; } = default!;
    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    public string FullName => $"{FirstName} {LastName}".Trim();

    public static string Normalize(string email) => email.Trim().ToUpperInvariant();

    public bool IsLockedOut(DateTime nowUtc) => LockoutEndUtc is { } end && end > nowUtc;

    public void RegisterFailedLogin(DateTime nowUtc)
    {
        // A lockout that has already expired starts a fresh count.
        if (LockoutEndUtc is { } end && end <= nowUtc) { FailedLoginCount = 0; LockoutEndUtc = null; }
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedAttempts) LockoutEndUtc = nowUtc + LockoutDuration;
    }

    public void RegisterSuccessfulLogin()
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
    }

    public void UpdateDetails(string firstName, string lastName, string? phoneNumber)
    {
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
    }

    public void SetPasswordResetToken(string tokenHash, DateTime expiresUtc)
    {
        PasswordResetTokenHash = tokenHash;
        PasswordResetExpiresUtc = expiresUtc;
    }

    public bool HasValidPasswordResetToken(string tokenHash, DateTime nowUtc) =>
        PasswordResetTokenHash is not null
        && PasswordResetExpiresUtc is { } exp && exp > nowUtc
        && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(PasswordResetTokenHash), System.Text.Encoding.UTF8.GetBytes(tokenHash));

    public void ChangePassword(string newPasswordHash)
    {
        PasswordHash = newPasswordHash;
        PasswordResetTokenHash = null;
        PasswordResetExpiresUtc = null;
        FailedLoginCount = 0;
        LockoutEndUtc = null;
    }
}
