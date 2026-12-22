using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TripMateAI.API.Services;
using TripMateAI.Application.Common;
using TripMateAI.Application.Interfaces;
using TripMateAI.Infrastructure.Auth;
using TripMateAI.Infrastructure.ExternalServices.Email;

namespace TripMateAI.API.Extensions;

public static class ServiceCollectionExtensions
{
    public const string CorsPolicy = "Frontend";
    public const string AuthRateLimitPolicy = "auth";
    public const string AiRateLimitPolicy = "ai";
    public const string InviteRateLimitPolicy = "invite";
    public const string PlacesRateLimitPolicy = "places";

    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration config, IWebHostEnvironment env)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddHostedService<DatabaseWarmup>();
        if (env.IsDevelopment() && string.IsNullOrWhiteSpace(config["Email:Smtp:Host"])) services.AddSingleton<IEmailSender, LoggingEmailSender>();

        services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();

        var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(o => o.AddPolicy(CorsPolicy, p => p
            .WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials())); // credentials: refresh cookie

        services.AddJwtAuthentication();
        services.AddAuthorization();
        services.AddAuthRateLimiting(config);
        return services;
    }

    private static void AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        // Resolve options lazily so the signing key comes from the validated JwtOptions (secrets/env), never from code.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOpts) =>
            {
                var jwt = jwtOpts.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true, ValidIssuer = jwt.Issuer,
                    ValidateAudience = true, ValidAudience = jwt.Audience,
                    ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30),
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    NameClaimType = "name",
                };
            });
    }

    private static void AddAuthRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var permit = config.GetValue("RateLimiting:AuthPermitPerMinute", 10);
        var invitePermit = config.GetValue("RateLimiting:InvitePermitPerMinute", 10);
        var aiPermit = config.GetValue("RateLimiting:AiPermitPerMinute", 5);
        var placesPermit = config.GetValue("RateLimiting:PlacesPermitPerMinute", 90);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(AuthRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            // AI calls cost money: limit per signed-in user (falling back to IP).
            o.AddPolicy(AiRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                "ai:" + (ctx.User.FindFirst("sub")?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = aiPermit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            // Invitations send email to arbitrary addresses: limit per signed-in user.
            o.AddPolicy(InviteRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                "invite:" + (ctx.User.FindFirst("sub")?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = invitePermit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            // Place search runs as the user types (and a trip page asks for many pictures): generous, but still bounded.
            o.AddPolicy(PlacesRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                "places:" + (ctx.User.FindFirst("sub")?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = placesPermit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.OnRejected = async (ctx, ct) =>
            {
                ctx.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await ctx.HttpContext.Response.WriteAsJsonAsync(
                    ApiResponse<object>.Fail(new ApiError("rate_limited", "Too many requests. Please try again later.")), ct);
            };
        });
    }
}
