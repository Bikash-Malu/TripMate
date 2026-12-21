using System.Net;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

public sealed class AuthService : IAuthService
{
    private readonly IAppDbContext _context;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly IEmailSender _email;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<ForgotPasswordRequest> _forgotValidator;
    private readonly IValidator<ResetPasswordRequest> _resetValidator;
    private readonly IValidator<UpdateProfileRequest> _profileValidator;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IAppDbContext context,
        IPasswordHasher hasher,
        ITokenService tokens,
        IEmailSender email,
        IDateTimeProvider clock,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<ForgotPasswordRequest> forgotValidator,
        IValidator<ResetPasswordRequest> resetValidator,
        IValidator<UpdateProfileRequest> profileValidator,
        ILogger<AuthService> logger)
    {
        _context = context;
        _hasher = hasher;
        _tokens = tokens;
        _email = email;
        _clock = clock;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _forgotValidator = forgotValidator;
        _resetValidator = resetValidator;
        _profileValidator = profileValidator;
        _logger = logger;
    }

    private const string InvalidCredentials = "Invalid email or password.";

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, string? ip, CancellationToken ct)
    {
        await _registerValidator.ValidateAndThrowAsync(request, ct);
        var normalized = User.Normalize(request.Email);
        if (await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedEmail == normalized, ct))
            throw new DomainException("An account with this email already exists.");

        var user = new User(request.Email, _hasher.Hash(request.Password), request.FirstName, request.LastName);
        _context.Users.Add(user);
        var result = IssueTokens(user, ip);
        try { await _context.SaveChangesAsync(ct); }
        catch (DbUpdateException) // lost a race on the unique email index
        {
            throw new DomainException("An account with this email already exists.");
        }
        _logger.LogInformation("User registered {UserId}", user.Id);
        return result;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, string? ip, CancellationToken ct)
    {
        await _loginValidator.ValidateAndThrowAsync(request, ct);
        var normalized = User.Normalize(request.Email);
        var user = await _context.Users.Include(u => u.Profile).FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        var now = _clock.UtcNow;

        if (user is null)
        {
            _hasher.Hash(request.Password); // keep timing similar whether or not the account exists
            _logger.LogWarning("Login failed: unknown account");
            throw new UnauthorizedAccessException(InvalidCredentials);
        }
        if (user.IsLockedOut(now))
        {
            _logger.LogWarning("Login blocked: account locked {UserId}", user.Id);
            throw new DomainException("Account temporarily locked due to repeated failed logins. Try again later.");
        }
        if (!_hasher.Verify(user.PasswordHash, request.Password))
        {
            user.RegisterFailedLogin(now);
            await _context.SaveChangesAsync(ct);
            _logger.LogWarning("Login failed: bad password {UserId}", user.Id);
            throw new UnauthorizedAccessException(InvalidCredentials);
        }

        user.RegisterSuccessfulLogin();
        var result = IssueTokens(user, ip);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Login succeeded {UserId}", user.Id);
        return result;
    }

    public async Task<AuthResult> RefreshAsync(string? refreshToken, string? ip, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) throw new UnauthorizedAccessException();
        var hash = _tokens.Hash(refreshToken);
        var now = _clock.UtcNow;
        var stored = await _context.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
                     ?? throw new UnauthorizedAccessException();

        if (stored.IsRevoked)
        {
            // A rotated token was presented again: treat as theft and kill every live session of this user.
            var live = await _context.RefreshTokens.Where(t => t.UserId == stored.UserId && t.RevokedAtUtc == null).ToListAsync(ct);
            foreach (var t in live) t.Revoke(now);
            await _context.SaveChangesAsync(ct);
            _logger.LogWarning("Refresh token reuse detected; sessions revoked {UserId}", stored.UserId);
            throw new UnauthorizedAccessException();
        }
        if (stored.IsExpired(now)) throw new UnauthorizedAccessException();

        var user = await _context.Users.Include(u => u.Profile).FirstOrDefaultAsync(u => u.Id == stored.UserId, ct)
                   ?? throw new UnauthorizedAccessException();

        var result = IssueTokens(user, ip);
        stored.Revoke(now, _tokens.Hash(result.RefreshToken));
        await _context.SaveChangesAsync(ct);
        return result;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;
        var hash = _tokens.Hash(refreshToken);
        var stored = await _context.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null) return;
        stored.Revoke(_clock.UtcNow);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Logout {UserId}", stored.UserId);
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, string resetUrlBase, CancellationToken ct)
    {
        await _forgotValidator.ValidateAndThrowAsync(request, ct);
        var normalized = User.Normalize(request.Email);
        var user = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is null) return; // never reveal whether an account exists

        var raw = _tokens.GenerateOpaqueToken();
        user.SetPasswordResetToken(_tokens.Hash(raw), _clock.UtcNow + _tokens.PasswordResetLifetime);
        await _context.SaveChangesAsync(ct);

        var link = $"{resetUrlBase.TrimEnd('/')}?email={WebUtility.UrlEncode(user.Email)}&token={WebUtility.UrlEncode(raw)}";
        await _email.SendAsync(user.Email, "Reset your TripMate AI password",
            $"<p>Hi {WebUtility.HtmlEncode(user.FirstName)},</p><p><a href=\"{link}\">Reset your password</a>. The link expires soon. If you did not request this, ignore this email.</p>", ct);
        _logger.LogInformation("Password reset requested {UserId}", user.Id);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        await _resetValidator.ValidateAndThrowAsync(request, ct);
        var normalized = User.Normalize(request.Email);
        var now = _clock.UtcNow;
        var user = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is null || !user.HasValidPasswordResetToken(_tokens.Hash(request.Token), now))
            throw new DomainException("The reset link is invalid or has expired.");

        user.ChangePassword(_hasher.Hash(request.NewPassword));
        var live = await _context.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAtUtc == null).ToListAsync(ct);
        foreach (var t in live) t.Revoke(now); // password change signs out every device
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Password reset completed {UserId}", user.Id);
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct)
    {
        var user = await _context.Users.Include(u => u.Profile).AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("User", userId);
        return ToDto(user);
    }

    public async Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct)
    {
        await _profileValidator.ValidateAndThrowAsync(request, ct);
        var user = await _context.Users.Include(u => u.Profile).FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("User", userId);
        user.UpdateDetails(request.FirstName, request.LastName, request.PhoneNumber);
        user.Profile.Update(request.Bio, request.HomeCity, request.PreferredCurrency);
        await _context.SaveChangesAsync(ct);
        return ToDto(user);
    }

    private AuthResult IssueTokens(User user, string? ip)
    {
        var now = _clock.UtcNow;
        var access = _tokens.CreateAccessToken(user.Id, user.Email, user.FullName);
        var raw = _tokens.GenerateOpaqueToken();
        var expires = now + _tokens.RefreshTokenLifetime;
        var refresh = new RefreshToken(user.Id, _tokens.Hash(raw), now, expires, ip);
        _context.RefreshTokens.Add(refresh);
        return new AuthResult(new AuthResponse(access.Value, access.ExpiresAtUtc, ToDto(user)), raw, expires);
    }

    private static UserDto ToDto(User u) => new(u.Id, u.Email, u.FirstName, u.LastName, u.PhoneNumber,
        u.Profile.Bio, u.Profile.HomeCity, u.Profile.PreferredCurrency, u.Profile.PhotoUpdatedAtUtc);
}
