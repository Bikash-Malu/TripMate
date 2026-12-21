namespace TripMateAI.Application.Interfaces;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public sealed record AccessToken(string Value, DateTime ExpiresAtUtc);

public interface ITokenService
{
    AccessToken CreateAccessToken(Guid userId, string email, string fullName);
    /// <summary>Generates a cryptographically random opaque token (raw value, to be hashed before storage).</summary>
    string GenerateOpaqueToken();
    string Hash(string rawToken);
    TimeSpan RefreshTokenLifetime { get; }
    TimeSpan PasswordResetLifetime { get; }
}

public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}
