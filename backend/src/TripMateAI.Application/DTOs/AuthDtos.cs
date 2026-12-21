namespace TripMateAI.Application.DTOs;

public sealed record RegisterRequest(string Email, string Password, string FirstName, string LastName);
public sealed record LoginRequest(string Email, string Password);
public sealed record ForgotPasswordRequest(string Email);
public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword);
public sealed record UpdateProfileRequest(
    string FirstName, string LastName, string? PhoneNumber, string? Bio, string? HomeCity, string PreferredCurrency);

public sealed record UserDto(
    Guid Id, string Email, string FirstName, string LastName, string? PhoneNumber,
    string? Bio, string? HomeCity, string PreferredCurrency, DateTime? PhotoUpdatedAtUtc);

/// <summary>Body returned to the client. The refresh token is deliberately absent: it travels only in an HttpOnly cookie.</summary>
public sealed record AuthResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);

/// <summary>Internal result carrying the raw refresh token for the API layer to put in a cookie.</summary>
public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTime RefreshExpiresAtUtc);
