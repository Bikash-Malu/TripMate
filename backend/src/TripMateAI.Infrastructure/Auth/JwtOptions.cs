namespace TripMateAI.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "TripMateAI";
    public string Audience { get; set; } = "TripMateAI.Client";
    /// <summary>Symmetric signing key (min 32 chars). Supply via user-secrets / environment; never commit.</summary>
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
    public int PasswordResetMinutes { get; set; } = 60;
}
