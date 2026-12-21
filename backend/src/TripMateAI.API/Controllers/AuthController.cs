using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TripMateAI.API.Extensions;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

[Route("api/auth")]
[EnableRateLimiting(ServiceCollectionExtensions.AuthRateLimitPolicy)]
public class AuthController : BaseController
{
    private readonly IAuthService _auth;
    private readonly IConfiguration _config;

    public AuthController(IAuthService auth, ICurrentUser currentUser, IConfiguration config)
        : base(currentUser)
    {
        _auth = auth;
        _config = config;
    }

    private const string RefreshCookie = "tm_refresh";

    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Register(RegisterRequest request, CancellationToken ct)
        => Respond(await _auth.RegisterAsync(request, Ip, ct), StatusCodes.Status201Created);

    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login(LoginRequest request, CancellationToken ct)
        => Respond(await _auth.LoginAsync(request, Ip, ct));

    /// <summary>Rotates the refresh token (read from the HttpOnly cookie) and returns a new access token.</summary>
    [HttpPost("refresh")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Refresh(CancellationToken ct)
    {
        try { return Respond(await _auth.RefreshAsync(Request.Cookies[RefreshCookie], Ip, ct)); }
        catch (UnauthorizedAccessException) { ClearCookie(); throw; }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await _auth.LogoutAsync(Request.Cookies[RefreshCookie], ct);
        ClearCookie();
        return NoContent();
    }

    [HttpPost("forgot-password")]
    public async Task<ActionResult<ApiResponse<object>>> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        var frontend = _config["Frontend:BaseUrl"] ?? "http://localhost:5173";
        await _auth.ForgotPasswordAsync(request, $"{frontend.TrimEnd('/')}/reset-password", ct);
        // Identical response whether or not the account exists.
        return Ok(ApiResponse<object>.Ok(new { message = "If that email is registered, a reset link has been sent." }));
    }

    [HttpPost("reset-password")]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await _auth.ResetPasswordAsync(request, ct);
        return Ok(ApiResponse<object>.Ok(new { message = "Password has been reset. Please sign in." }));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<UserDto>>> Me(CancellationToken ct)
        => Ok(ApiResponse<UserDto>.Ok(await _auth.GetCurrentUserAsync(CurrentUserId, ct)));

    [Authorize]
    [HttpPut("me")]
    public async Task<ActionResult<ApiResponse<UserDto>>> UpdateMe(UpdateProfileRequest request, CancellationToken ct)
        => Ok(ApiResponse<UserDto>.Ok(await _auth.UpdateProfileAsync(CurrentUserId, request, ct)));

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    private ActionResult<ApiResponse<AuthResponse>> Respond(AuthResult result, int status = StatusCodes.Status200OK)
    {
        var cookie = CookieSettings();
        cookie.Expires = result.RefreshExpiresAtUtc;
        Response.Cookies.Append(RefreshCookie, result.RefreshToken, cookie);
        return StatusCode(status, ApiResponse<AuthResponse>.Ok(result.Response));
    }

    private void ClearCookie() => Response.Cookies.Delete(RefreshCookie, CookieSettings());

    /// <summary>
    /// <c>Auth:RefreshCookieSameSite</c> is Lax by default. When the site and the API are on different domains (two Azure
    /// addresses), set it to None so the browser still sends the cookie; None always requires Secure.
    /// </summary>
    private CookieOptions CookieSettings()
    {
        var sameSite = Enum.TryParse<SameSiteMode>(_config["Auth:RefreshCookieSameSite"], ignoreCase: true, out var mode) ? mode : SameSiteMode.Lax;
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps || sameSite == SameSiteMode.None,
            SameSite = sameSite,
            Path = "/api/auth",
            IsEssential = true,
        };
    }
}
