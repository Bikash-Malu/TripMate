using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripMateAI.Application.Interfaces;
using TripMateAI.Infrastructure.Auth;
using TripMateAI.Infrastructure.Common;
using TripMateAI.Infrastructure.ExternalServices.Email;
using TripMateAI.Infrastructure.ExternalServices.Gemini;
using TripMateAI.Infrastructure.ExternalServices.Places;
using TripMateAI.Infrastructure.ExternalServices.Storage;
using TripMateAI.Infrastructure.Persistence.Context;

namespace TripMateAI.Infrastructure.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("DefaultConnection")
                 ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddOptions<JwtOptions>().Bind(config.GetSection(JwtOptions.Section))
            .Validate(o => o.SigningKey.Length >= 32, "Jwt:SigningKey must be at least 32 characters (set via user-secrets or environment).")
            .ValidateOnStart();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();
        // Real email only when an SMTP host is configured; otherwise nothing is sent (Development logs the message instead).
        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.Section));
        if (!string.IsNullOrWhiteSpace(config[$"{SmtpOptions.Section}:Host"])) services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else services.AddSingleton<IEmailSender, NullEmailSender>();
        services.Configure<GeminiOptions>(config.GetSection(GeminiOptions.Section));
        services.AddHttpClient<IItineraryGenerator, GeminiItineraryGenerator>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeminiOptions>>().Value;
            c.BaseAddress = new Uri(o.BaseUrl);
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
        });
        services.AddHttpClient<ITripAssistant, GeminiTripAssistant>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeminiOptions>>().Value;
            c.BaseAddress = new Uri(o.BaseUrl);
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
        });
        // Place search and pictures from free public sources (no API key).
        services.Configure<PlacesOptions>(config.GetSection(PlacesOptions.Section));
        services.AddMemoryCache();
        services.AddHttpClient<IPlaceLookup, PlaceLookupClient>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<PlacesOptions>>().Value;
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(o.UserAgent);
        });
        services.Configure<StorageOptions>(config.GetSection(StorageOptions.Section));
        // Files: Azure Blob Storage when an account address is set (Azure), else a folder on disk (local).
        if (!string.IsNullOrWhiteSpace(config[$"{StorageOptions.Section}:BlobServiceUri"])) services.AddSingleton<IFileStorage, AzureBlobFileStorage>();
        else services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(cs, sql => sql.EnableRetryOnFailure()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        return services;
    }
}

